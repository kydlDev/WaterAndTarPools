// SignFonts.cs - T-023 (user: "font (drop-down based on all fonts loaded into the game)"): the ...

using System;
using System.Collections.Generic;
using KydlCore.Common;
using TMPro;
using UnityEngine;

namespace WaterAndTarPools.Signs;

/// <summary>
///     T-023 (user: "font (drop-down based on all fonts loaded into the game)"): the TextMeshPro fonts loaded in the
///     game, by name, and putting a style's font / size on a sign's text. The list is made once per session (fonts the
///     game loads later are picked up by Refresh).
/// </summary>
internal static class SignFonts
{
    private const double LogSeconds = 2d;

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
            TMP_FontAsset f = KyFonts.Find(style.Font);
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
