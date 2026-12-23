// WaterLook.cs - The water look as a text file (BepInEx/config/WaterAndTarPools.WaterLook.txt): every ...

using System;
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
internal static class WaterLook
{
    private const double LogSeconds = 2d;
    private const int Components = 4; // numbers of a color / vector / tiling line
    private const int FirstValue = 2; // the first number of a line comes after the key and the property name
    private const int FloatLine = 3; // "float NAME v"
    private const int FullLine = 6; // "color NAME r g b a"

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
            ModLog.Every("WaterLook.F", LogSeconds, $"WaterLook.F(v={v})");
        }

        return v.ToString("R", Inv);
    }

    /// Every editable property of the material as preset text.
    internal static string Dump(Material m)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.Dump", LogSeconds, $"WaterLook.Dump(m={m})");
        }

        var sb = new StringBuilder();
        if (m == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("WaterLook.Dump:52", LogSeconds, $"WaterLook.Dump: returns \"\" (line 52) - inputs " +
                                                              $"(m={m})");
            }

            return "";
        }

        Shader sh = m.shader;
        sb.AppendLine("# DrainTarPit water look - material '" + m.name + "', shader '" + (sh != null ? sh.name : "?") +
                      "'");
        sb.AppendLine("depth " + F(ModSettings.WaterDepthLook.Value));
        sb.AppendLine("queue " + m.renderQueue);
        int count = sh != null ? sh.GetPropertyCount() : 0;
        for (int i = 0; i < count; i++)
        {
            AppendProperty(sb, m, sh, i);
        }

        foreach (string k in m.shaderKeywords)
        {
            sb.AppendLine("keyword " + k);
        }

        {
            string dump = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Every("WaterLook.Dump:102", LogSeconds, $"WaterLook.Dump: returns {dump} (line 102)");
            }

            return dump;
        }
    }

    /// One preset line for the shader property i (a texture's tiling / offset are part of the look, the texture itself
    /// stays).
    private static void AppendProperty(StringBuilder sb, Material m, Shader sh, int i)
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
                Vector2 to = m.GetTextureOffset(name);
                sb.AppendLine("tiling " + name + " " + F(ts.x) + " " + F(ts.y) + " " + F(to.x) + " " + F(to.y));
                break;
            default:
                sb.AppendLine("float " + name + " " + F(m.GetFloat(name)));
                break;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.AppendProperty", LogSeconds, $"WaterLook.AppendProperty: {name} (index {i})");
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
                return new string[0];
            }

            using (var rd = new StreamReader(st))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("WaterLook.BuiltInLines:138", LogSeconds,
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

        if (lines.Length == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("WaterLook.Apply:168", LogSeconds, $"WaterLook.Apply: returns 0 (line 168) - inputs " +
                                                                $"(m={m})");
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
                applied += ApplyLine(m, raw.Trim(), allowDepth);
            }

            ModLog.Info("WaterLook: " + applied + " values from " + source + " applied to the pool water.");
        }
        catch (Exception e)
        {
            ModLog.Warn("WaterLook: could not apply the look from " + source + ": " + e.GetType().Name + ": " +
                        e.Message);
        }

        return applied;
    }

    /// One line of the look file ("float _Name 0.5", "color ..."): returns 1 when a value was applied, else 0.
    private static int ApplyLine(Material m, string line, bool allowDepth)
    {
        int applied = 0;
        string[] p = line.Length == 0 || line[0] == '#'
            ? new string[0]
            : line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (p.Length >= 2)
        {
            try
            {
                applied = ApplyParts(m, p, allowDepth) ? 1 : 0;
            }
            catch (FormatException e)
            {
                ModLog.Warn("WaterLook: line skipped, a number could not be read '" + line + "': " + e.Message);
            }
            catch (Exception e)
            {
                ModLog.Warn("WaterLook: line skipped '" + line + "': " + e.GetType().Name + ": " + e.Message);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.ApplyLine", LogSeconds, $"WaterLook.ApplyLine: returns {applied} (line '{line}')");
        }

        return applied;
    }

    private static bool Known(Material m, string[] p, int minLength)
    {
        bool known = p.Length >= minLength && m.HasProperty(p[1]);
        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.Known", LogSeconds,
                $"WaterLook.Known: returns {known} (key={p[0]}, minLength={minLength})");
        }

        return known;
    }

    private static bool ApplyFloat(Material m, string[] p)
    {
        bool done = Known(m, p, FloatLine);
        if (done)
        {
            m.SetFloat(p[1], Parse(p[FirstValue]));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.ApplyFloat", LogSeconds, $"WaterLook.ApplyFloat: returns {done} (name={p[1]})");
        }

        return done;
    }

    private static bool ApplyColor(Material m, string[] p)
    {
        bool done = Known(m, p, FullLine);
        if (done)
        {
            m.SetColor(p[1], ParseVector(p));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.ApplyColor", LogSeconds, $"WaterLook.ApplyColor: returns {done} (name={p[1]})");
        }

        return done;
    }

    private static bool ApplyVector(Material m, string[] p)
    {
        bool done = Known(m, p, FullLine);
        if (done)
        {
            m.SetVector(p[1], ParseVector(p));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.ApplyVector", LogSeconds, $"WaterLook.ApplyVector: returns {done} (name={p[1]})");
        }

        return done;
    }

    private static bool ApplyTiling(Material m, string[] p)
    {
        bool done = Known(m, p, FullLine);
        if (done)
        {
            Vector4 t = ParseVector(p);
            m.SetTextureScale(p[1], new Vector2(t.x, t.y));
            m.SetTextureOffset(p[1], new Vector2(t.z, t.w));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.ApplyTiling", LogSeconds, $"WaterLook.ApplyTiling: returns {done} (name={p[1]})");
        }

        return done;
    }

    private static bool ApplyParts(Material m, string[] p, bool allowDepth)
    {
        bool done;
        switch (p[0])
        {
            case "float":
                done = ApplyFloat(m, p);
                break;
            case "color":
                done = ApplyColor(m, p);
                break;
            case "vector":
                done = ApplyVector(m, p);
                break;
            case "tiling":
                done = ApplyTiling(m, p);
                break;
            case "keyword":
                m.EnableKeyword(p[1]);
                done = true;
                break;
            case "queue":
                m.renderQueue = (int)Parse(p[1]);
                done = true;
                break;
            case "depth":
                done = ApplyDepth(p[1], allowDepth);
                break;
            default:
                done = false;
                break;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.ApplyParts", LogSeconds, $"WaterLook.ApplyParts: returns {done} (key={p[0]})");
        }

        return done;
    }

    /// The four numbers after the property name of a line (color r g b a, vector x y z w, tiling sx sy ox oy).
    private static Vector4 ParseVector(string[] p)
    {
        var v = new Vector4();
        for (int k = 0; k < Components; k++)
        {
            v[k] = Parse(p[FirstValue + k]);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.ParseVector", LogSeconds, $"WaterLook.ParseVector: returns {v} (key={p[0]})");
        }

        return v;
    }

    private static bool ApplyDepth(string text, bool allowDepth)
    {
        bool done = false;
        if (!allowDepth)
        {
            string kept = ModSettings.WaterDepthLook != null ? ModSettings.WaterDepthLook.Value.ToString("0.00") : "?";
            ModLog.Verbose("WaterLook: depth " + text + " of the built-in look skipped ([Drain] WaterDepthLook keeps " +
                           kept + ")");
        }
        else if (ModSettings.WaterDepthLook != null)
        {
            ModSettings.WaterDepthLook.Value = Mathf.Clamp01(Parse(text));
            done = true;
        }
        else
        {
            ModLog.Verbose("WaterLook: depth " + text + " ignored, [Drain] WaterDepthLook is not bound");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.ApplyDepth", LogSeconds, $"WaterLook.ApplyDepth: returns {done} (depth={text})");
        }

        return done;
    }

    private static float Parse(string s)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterLook.Parse", LogSeconds, $"WaterLook.Parse(s={s})");
        }

        return float.Parse(s, NumberStyles.Float, Inv);
    }
}
