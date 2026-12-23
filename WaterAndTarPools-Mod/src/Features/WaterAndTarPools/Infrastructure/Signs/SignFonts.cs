// SignFonts.cs - T-023 (user: "font (drop-down based on all fonts loaded into the game)"): the ...

using System;
using System.Collections.Generic;
using KydlCore.Common;
using TMPro;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

/// <summary>
///     T-023 (user: "font (drop-down based on all fonts loaded into the game)"): the TextMeshPro fonts loaded in the
///     game, by name, and putting a style's font / size on a sign's text. The list is made once per session (fonts the
///     game loads later are picked up by Refresh).
/// </summary>
internal static class SignFonts
{
    private const double LogSeconds = 2d;

    private static readonly Dictionary<string, TMP_FontAsset> ByName = new();
    private static readonly List<string> Names = new();
    private static int _reported;

    private static string _emoji;
    private static bool _emojiChecked;

    /// T-56R (user: "force emoji display font to be their normal font"): the game's emoji font. Registered with
    /// TextMeshPro so a &lt;font="..."&gt; tag around each emoji (SignStyle.Render) finds it, whatever font the name
    /// uses. null = none loaded.
    internal static string EmojiFont
    {
        get
        {
            if (_emojiChecked)
            {
                return _emoji;
            }

            _emojiChecked = true;
            if (Names.Count == 0)
            {
                Refresh();
            }

            foreach (string n in new[] { "NotoEmoji-Regular SDF", "NotoEmoji-Light SDF" })
            {
                TMP_FontAsset f;
                if (!ByName.TryGetValue(n, out f) || f == null)
                {
                    continue;
                }

                MaterialReferenceManager.AddFontAsset(f);
                _emoji = n;
                break;
            }

            ModLog.Verbose("SignFonts: emoji font for signs: " + (_emoji ?? "none found (emoji use the name's font)"));
            return _emoji;
        }
    }

    /// Every font name (sorted); "" (the sign's default font) is not in the list.
    internal static IList<string> All()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("SignFonts.All", LogSeconds, $"SignFonts.All: cached names={Names.Count}");
        }

        if (Names.Count == 0)
        {
            Refresh();
        }

        {
            List<string> allResult = Names;
            if (RuleLog.IsOn())
            {
                ModLog.Every("SignFonts.All:29", LogSeconds, $"SignFonts.All: returns {allResult} (line 29)");
            }

            return allResult;
        }
    }

    internal static int Refresh()
    {
        ByName.Clear();
        Names.Clear();
        foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
        {
            if (f == null || string.IsNullOrEmpty(f.name) || ByName.ContainsKey(f.name))
            {
                continue;
            }

            ByName[f.name] = f;
            Names.Add(f.name);
        }

        Names.Sort(StringComparer.OrdinalIgnoreCase);
        ModLog.Verbose("SignFonts: " + Names.Count + " TextMeshPro font(s) loaded: " + string.Join(", ", Names));
        if (_reported++ == 0)
        {
            ReportEmoji();
        }

        {
            int refresh = Names.Count;
            if (RuleLog.IsOn())
            {
                ModLog.Every("SignFonts.Refresh:43", LogSeconds, $"SignFonts.Refresh: returns {refresh} (line 43)");
            }

            return refresh;
        }
    }

    /// Emoji on signs (user: "Valheim allows some emoji usage into signs"): what the game's TextMeshPro has for them,
    /// for the debug log.
    private static void ReportEmoji()
    {
        TMP_SpriteAsset sa = TMP_Settings.defaultSpriteAsset;
        ModLog.Verbose("SignFonts: default sprite asset " +
                       (sa != null
                           ? "'" + sa.name + "' with " + SpriteCount(sa) + " sprite(s)"
                           : "none") +
                       ", emoji fallback sprite assets " + (TMP_Settings.emojiFallbackTextAssets != null
                           ? TMP_Settings.emojiFallbackTextAssets.Count
                           : 0));
    }

    /// Puts the style's font and size on the text. `defFont` / `defMin` / `defMax` are the sign's own (kept from the
    /// prefab).
    internal static string Apply(TMP_Text text, SignStyle style, TMP_FontAsset defFont, float defMin, float defMax)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("SignFonts.Apply", LogSeconds,
                $"SignFonts.Apply(text={text}, style={style}, defFont={defFont}, defMin={defMin}, defMax={defMax})");
        }

        string result = "no text object";
        if (text != null)
        {
            TMP_FontAsset f = ResolveFont(style);
            text.font = f != null ? f : defFont;
            SetSize(text, style, defMin, defMax);
            string face = NeutralFace(text);
            string fontName = f != null ? f.name : "default" + MissingFontNote(style.Font);
            ModLog.Verbose($"SignFonts.Apply: font {fontName}, size {style.Size}, face {face}");
            result = "font " + fontName + ", size " + (style.Size <= 0f ? "auto" : style.Size.ToString("0.0")) +
                     ", " + face;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("SignFonts.Apply:82", LogSeconds, $"SignFonts.Apply: returns {result} (text={text})");
        }

        return result;
    }

    /// The font asset of the style's font name (the list is refreshed once when it is not known); null = none.
    private static TMP_FontAsset ResolveFont(SignStyle style)
    {
        TMP_FontAsset f = null;
        if (!string.IsNullOrEmpty(style.Font) && (!ByName.TryGetValue(style.Font, out f) || f == null))
        {
            Refresh();
            ByName.TryGetValue(style.Font, out f);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("SignFonts.ResolveFont", LogSeconds, $"SignFonts.ResolveFont: returns {f} " +
                                                              $"(font={style.Font})");
        }

        return f;
    }

    /// Auto size between the sign's own limits, or the style's fixed size.
    private static void SetSize(TMP_Text text, SignStyle style, float defMin, float defMax)
    {
        bool auto = style.Size <= 0f;
        text.enableAutoSizing = auto;
        if (auto)
        {
            text.fontSizeMin = defMin;
            text.fontSizeMax = defMax;
        }
        else
        {
            text.fontSize = style.Size;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("SignFonts.SetSize", LogSeconds, $"SignFonts.SetSize: auto={auto}, size={style.Size}");
        }
    }

    private static int SpriteCount(TMP_SpriteAsset sa)
    {
        int count = sa.spriteCharacterTable != null ? sa.spriteCharacterTable.Count : 0;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SignFonts.SpriteCount: returns {count} (asset={sa.name})");
        }

        return count;
    }

    private static string MissingFontNote(string font)
    {
        string note = string.IsNullOrEmpty(font) ? "" : " ('" + font + "' not loaded)";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SignFonts.MissingFontNote: returns '{note}' (font={font})");
        }

        return note;
    }

    /// T-56R2 (user: "colors are darker than it should be"): the game's sign text material has a dark ink face colour,
    /// and TextMeshPro multiplies every letter colour with it (cream came out dark teal, red nearly black). Each pool
    /// sign gets its own material instance (fontMaterial) with a white face colour and a white base colour, so the
    /// colours on the sign are the ones picked in the menu.
    private static string NeutralFace(TMP_Text text)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("SignFonts.NeutralFace", LogSeconds, $"SignFonts.NeutralFace(text={text})");
        }

        Material m = text.fontMaterial; // per-text instance (the shared font material is not touched)
        string before = "?";
        if (m != null && m.HasProperty(ShaderUtilities.ID_FaceColor))
        {
            before = "#" + ColorUtility.ToHtmlStringRGBA(m.GetColor(ShaderUtilities.ID_FaceColor));
            // T-59b (user: "a bit more brighter"): [Visuals] SignTextBrightness lifts the face colour above white
            // (HDR), so the picked colours read brighter
            float b = ModSettings.SignTextBrightness != null ? ModSettings.SignTextBrightness.Value : 1f;
            m.SetColor(ShaderUtilities.ID_FaceColor, new Color(b, b, b, 1f));
            before += " -> x" + b.ToString("0.00");
        }

        string baseBefore = "#" + ColorUtility.ToHtmlStringRGBA(text.color);
        text.color = Color.white;
        {
            string neutralFace = "face colour " + before + ", base colour " + baseBefore + " -> white (material '" +
                                 (m != null ? m.name : "none") + "', shader '" +
                                 (m != null && m.shader != null ? m.shader.name : "?") + "')";
            if (RuleLog.IsOn())
            {
                ModLog.Every("SignFonts.NeutralFace:114", LogSeconds,
                    $"SignFonts.NeutralFace: returns {neutralFace} (line 114)");
            }

            return neutralFace;
        }
    }
}
