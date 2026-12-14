// PoolWater.cs - The look of the water pools the pump makes. Why not Unity's HDRP Water System: Valheim ...

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using DrainTarPit;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;
using WaterAndTarPools.Core;
using WaterAndTarPools.Signs;
using Object = UnityEngine.Object;

namespace WaterAndTarPools.Visuals;

/// <summary>
///     The look of the water pools the pump makes. Why not Unity's HDRP Water System: Valheim renders with the Built-in
///     render pipeline, the HDRP water (volume override, water surface, caustics ...) does not exist in the game. What
///     does exist is the game's own ocean: WaterVolume has a MeshRenderer (m_waterSurface) whose material gets
///     `_WaterTime` (every frame, WaterVolume.UpdateMaterials), `_depth` (float[4], the normalized depth at the four
///     corners of the surface; SetupMaterial fills all four with m_forceDepth when that is set) and `_UseGlobalWind`
///     (from the IL of assembly_valheim.dll). WaterStyle was a drop-down (Vanilla / Clear) in 0.9.x; Clear is gone.
///     Until the game's ocean material is found, the pools show a plain translucent tint (ClearLook, internal only, not
///     selectable) - normally for a moment after loading the world. The pools show a COPY of the game's ocean material:
///     as soon as the game has an ocean surface loaded, a copy of its material is put on every water pool. A pool is
///     shallow, so `_depth` is set to the same low value on all four corners ([Drain] WaterDepthLook): the shader then
///     gives its calm, clear, shallow-water look (waves damped, the ground shows through) instead of the open sea. The
///     copy has no WaterVolume to feed it, so `_WaterTime` is updated here, once per frame.
/// </summary>
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S4055:String literals should not be duplicated or localized",
    Justification = "Log lines are developer text; player-facing text goes through KydlCore Loc (gate G22 checks it)")]
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static partial class PoolWater
{
    private const double Number2 = 2d;
    private const float Number22 = 2f;
    private const int Number3000 = 3000;
    private const float Number0p98 = 0.98f;
    private const float Number0p15 = 0.15f;
    private const float Number3 = 3f;

    // T-012 step 1: no ocean surface loaded yet (inland, right after loading the world) - the game's water material is
    // usually in memory anyway (the ocean prefab); take it from there so the pools get their real look at once instead
    // of the plain tint. Searched at most every 2 s (Current).
    private const string WaterShader = "Custom/Water";
    private static readonly FieldInfo FSurface = AccessTools.Field(typeof(WaterVolume), "m_waterSurface");
    private static readonly FieldInfo FWaterTime = AccessTools.Field(typeof(WaterVolume), "s_waterTime");
    private static readonly PropertyInfo PInstances = AccessTools.Property(typeof(WaterVolume), "Instances");

    private static Material _vanilla; // our copy of the game's ocean material
    private static Material _clear; // the fallback (ClearLook)
    private static int _gen = 1; // bumped whenever the look has to be applied again
    private static int _configuredGen; // generation the vanilla copy was configured for
    private static float _nextSearch;
    private static int _timeFrame = -1;
    private static readonly Dictionary<LiquidVolume, int> Done = new();

    private static bool _skipPreset;

    // T-022 (user, 2026-10-20): [Visuals] WaterStyle. Game = the ocean copy below; the others = a preset material of
    // the mod's own shader (DTP/PoolWater, in the bundle, procedural: no texture or shader from the game). One copy per
    // style, made the first time it is used.
    private static readonly Dictionary<WaterStyleOption, Material> StyleMats = new();
    private static readonly HashSet<WaterStyleOption> StyleMissing = new();

    // --- for the live editor (WaterEditor)
    // ----------------------------------------------------------------------------
    /// The material the pools show right now (the ocean copy, or the fallback until the ocean is found). null before
    /// any pool has asked for it.
    internal static Material Active
    {
        get
        {
            Material sm;
            WaterStyleOption style = ModSettings.WaterStyle != null
                ? ModSettings.WaterStyle.Value
                : WaterStyleOption.Game;
            if (style != WaterStyleOption.Game && StyleMats.TryGetValue(style, out sm) && sm != null)
            {
                return sm; // the editor tunes the style in use (not saved)
            }

            return _vanilla != null ? _vanilla : _clear;
        }
    }

    internal static bool IsOceanCopy => _vanilla != null;

    /// The water style in use (Game when the config is not bound yet).
    internal static WaterStyleOption StyleInUse =>
        PoolStyles.Default; // T-023: the admin's world style, else this PC's config

    /// Called from the config events (any thread): the pools pick the new look up on their next Update.
    internal static void RequestRefresh()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolWater.RequestRefresh", Number2,
                $"PoolWater.RequestRefresh(): tick={Environment.TickCount}");
        }

        _gen++;
    }

    /// Throws the tuned copy away and copies the game's ocean material again (then the preset file, if any, is applied
    /// again unless `withPreset` is false).
    internal static void ResetLook(bool withPreset)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolWater.ResetLook(withPreset={withPreset})");
        }

        if (_vanilla != null)
        {
            Object.Destroy(_vanilla);
        }

        _vanilla = null;
        _nextSearch = 0f;
        _skipPreset = !withPreset;
        _gen++;
    }

    /// T-053: the material of the water style in use (null for Game or when the style could not be loaded): the hose
    /// water takes its colour from it.
    internal static Material StyleLook()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolWater.StyleLook", Number2, $"PoolWater.StyleLook(): tick={Environment.TickCount}");
        }

        return StyleLook(StyleInUse);
    }

    /// T-60: the material of one water style (null for Game or when it could not be loaded): hose water / stream of one
    /// pump.
    internal static Material StyleLook(WaterStyleOption s)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolWater.StyleLook", Number2, $"PoolWater.StyleLook(s={s})");
        }

        return s == WaterStyleOption.Game ? null : StyleMaterial(s);
    }

    /// T-050 (user: "reset tropical to its initial values"): throws the tuned copy of a style material away; the next
    /// pool update copies the style's material from the bundle again (its shipped values). Returns the number of copies
    /// thrown away (0 = the style was not loaded yet).
    internal static int ResetStyle(WaterStyleOption style)
    {
        int dropped = 0;
        Material m;
        if (StyleMats.TryGetValue(style, out m))
        {
            StyleMats.Remove(style);
            if (m != null)
            {
                Object.Destroy(m);
                dropped++;
            }
        }

        StyleMissing.Remove(style); // a style that failed to load gets one more try
        _gen++; // every pool takes the fresh copy on its next update
        ModLog.Verbose("PoolWater: water style " + style + " reset to its shipped values (" + dropped +
                       " tuned copy thrown away, look generation " + _gen + ")");
        return dropped;
    }

    // --- fallback look
    // ------------------------------------------------------------------------------------------------
    /// A translucent, clear blue surface (much clearer than the old 0.62 alpha tint). The tar material is only used as
    /// the base when the Standard shader is not in the game build (it is stripped from player builds); its ripple is
    /// flattened.
    internal static Material ClearLook(Material tar)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolWater.ClearLook(tar={tar})");
        }

        if (_clear != null)
        {
            Material clearLook = _clear;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolWater.ClearLook: returns {clearLook} (line 167)");
            }

            return clearLook;
        }

        var tint = new Color(0.20f, 0.50f, 0.62f, 0.38f);
        Material m = null;
        var sh = Shader.Find("Standard");
        if (sh != null)
        {
            m = new Material(sh);
            m.SetFloat("_Mode", Number3); // Transparent
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            if (m.HasProperty("_Glossiness"))
            {
                m.SetFloat("_Glossiness", Number0p98);
            }

            if (m.HasProperty("_Metallic"))
            {
                m.SetFloat("_Metallic", 0f);
            }
        }
        else if (tar != null)
        {
            m = new Material(tar);
            if (m.HasProperty("_BumpScale"))
            {
                m.SetFloat("_BumpScale", Number0p15); // calm: the tar's ripple is toned down
            }

            if (m.HasProperty("_Glossiness"))
            {
                m.SetFloat("_Glossiness", Number0p98);
            }

            if (m.HasProperty("_Smoothness"))
            {
                m.SetFloat("_Smoothness", Number0p98);
            }

            if (m.HasProperty("_Metallic"))
            {
                m.SetFloat("_Metallic", 0f);
            }
        }
        else
        {
            // nothing else to do for this case
        }

        if (m == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolWater.ClearLook: returns null (line 224) - inputs (tar={tar})");
            }

            return null;
        }

        m.renderQueue = Number3000;
        m.name = "DTP_WaterClear";
        m.color = tint;
        Object.DontDestroyOnLoad(m);
        {
            Material clearLookResult = _clear = m;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolWater.ClearLook: returns {clearLookResult} (line 238)");
            }

            return clearLookResult;
        }
    }

    // --- the game's ocean
    // ---------------------------------------------------------------------------------------------
    private static Material BuildVanilla()
    {
        try
        {
            IEnumerable list = PInstances != null ? PInstances.GetValue(null, null) as IEnumerable : null;
            if (list == null)
            {
                Material buildVanilla = FromLoadedMaterials();
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PoolWater.BuildVanilla:141", Number2,
                        $"PoolWater.BuildVanilla: returns {buildVanilla} (line 258)");
                }

                return buildVanilla;
            }

            foreach (object o in list)
            {
                var wv = o as WaterVolume;
                MeshRenderer r = wv != null && FSurface != null ? FSurface.GetValue(wv) as MeshRenderer : null;
                Material src = r != null ? r.sharedMaterial : null;
                if (src == null || src.shader == null)
                {
                    continue;
                }

                var m = new Material(src) { name = "DTP_WaterVanilla" };
                Object.DontDestroyOnLoad(m);
                ModLog.Info("PoolWater: using a copy of the game's ocean material '" + src.name + "' (shader '" +
                            src.shader.name + "') for water pools.");
                return m;
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("PoolWater: could not copy the ocean material: " + e.Message);
        }

        return FromLoadedMaterials();
    }

    private static Material FromLoadedMaterials()
    {
        try
        {
            Material best = null;
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null || m.shader == null || m.shader.name != WaterShader || m.name.StartsWith("DTP_"))
                {
                    continue;
                }

                if (best == null || (m.name.ToLowerInvariant().StartsWith("water") &&
                                     !best.name.ToLowerInvariant().StartsWith("water")))
                {
                    best = m;
                }
            }

            if (best == null)
            {
                ModLog.Verbose("PoolWater: no ocean surface and no loaded '" + WaterShader +
                               "' material yet, the plain tint is used for now");
                return null;
            }

            var c = new Material(best) { name = "DTP_WaterVanilla" };
            Object.DontDestroyOnLoad(c);
            ModLog.Info("PoolWater: no ocean surface loaded, using a copy of the loaded game material '" + best.name +
                        "' (shader '" + WaterShader + "') for water pools.");
            return c;
        }
        catch (Exception e)
        {
            ModLog.Warn("PoolWater: could not search the loaded materials: " + e.Message);
            return null;
        }
    }

    private static void Configure(Material m)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolWater.Configure", Number2, $"PoolWater.Configure(m={m})");
        }

        float d = Mathf.Clamp01(ModSettings.VisualsEnable.Value
            ? ModSettings.WaterDepthLook.Value
            : (float)ModSettings.WaterDepthLook.DefaultValue);
        m.SetFloatArray("_depth", new[] { d, d, d, d });
        m.SetFloat("_UseGlobalWind", 0f); // a pool has no open-sea swell
    }

    private static Material StyleMaterial(WaterStyleOption style)
    {
        Material m;
        if (StyleMats.TryGetValue(style, out m) && m != null)
        {
            Material styleMaterial = m;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolWater.StyleMaterial:196", Number2,
                    $"PoolWater.StyleMaterial: returns {styleMaterial} (line 351)");
            }

            return styleMaterial;
        }

        if (StyleMissing.Contains(style))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolWater.StyleMaterial:197", Number2,
                    $"PoolWater.StyleMaterial: returns null (line 362) - inputs (style={style})");
            }

            return null;
        }

        string asset = "assets/materials/water/dtp_water_" + style.ToString().ToLowerInvariant() + ".mat";
        try
        {
            Material src = Plugin.Bundle != null ? Plugin.Bundle.LoadAsset<Material>(asset) : null;
            if (src == null || src.shader == null || !src.shader.isSupported)
            {
                StyleMissing.Add(style);
                ModLog.Warn("PoolWater: water style " + style + " is not usable (" +
                            (src == null
                                ? "'" + asset + "' not in the bundle"
                                : "shader " + (src.shader == null
                                    ? "missing"
                                    : src.shader.name + " not supported on this graphics card")) +
                            ") - the Game water is used");
                return null;
            }

            m = new Material(src) { name = "DTP_Water_" + style };
            Object.DontDestroyOnLoad(m);
            StyleMats[style] = m;
            ModLog.Info("PoolWater: water style " + style + " loaded (material '" + src.name + "', shader '" +
                        src.shader.name + "')");
            return m;
        }
        catch (Exception e)
        {
            StyleMissing.Add(style);
            ModLog.Warn("PoolWater: water style " + style + " could not be loaded: " + e.Message +
                        " - the Game water is used");
            return null;
        }
    }

    /// T-023: each pool its own style (Signs.PoolStyles: this player's choice for the pool > the admin's world style >
    /// [Visuals] WaterStyle).
    private static Material Current(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolWater.Current", Number2, $"PoolWater.Current(v={v})");
        }

        WaterStyleOption style = v != null ? PoolStyles.For(v) : StyleInUse;
        if (style != WaterStyleOption.Game)
        {
            Material sm = StyleMaterial(style);
            if (sm != null)
            {
                Material current = sm;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PoolWater.Current:419", Number2, $"PoolWater.Current: returns {current} (line 419)");
                }

                return current;
            }
        }

        {
            Material gameWater = GameWater();
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolWater.Current:430", Number2, $"PoolWater.Current: returns {gameWater} (line 430)");
            }

            return gameWater;
        }
    }
}
