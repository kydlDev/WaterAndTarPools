// SignStyle.cs - T-023 (user, 2026-10-20): how the name on a pool sign looks. The same for everyone ...

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

/// <summary>
///     T-023 (user, 2026-10-20): how the name on a pool sign looks. The same for everyone (stored in the world with the
///     sign, user answer). Pure: no Unity / game types, so it is unit tested and compiled into the tests as well
///     (DrainTarPit.UnitTests). Letters are counted as text elements (an emoji made of two UTF-16 chars is ONE letter),
///     so a per-letter colour never splits one.
/// </summary>
public sealed partial class SignStyle
{
    private const int Number23 = 2;
    private const float Number20 = 20f;

    private const double Number2 = 2d;
    private const float Number100 = 100f;
    private const int Number3 = 3;
    private const int Number22 = 2;
    private const float Number50 = 50f;

    internal const int Version = 1;
    internal const float MinSize = 0.5f;
    internal const float MaxSize = 12f;

    // letter index -> #RRGGBB (letters not listed use Color)
    public SortedDictionary<int, string> Letters { get; } = new();

    public char Align { get; set; } = 'c'; // l / c / r
    public bool Bold { get; set; }
    public bool Italic { get; set; }
    public bool Underline { get; set; }
    public bool Strike { get; set; }
    public bool Upper { get; set; }
    public string Color { get; set; } = "#FFFFFF"; // base colour, #RRGGBB

    public string Font { get; set; } = ""; // "" = the sign's default font; else the name of a font loaded in the game
    public float Size { get; set; } // 0 = auto size (fits the board, like the game's sign); else a fixed size
    public float Spacing { get; set; } // letter spacing (em / 100), -20 .. 50

    public SignStyle Clone()
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SignStyle.Clone: letter colours={Letters.Count}");
        }

        var copy = new SignStyle
        {
            Font = Font,
            Size = Size,
            Bold = Bold,
            Italic = Italic,
            Underline = Underline,
            Strike = Strike,
            Upper = Upper,
            Align = Align,
            Color = Color,
            Spacing = Spacing
        };
        foreach (KeyValuePair<int, string> kv in Letters)
        {
            copy.Letters[kv.Key] = kv.Value;
        }

        {
            SignStyle clone = copy;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"SignStyle.Clone: returns {clone} (line 61)");
            }

            return clone;
        }
    }

    // --- text form (stored in the sign's ZDO and in the preferred-style file) ---------------------------------------
    /// "v1|font=..|size=..|b=0|i=0|u=0|s=0|up=0|al=c|col=#FFFFFF|sp=0|lc=0:#FF0000,3:#00FF00" (values URL-escaped).
    public string Serialize()
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.Serialize", Number2, $"SignStyle.Serialize: font '{Font}', size {Size}");
        }

        var sb = new StringBuilder("v" + Version);
        Add(sb, "font", Font);
        Add(sb, "size", Size.ToString("0.###", CultureInfo.InvariantCulture));
        Add(sb, "b", Bold ? "1" : "0");
        Add(sb, "i", Italic ? "1" : "0");
        Add(sb, "u", Underline ? "1" : "0");
        Add(sb, "s", Strike ? "1" : "0");
        Add(sb, "up", Upper ? "1" : "0");
        Add(sb, "al", Align.ToString());
        Add(sb, "col", Color);
        Add(sb, "sp", Spacing.ToString("0.###", CultureInfo.InvariantCulture));
        var lc = new StringBuilder();
        foreach (KeyValuePair<int, string> kv in Letters)
        {
            if (lc.Length > 0)
            {
                lc.Append(',');
            }

            lc.Append(kv.Key).Append(':').Append(kv.Value);
        }

        Add(sb, "lc", lc.ToString());
        {
            string serialize = sb.ToString();
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.Serialize:104", Number2,
                    $"SignStyle.Serialize: returns {serialize} (line 104)");
            }

            return serialize;
        }
    }

    private static void Add(StringBuilder sb, string key, string value)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.Add", Number2, $"SignStyle.Add(sb={sb}, key={key}, value={value})");
        }

        sb.Append('|').Append(key).Append('=').Append(Uri.EscapeDataString(value ?? ""));
    }

    /// Reads the text form (see the overload with `problems`).
    public static SignStyle Parse(string text)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.Parse1", Number2, $"SignStyle.Parse(text={text})");
        }

        var parse = Parse(text, null);
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SignStyle.Parse: returns {parse}");
        }

        return parse;
    }

    /// Reads the text form. Unknown keys are skipped, bad values keep the default; `problems` lists what was skipped
    /// (for the debug log).
    internal static SignStyle Parse(string text, List<string> problems)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.Parse", Number2, $"SignStyle.Parse(text={text}, problems={problems})");
        }

        var s = new SignStyle();
        if (string.IsNullOrEmpty(text))
        {
            RuleLog.Verbose($"SignStyle.Parse: returns the default style {s.Serialize()} - no text");
            return s;
        }

        string[] parts = text.Split('|');
        if (!parts[0].StartsWith("v"))
        {
            problems?.Add("no version tag");
            RuleLog.Verbose($"SignStyle.Parse: returns the default style {s.Serialize()} - no version tag in {parts[0]}");
            return s;
        }

        for (int i = 1; i < parts.Length; i++)
        {
            ReadPart(s, parts[i], problems);
        }

        s.Clamp();
        RuleLog.Verbose($"SignStyle.Parse: returns {s.Serialize()} from {parts.Length - 1} part(s)");
        return s;
    }

    private static void ReadPart(SignStyle s, string part, List<string> problems)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.ReadPart", Number2, $"SignStyle.ReadPart(part={part})");
        }

        int eq = part.IndexOf('=');
        if (eq <= 0)
        {
            problems?.Add("bad part '" + part + "'");
            RuleLog.Verbose($"SignStyle.ReadPart: part '{part}' has no key, it is skipped");
            return;
        }

        string key = part.Substring(0, eq);
        string val;
        try
        {
            val = Uri.UnescapeDataString(part.Substring(eq + 1));
        }
        catch (UriFormatException ex)
        {
            problems?.Add("bad escape in '" + key + "'");
            RuleLog.Verbose($"SignStyle.ReadPart: bad escape in '{key}': {ex.Message}, the entry is skipped");
            return;
        }

        ApplyKey(s, key, val, problems);
    }

    private static void ApplyKey(SignStyle s, string key, string val, List<string> problems)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.ApplyKey", Number2, $"SignStyle.ApplyKey(key={key}, val={val})");
        }

        switch (key)
        {
            case "font":
                s.Font = val;
                break;
            case "size":
                s.Size = Num(val, 0f, problems, key);
                break;
            case "al":
                s.Align = val == "l" || val == "r" ? val[0] : 'c';
                break;
            case "col":
                ApplyColour(s, val, problems);
                break;
            case "sp":
                s.Spacing = Num(val, 0f, problems, key);
                break;
            case "lc":
                ReadLetters(s, val, problems);
                break;
            default:
                ApplyFlag(s, key, val, problems);
                break;
        }
    }

    private static void ApplyFlag(SignStyle s, string key, string val, List<string> problems)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.ApplyFlag", Number2, $"SignStyle.ApplyFlag(key={key}, val={val})");
        }

        bool on = val == "1";
        switch (key)
        {
            case "b":
                s.Bold = on;
                break;
            case "i":
                s.Italic = on;
                break;
            case "u":
                s.Underline = on;
                break;
            case "s":
                s.Strike = on;
                break;
            case "up":
                s.Upper = on;
                break;
            default:
                problems?.Add("unknown key '" + key + "'");
                break;
        }
    }

    private static void ApplyColour(SignStyle s, string val, List<string> problems)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.ApplyColour", Number2, $"SignStyle.ApplyColour(val={val})");
        }

        string hex = Hex(val);
        if (hex != null)
        {
            s.Color = hex;
        }
        else
        {
            problems?.Add("bad colour '" + val + "'");
        }
    }

    private static void ReadLetters(SignStyle s, string val, List<string> problems)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.ReadLetters", Number2,
                $"SignStyle.ReadLetters(s={s}, val={val}, problems={problems})");
        }

        if (val.Length == 0)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.ReadLetters:98", Number2,
                    $"SignStyle.ReadLetters: returns (line 230) - inputs (s={s}, val={val}, problems={problems})");
            }

            return;
        }

        foreach (string item in val.Split(','))
        {
            int c = item.IndexOf(':');
            int idx;
            string hex = c > 0 ? Hex(item.Substring(c + 1)) : null;
            if (c <= 0 || !int.TryParse(item.Substring(0, c), NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out idx) || idx < 0 || hex == null)
            {
                problems?.Add("bad letter colour '" + item + "'");
                continue;
            }

            s.Letters[idx] = hex;
        }
    }

    private static float Num(string v, float fallback, List<string> problems, string key)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.Num", Number2,
                $"SignStyle.Num(v={v}, fallback={fallback}, problems={problems}, key={key})");
        }

        float f;
        if (float.TryParse(v.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out f))
        {
            float num = f;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.Num:266", Number2, $"SignStyle.Num: returns {num} (line 266)");
            }

            return num;
        }

        problems?.Add("bad number for '" + key + "': '" + v + "'");
        {
            float numResult = fallback;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.Num:277", Number2, $"SignStyle.Num: returns {numResult} (line 277)");
            }

            return numResult;
        }
    }

    /// "#RRGGBB" (upper case) from "#rgb", "rgb", "#rrggbb" or "rrggbb"; null when it is not a colour.
    public static string Hex(string v)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.Hex", Number2, $"SignStyle.Hex(v={v})");
        }

        if (v == null)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.Hex:296", Number2, $"SignStyle.Hex: returns null (line 296) - inputs (v={v})");
            }

            return null;
        }

        v = v.Trim().TrimStart('#');
        if (v.Length == 3)
        {
            v = new string(new[] { v[0], v[0], v[1], v[1], v[Number22], v[Number23] });
        }

        if (v.Length != 6)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.Hex:312", Number2, $"SignStyle.Hex: returns null (line 312) - inputs (v={v})");
            }

            return null;
        }

        foreach (char ch in v)
        {
            if (!Uri.IsHexDigit(ch))
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Every("SignStyle.Hex:324", Number2,
                        $"SignStyle.Hex: returns null (line 324) - inputs (v={v})");
                }

                return null;
            }
        }

        {
            string hexResult = "#" + v.ToUpperInvariant();
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.Hex:335", Number2, $"SignStyle.Hex: returns {hexResult} (line 335)");
            }

            return hexResult;
        }
    }

    /// Keeps the numbers in range (a hand-edited or old value must not make the sign unreadable).
    public void Clamp()
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.Clamp", Number2,
                $"SignStyle.Clamp: size {Size}, spacing {Spacing}, align {Align}");
        }

        if (Size != 0f)
        {
            Size = Math.Max(MinSize, Math.Min(MaxSize, Size));
        }

        Spacing = Math.Max(-Number20, Math.Min(Number50, Spacing));
        if (Align != 'l' && Align != 'r')
        {
            Align = 'c';
        }

        Color = Hex(Color) ?? "#FFFFFF";
        if (Font == null)
        {
            Font = "";
        }
    }
}
