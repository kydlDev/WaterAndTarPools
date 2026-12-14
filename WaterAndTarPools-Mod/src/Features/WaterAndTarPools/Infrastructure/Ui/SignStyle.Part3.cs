// SignStyle.Part3.cs - more members of SignStyle (class split: no class over 500 lines)

using System.Collections.Generic;
using System.Globalization;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

public sealed partial class SignStyle
{
    // --- letters
    // ------------------------------------------------------------------------------------------------------
    /// The letters of a name as text elements (an emoji or a letter with an accent mark stays one letter).
    public static List<string> SplitLetters(string name)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SignStyle.SplitLetters", Number2, $"SignStyle.SplitLetters(name={name})");
        }

        var list = new List<string>();
        if (string.IsNullOrEmpty(name))
        {
            List<string> splitLetters = list;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.SplitLetters:148", Number2,
                    $"SignStyle.SplitLetters: returns {splitLetters} (line 385)");
            }

            return splitLetters;
        }

        TextElementEnumerator e = StringInfo.GetTextElementEnumerator(name);
        while (e.MoveNext())
        {
            list.Add((string)e.Current);
        }

        {
            List<string> splitLettersResult = list;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SignStyle.SplitLetters:151", Number2,
                    $"SignStyle.SplitLetters: returns {splitLettersResult} (line 402)");
            }

            return splitLettersResult;
        }
    }

    /// Colours from `from` to `to` over the letters first..last (inclusive). Returns the number of letters coloured.
    public int Gradient(int first, int last, string from, string to)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SignStyle.Gradient(first={first}, last={last}, from={from}, to={to})");
        }

        string a = Hex(from), b = Hex(to);
        if (a == null || b == null || first < 0 || last < first)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose(
                    $"SignStyle.Gradient: returns 0 (line 423) - inputs (first={first}, last={last}, from={from}, " +
                    $"to={to})");
            }

            return 0;
        }

        for (int i = first; i <= last; i++)
        {
            float t = last == first ? 0f : (i - first) / (float)(last - first);
            Letters[i] = Mix(a, b, t);
        }

        {
            int gradient = last - first + 1;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"SignStyle.Gradient: returns {gradient} (line 440)");
            }

            return gradient;
        }
    }
}
