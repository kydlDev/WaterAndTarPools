// SignStyle.Part2.cs - more members of SignStyle (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

public sealed partial class SignStyle
{
    private static int Channel(string hex, int k)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SignStyle.Channel(hex={hex}, k={k})");
        }

        return Convert.ToInt32(hex.Substring(1 + k * Number22, Number23), 16);
    }

    private static string Mix(string a, string b, float t)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SignStyle.Mix(a={a}, b={b}, t={t})");
        }

        var sb = new StringBuilder("#");
        for (int k = 0; k < Number3; k++)
        {
            sb.Append(((int)Math.Round(Channel(a, k) + (Channel(b, k) - Channel(a, k)) * t)).ToString("X2"));
        }

        {
            string toString = sb.ToString();
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"SignStyle.Mix: returns {toString} (line 470)");
            }

            return toString;
        }
    }

    // --- rich text for the sign's TextMeshPro text (font and size are set on the text object itself)
    // --------------------
    /// Emoji (user: "force emoji display font to be their normal font"): pictographs above the basic plane, a letter
    /// with the emoji selector U+FE0F, or a symbol from the arrows / dingbats blocks on.
    public static bool IsEmoji(string letter)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.IsEmoji", Number2, $"SignStyle.IsEmoji(letter={letter})");
        }

        int cp = CodePointOf(letter);
        return cp > 0 && (cp >= 0x1F000 || letter.IndexOf('\uFE0F') >= 0 ||
                          (cp >= 0x2190 && CharUnicodeInfo.GetUnicodeCategory(letter, 0) ==
                              UnicodeCategory.OtherSymbol));
    }

    /// The name with this style as TextMeshPro rich text. ' < ' and ' > ' typed by a player are shown as letters, never
    /// read as tags. `emojiFont` (a TextMeshPro font name the text can reach) is put around every emoji, so emoji keep
    /// the emoji font whatever Font is.
    public string Render(string name)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.Render", Number2, $"SignStyle.Render(name={name})");
        }

        return Render(name, null);
    }

    public string Render(string name, string emojiFont)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.Render", Number2, $"SignStyle.Render(name={name}, emojiFont={emojiFont})");
        }

        var sb = new StringBuilder();
        sb.Append("<align=").Append(AlignWord()).Append('>');
        if (Spacing != 0f)
        {
            sb.Append("<cspace=").Append((Spacing / Number100).ToString("0.###", CultureInfo.InvariantCulture))
                .Append("em>");
        }

        if (Bold)
        {
            sb.Append("<b>");
        }

        if (Italic)
        {
            sb.Append("<i>");
        }

        if (Underline)
        {
            sb.Append("<u>");
        }

        if (Strike)
        {
            sb.Append("<s>");
        }

        if (Upper)
        {
            sb.Append("<uppercase>");
        }

        sb.Append("<color=").Append(Color).Append('>');
        List<string> letters = SplitLetters(name);
        for (int i = 0; i < letters.Count; i++)
        {
            string letter = Safe(letters[i]), hex;
            if (!string.IsNullOrEmpty(emojiFont) && IsEmoji(letters[i]))
            {
                letter = "<font=\"" + emojiFont + "\">" + letter + "</font>";
            }

            if (Letters.TryGetValue(i, out hex) && hex != Color)
            {
                sb.Append("<color=").Append(hex).Append('>').Append(letter).Append("</color>");
            }
            else
            {
                sb.Append(letter);
            }
        }

        sb.Append("</color>");
        {
            string toString = sb.ToString();
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.Render:569", Number2, $"SignStyle.Render: returns {toString} (line 569)");
            }

            return toString;
        }
    }

    /// The name for a UI Toolkit label (the pool menu): the same colours, bold, italic, underline, strike and upper
    /// case;
    /// alignment, letter spacing and fonts are left out (UI Toolkit's rich text does not have them). ' < ' / ' > '
    /// typed by a player become look-alike brackets.
    public string RenderForUi(string name)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.RenderForUi", Number2, $"SignStyle.RenderForUi(name={name})");
        }

        var sb = new StringBuilder();
        if (Bold)
        {
            sb.Append("<b>");
        }

        if (Italic)
        {
            sb.Append("<i>");
        }

        if (Underline)
        {
            sb.Append("<u>");
        }

        if (Strike)
        {
            sb.Append("<s>");
        }

        sb.Append("<color=").Append(Color).Append('>');
        List<string> letters = SplitLetters(Upper ? (name ?? "").ToUpperInvariant() : name);
        for (int i = 0; i < letters.Count; i++)
        {
            string letter = SafeLetter(letters[i]), hex;
            if (Letters.TryGetValue(i, out hex) && hex != Color)
            {
                sb.Append("<color=").Append(hex).Append('>').Append(letter).Append("</color>");
            }
            else
            {
                sb.Append(letter);
            }
        }

        sb.Append("</color>");
        if (Strike)
        {
            sb.Append("</s>");
        }

        if (Underline)
        {
            sb.Append("</u>");
        }

        if (Italic)
        {
            sb.Append("</i>");
        }

        if (Bold)
        {
            sb.Append("</b>");
        }

        {
            string toString = sb.ToString();
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.RenderForUi:648", Number2,
                    $"SignStyle.RenderForUi: returns {toString} (line 648)");
            }

            return toString;
        }
    }

    private static int CodePointOf(string letter)
    {
        int cp = 0;
        if (!string.IsNullOrEmpty(letter))
        {
            cp = char.IsSurrogatePair(letter, 0) ? char.ConvertToUtf32(letter, 0) : letter[0];
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.CodePointOf", Number2, $"SignStyle.CodePointOf: returns {cp} (letter={letter})");
        }

        return cp;
    }

    private string AlignWord()
    {
        string word = "center";
        if (Align == 'l')
        {
            word = "left";
        }
        else if (Align == 'r')
        {
            word = "right";
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.AlignWord", Number2, $"SignStyle.AlignWord: returns {word} (align={Align})");
        }

        return word;
    }

    /// The angle brackets of a letter swapped for look-alikes that cannot be read as rich-text tags.
    private static string SafeLetter(string letter)
    {
        string result = letter;
        if (letter == "<")
        {
            result = "\u2039";
        }
        else if (letter == ">")
        {
            result = "\u203a";
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.SafeLetter", Number2, $"SignStyle.SafeLetter: returns {result} (letter={letter})");
        }

        return result;
    }

    private static string Safe(string letter)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.Safe", Number2, $"SignStyle.Safe(letter={letter})");
        }

        if (letter == "<")
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.Safe:246", Number2,
                    $"SignStyle.Safe: returns \"<noparse><</noparse>\" (line 667) - inputs (letter={letter})");
            }

            return "<noparse><</noparse>";
        }

        if (letter == ">")
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.Safe:247", Number2,
                    $"SignStyle.Safe: returns \"<noparse>></noparse>\" (line 678) - inputs (letter={letter})");
            }

            return "<noparse>></noparse>";
        }

        {
            string safe = letter;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.Safe:688", Number2, $"SignStyle.Safe: returns {safe} (line 688)");
            }

            return safe;
        }
    }

    /// Short form for the debug log.
    public override string ToString()
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.ToString", Number2, $"SignStyle.ToString(): tick={Environment.TickCount}");
        }

        return Serialize();
    }
}
