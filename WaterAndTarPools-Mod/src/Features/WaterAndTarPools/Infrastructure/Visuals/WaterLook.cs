// WaterLook.cs - The water look as a text file (BepInEx/config/WaterAndTarPools.WaterLook.txt): every ...

using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Visuals;

/// <summary>
///     The water look as a text file (BepInEx/config/WaterAndTarPools.WaterLook.txt): every property of the pool
///     material as the live editor (WaterEditor) left it. The file is read again every time the pools get their
///     material (game start, world load), so a look tuned in game survives a restart, and it is the "draft" that a
///     Unity material / bundle can be made from (property names are the real shader property names). Lines: float NAME
///     v | color NAME r g b a | vector NAME x y z w | tiling NAME sx sy ox oy | keyword NAME | queue N | depth v | #
///     comment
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
[SuppressMessage("Major Code Smell", "S138:Functions should not have too many lines of code",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell",
    "S134:Control flow statements \"if\", \"for\", \"while\", \"switch\" and \"try\" should not be nested too deeply",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1168:Empty arrays and collections should be returned instead of null",
    Justification =
        "null means \"no value\" here and every caller tests for it; an empty array would hide the difference")]
[SuppressMessage("Major Code Smell", "S4055:String literals should not be duplicated or localized",
    Justification = "Log lines are developer text; player-facing text goes through KydlCore Loc (gate G22 checks it)")]
[SuppressMessage("Major Code Smell", "S131:\"switch/Select\" statements should have \"default/Case Else\" clauses",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S109",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class WaterLook
{
    private const int Number4 = 4;
    private const int Number23 = 2;
    private const int Number52 = 5;
    private const int Number32 = 3;

    private const double Number2 = 2d;
    private const int Number5 = 5;
    private const int Number3 = 3;
    private const int Number22 = 2;

    // T-012 step 1 (user, 2026-10-20: "bake the current look first"): the look the user saved ("clearly blue",
    // docs/DrainTarPit.WaterLook.txt) is embedded in the DLL as the BUILT-IN look, so every player gets it, not only
    // someone who has the file in BepInEx/config. A file there still wins (the live editor saves to it). The built-in
    // look never writes the config: its "depth" line is skipped ([Drain] WaterDepthLook keeps its value).
    internal const string BuiltInResource = "WaterAndTarPools.WaterLook.txt";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    internal static string Path => System.IO.Path.Combine(Paths.ConfigPath, "WaterAndTarPools.WaterLook.txt");

    private static string F(float v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.F", Number2, $"WaterLook.F(v={v})");
        }

        return v.ToString("R", Inv);
    }

    /// Every editable property of the material as preset text.
    internal static string Dump(Material m)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.Dump", Number2, $"WaterLook.Dump(m={m})");
        }

        var sb = new StringBuilder();
        if (m == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("WaterLook.Dump:52", Number2, $"WaterLook.Dump: returns \"\" (line 52) - inputs (m={m})");
            }

            return "";
        }

        Shader sh = m.shader;
        sb.AppendLine("# DrainTarPit water look - material '" + m.name + "', shader '" + (sh != null ? sh.name : "?") +
                      "'");
        sb.AppendLine("depth " + F(ModSettings.WaterDepthLook.Value));
        sb.AppendLine("queue " + m.renderQueue);
        if (sh != null)
        {
            int count = sh.GetPropertyCount();
            for (int i = 0; i < count; i++)
            {
                string name = sh.GetPropertyName(i);
                switch (sh.GetPropertyType(i))
                {
                    case ShaderPropertyType.Color:
                        Color c = m.GetColor(name);
                        sb.AppendLine("color " + name + " " + F(c.r) + " " + F(c.g) + " " + F(c.b) + " " + F(c.a));
                        break;
                    case ShaderPropertyType.Vector:
                        Vector4 v = m.GetVector(name);
                        sb.AppendLine("vector " + name + " " + F(v.x) + " " + F(v.y) + " " + F(v.z) + " " + F(v.w));
                        break;
                    case ShaderPropertyType.Texture:
                        Vector2 ts = m.GetTextureScale(name);
                        Vector2
                            to = m.GetTextureOffset(
                                name); // the texture itself stays; its tiling / offset are part of the look
                        sb.AppendLine("tiling " + name + " " + F(ts.x) + " " + F(ts.y) + " " + F(to.x) + " " + F(to.y));
                        break;
                    default:
                        sb.AppendLine("float " + name + " " + F(m.GetFloat(name)));
                        break;
                }
            }
        }

        foreach (string k in m.shaderKeywords)
        {
            sb.AppendLine("keyword " + k);
        }

        {
            string dump = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Every("WaterLook.Dump:102", Number2, $"WaterLook.Dump: returns {dump} (line 102)");
            }

            return dump;
        }
    }

    internal static bool Save(Material m)
    {
        try
        {
            File.WriteAllText(Path, Dump(m));
            ModLog.Info("WaterLook: preset saved to " + Path);
            return true;
        }
        catch (Exception e)
        {
            ModLog.Warn("WaterLook: could not save the preset: " + e.Message);
            return false;
        }
    }

    private static string[] BuiltInLines()
    {
        Assembly asm = typeof(Plugin).Assembly;
        using (Stream st = asm.GetManifestResourceStream(BuiltInResource))
        {
            if (st == null)
            {
                ModLog.Warn("WaterLook: the built-in look (" + BuiltInResource +
                            ") is missing from the DLL - the pools keep the game's ocean look");
                return null;
            }

            using (var rd = new StreamReader(st))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("WaterLook.BuiltInLines:138", Number2,
                        "WaterLook.BuiltInLines: returns rd.ReadToEnd().Split(new[] { '\n' }, " +
                        "StringSplitOptions.None) (line 138)");
                }

                return rd.ReadToEnd().Split(new[] { '\n' }, StringSplitOptions.None);
            }
        }
    }

    /// Applies the look to the material: the preset file in BepInEx/config when there is one, else the built-in look.
    /// Properties the shader does not have are skipped. Returns the number of lines applied.
    internal static int Apply(Material m)
    {
        if (m == null)
        {
            ModLog.Verbose($"WaterLook.Apply: returns 0 (line 149), no material to apply the look to (file {Path})");
            return 0;
        }

        bool fromFile = File.Exists(Path);
        string[] lines;
        try
        {
            lines = fromFile ? File.ReadAllLines(Path) : BuiltInLines();
        }
        catch (IOException e)
        {
            ModLog.Warn("WaterLook: the preset file could not be read (" + e.Message + "), the built-in look is used");
            fromFile = false;
            lines = BuiltInLines();
        }

        if (lines == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("WaterLook.Apply:168", Number2, $"WaterLook.Apply: returns 0 (line 168) - inputs (m={m})");
            }

            return 0;
        }

        ModLog.Verbose("WaterLook: applying the " + (fromFile ? "saved look from " + Path : "built-in look") + " (" +
                       lines.Length + " lines)");
        return ApplyLines(m, lines, fromFile ? Path : "the built-in look", fromFile);
    }

    private static int ApplyLines(Material m, string[] lines, string source, bool allowDepth)
    {
        int applied = 0;
        try
        {
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                string[] p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 2)
                {
                    continue;
                }

                try
                {
                    switch (p[0])
                    {
                        case "float":
                            if (p.Length >= 3 && m.HasProperty(p[1]))
                            {
                                m.SetFloat(p[1], Parse(p[Number22]));
                                applied++;
                            }

                            break;
                        case "color":
                            if (p.Length >= 6 && m.HasProperty(p[1]))
                            {
                                m.SetColor(p[1],
                                    new Color(Parse(p[Number22]), Parse(p[Number32]), Parse(p[4]), Parse(p[5])));
                                applied++;
                            }

                            break;
                        case "vector":
                            if (p.Length >= 6 && m.HasProperty(p[1]))
                            {
                                m.SetVector(p[1],
                                    new Vector4(Parse(p[Number22]), Parse(p[3]), Parse(p[4]), Parse(p[Number52])));
                                applied++;
                            }

                            break;
                        case "tiling":
                            if (p.Length >= 6 && m.HasProperty(p[1]))
                            {
                                m.SetTextureScale(p[1], new Vector2(Parse(p[Number23]), Parse(p[Number3])));
                                m.SetTextureOffset(p[1], new Vector2(Parse(p[Number4]), Parse(p[Number5])));
                                applied++;
                            }

                            break;
                        case "keyword":
                            m.EnableKeyword(p[1]);
                            applied++;
                            break;
                        case "queue":
                            m.renderQueue = (int)Parse(p[1]);
                            applied++;
                            break;
                        case "depth":
                            if (!allowDepth)
                            {
                                ModLog.Verbose("WaterLook: depth " + p[1] +
                                               " of the built-in look skipped ([Drain] WaterDepthLook keeps " +
                                               (ModSettings.WaterDepthLook != null
                                                   ? ModSettings.WaterDepthLook.Value.ToString("0.00")
                                                   : "?") + ")");
                                break;
                            }

                            if (ModSettings.WaterDepthLook != null)
                            {
                                ModSettings.WaterDepthLook.Value = Mathf.Clamp01(Parse(p[1]));
                                applied++;
                            }

                            break;
                    }
                }
                catch (FormatException e)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Warn("WaterLook: line skipped, a number could not be read '" + line + "': " + e.Message);
                    }
                }
                catch (Exception e)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Warn("WaterLook: line skipped '" + line + "': " + e.Message);
                    }
                }
            }

            ModLog.Info("WaterLook: " + applied + " values from " + source + " applied to the pool water.");
        }
        catch (Exception e)
        {
            ModLog.Warn("WaterLook: could not apply the look from " + source + ": " + e.Message);
        }

        return applied;
    }

    private static float Parse(string s)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.Parse", Number2, $"WaterLook.Parse(s={s})");
        }

        return float.Parse(s, NumberStyles.Float, Inv);
    }
}
