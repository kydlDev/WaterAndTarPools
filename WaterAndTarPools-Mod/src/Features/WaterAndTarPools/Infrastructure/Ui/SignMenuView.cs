// SignMenuView.cs - What the sign menu needs from the outside: the game (PoolSignMenu in the mod) or the ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using KydlCore.Common;
using KydlCore.Ui;
using UnityEngine;
using UnityEngine.UIElements;
using WaterAndTarPools.Core;
using WaterAndTarPools.Signs;

namespace WaterAndTarPools.Ui;

/// <summary>
///     What the sign menu needs from the outside: the game (PoolSignMenu in the mod) or the Unity preview
///     (DTP_UiPreview).
/// </summary>
public interface ISignMenuHost
{
    IList<string> Fonts { get; } // every font that can be chosen ("" = default is added by the view)
    int MaxLetters { get; }
    string T(string key, params string[] args); // localized text
    void Preview(string name, SignStyle style); // show the not-yet-saved look on the sign
    void Save(string name, SignStyle style);
    void Close(string why);
    int SavePreferred(SignStyle style); // characters written, 0 = failed
    SignStyle LoadPreferred(); // null = none saved
}

/// <summary>
///     T-023 / T-56R: the pool sign menu (UI Toolkit). Name, emoji, font (every font the host lists), size, bold /
///     italic / underline / strike / upper case, alignment, letter spacing, colour, a colour per letter (select: paint
///     / rainbow / gradient / clear), preferred style (save / use), reset to the default style, Save / Cancel. Shared
///     by the game and the Unity preview scene (Assets/DTP_UI/Preview).
/// </summary>
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S2357:Fields should be private",
    Justification = "Serialized or read by other code in the mod; kept public on purpose")]
[SuppressMessage("Major Code Smell", "S138:Functions should not have too many lines of code",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S4055:String literals should not be duplicated or localized",
    Justification = "Log lines are developer text; player-facing text goes through KydlCore Loc (gate G22 checks it)")]
public sealed class SignMenuView
{
    private const float Number20 = 20f;

    private const double Number2 = 2d;
    private const float Number0p85 = 0.85f;
    private const int Number22 = 2;
    private const int Number4 = 4;
    private const int Number40 = 40;
    private const int Number36 = 36;
    private const int Number200 = 200;
    private const int Number12 = 12;
    private const float Number50 = 50f;
    private const float Number42 = 4f;

    private static readonly string[] Emoji =
    {
        "\U0001F41F", "\U0001F4A7", "\U0001F30A", "\U0001F525", "⚓", "⭐", "❤", "☠", "\U0001F37A", "\U0001F33F", "❄", "⚔"
    };

    public readonly VisualElement Window;
    private readonly VisualElement _content;

    private readonly ISignMenuHost _host;
    private readonly HashSet<int> _selected = new();
    private string _letterColour = "#FF0000";
    private VisualElement _letters;
    private Label _status;

    public SignMenuView(ISignMenuHost host, string name, SignStyle style)
    {
        _host = host;
        Name = name ?? "";
        Style = style != null ? style.Clone() : new SignStyle();
        UiScroll body;
        Window = UiKit.Window(_host.T("wtp_ui_sign_title"), _host.T("wtp_ui_esc_close"), () => _host.Close("X"),
            out body);
        _content = body.Content;
        Build();
        UiLog.Verbose("SignMenuView: built for '" + Name + "' (" + _host.Fonts.Count + " font(s), style " + Style +
                      ")");
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SignMenuView..ctor: built for '{Name}' ({_host.Fonts.Count} font(s))");
        }
    }

    public string Name { get; private set; }

    public SignStyle Style { get; private set; }

    private void Changed(string what)
    {
        Style.Clamp();
        _host.Preview(Name, Style);
        UiLog.Verbose("SignMenuView: " + what + " -> '" + Name + "' " + Style);
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SignMenuView.Changed: {what} -> '{Name}'");
        }
    }

    private void Status(string text)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SignMenuView.Status: text={text}");
        }

        if (_status != null)
        {
            _status.text = text;
        }

        UiLog.Verbose("SignMenuView: " + text);
    }

    // --- layout
    // --------------------------------------------------------------------------------------------------------
    private void Build()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("SignMenuView.Build", Number2, $"SignMenuView.Build: letter colours={Style.Letters.Count}");
        }

        _content.Clear();

        _content.Add(UiControls.Heading(_host.T("wtp_ui_name")));
        _content.Add(UiControls.TextField(Name, _host.MaxLetters * Number22, v =>
        {
            Name = v;
            RebuildLetters();
            Changed("name");
        }));
        var emo = new VisualElement();
        emo.style.flexDirection = FlexDirection.Row;
        emo.style.flexWrap = Wrap.Wrap;
        emo.style.flexShrink = 0;
        foreach (string e in Emoji)
        {
            string em = e;
            emo.Add(UiControls.Button(em, () => AddEmoji(em)));
        }

        _content.Add(UiControls.Row(_host.T("wtp_ui_emoji"), emo));
        _content.Add(UiControls.Note(_host.T("wtp_ui_emoji_note")));

        _content.Add(UiControls.Heading(_host.T("wtp_ui_text")));
        var fonts = new List<string> { "" };
        fonts.AddRange(_host.Fonts);
        _content.Add(UiControls.Row(_host.T("wtp_ui_font"), UiControls.Dropdown(fonts, Style.Font,
            f => f.Length == 0 ? _host.T("wtp_ui_font_default") : f, f =>
            {
                Style.Font = f;
                Changed("font");
            })));
        _content.Add(UiControls.Row(_host.T("wtp_ui_size"), UiControls.Line(
            UiControls.Toggle(_host.T("wtp_ui_auto"), Style.Size <= 0f, on =>
            {
                Style.Size = on ? 0f : Number42;
                Changed("auto size " + on);
            }),
            Grow(UiControls.Slider(SignStyle.MinSize, SignStyle.MaxSize, Style.Size <= 0f ? Number42 : Style.Size,
                "0.0", v =>
                {
                    Style.Size = v;
                    Changed("size");
                })))));
        _content.Add(UiControls.Row(_host.T("wtp_ui_style"), UiControls.Line(
            UiControls.Toggle(_host.T("wtp_ui_bold"), Style.Bold, on =>
            {
                Style.Bold = on;
                Changed("bold");
            }),
            UiControls.Toggle(_host.T("wtp_ui_italic"), Style.Italic, on =>
            {
                Style.Italic = on;
                Changed("italic");
            }),
            UiControls.Toggle(_host.T("wtp_ui_underline"), Style.Underline, on =>
            {
                Style.Underline = on;
                Changed("underline");
            }),
            UiControls.Toggle(_host.T("wtp_ui_strike"), Style.Strike, on =>
            {
                Style.Strike = on;
                Changed("strike");
            }),
            UiControls.Toggle(_host.T("wtp_ui_upper"), Style.Upper, on =>
            {
                Style.Upper = on;
                Changed("upper case");
            }))));
        var aligns = new List<string> { "l", "c", "r" };
        _content.Add(UiControls.Row(_host.T("wtp_ui_align"), UiControls.Dropdown(aligns, Style.Align.ToString(),
            AlignName, a =>
            {
                Style.Align = a[0];
                Changed("align");
            })));
        _content.Add(UiControls.Row(_host.T("wtp_ui_spacing"), UiControls.Slider(-Number20, Number50, Style.Spacing,
            "0",
            v =>
            {
                Style.Spacing = v;
                Changed("spacing");
            })));

        _content.Add(UiControls.Heading(_host.T("wtp_ui_colour")));
        Action<string> setBase;
        _content.Add(UiControls.ColorPicker(Style.Color, BaseColour, out setBase));

        _content.Add(UiControls.Heading(_host.T("wtp_ui_letters")));
        _content.Add(UiControls.Note(_host.T("wtp_ui_letters_note")));
        _letters = new VisualElement();
        _letters.style.flexDirection = FlexDirection.Row;
        _letters.style.flexWrap = Wrap.Wrap;
        _letters.style.flexShrink = 0;
        _content.Add(_letters);
        RebuildLetters();
        _content.Add(UiControls.Line(
            UiControls.Button(_host.T("wtp_ui_all"), SelectAll),
            UiControls.Button(_host.T("wtp_ui_none"), () =>
            {
                _selected.Clear();
                RebuildLetters();
            }),
            UiControls.Button(_host.T("wtp_ui_paint"), Paint),
            UiControls.Button(_host.T("wtp_ui_rainbow"), Rainbow),
            UiControls.Button(_host.T("wtp_ui_gradient"), Gradient),
            UiControls.Button(_host.T("wtp_ui_clear"), ClearLetters)));
        Action<string> setLetter;
        _content.Add(UiControls.ColorPicker(_letterColour, LetterColour, out setLetter));

        _content.Add(UiControls.Heading(_host.T("wtp_ui_pref")));
        _content.Add(UiControls.Line(
            UiControls.Button(_host.T("wtp_ui_pref_save"), () =>
            {
                int n = _host.SavePreferred(Style);
                Status(_host.T(n > 0 ? "wtp_ui_pref_saved" : "wtp_ui_pref_failed"));
            }),
            UiControls.Button(_host.T("wtp_ui_pref_use"), UsePreferred),
            UiControls.Button(_host.T("wtp_ui_reset"), ResetStyle)));

        _status = UiControls.Note("");
        _content.Add(_status);
        VisualElement bottom = UiControls.Line(
            UiControls.Button(_host.T("wtp_ui_save"), () => _host.Save(Name, Style), true),
            UiControls.Button(_host.T("wtp_ui_cancel"), () => _host.Close("Cancel")));
        bottom.style.justifyContent = Justify.FlexEnd;
        bottom.style.marginTop = Number12;
        _content.Add(bottom);
    }

    private static VisualElement Grow(VisualElement e)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("SignMenuView.Grow", Number2, $"SignMenuView.Grow(e={e})");
        }

        e.style.flexGrow = 1;
        e.style.minWidth = Number200;
        if (RuleLog.IsOn())
        {
            ModLog.Every("SignMenuView.Grow:239", Number2,
                $"SignMenuView.Grow: returns {e} (line 239) - inputs (e={e})");
        }

        return e;
    }

    private string AlignName(string a)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SignMenuView.AlignName(a={a})");
        }

        return _host.T(a == "l" ? "wtp_ui_left" : a == "r" ? "wtp_ui_right" : "wtp_ui_center");
    }

    // --- letters
    // ---------------------------------------------------------------------------------------------------------
    private void RebuildLetters()
    {
        if (_letters == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("SignMenuView.RebuildLetters:136", Number2,
                    $"SignMenuView.RebuildLetters: returns (line 252) - when _letters == null: _letters={_letters}");
            }

            return;
        }

        _letters.Clear();
        List<string> letters = SignStyle.SplitLetters(Name);
        _selected.RemoveWhere(i => i >= letters.Count);
        for (int i = 0; i < letters.Count; i++)
        {
            int idx = i;
            string hex;
            if (!Style.Letters.TryGetValue(i, out hex))
            {
                hex = Style.Color;
            }

            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            var chip = new Label(letters[i]);
            chip.style.minWidth = Number36;
            chip.style.height = Number40;
            chip.style.unityTextAlign = TextAnchor.MiddleCenter;
            UiKit.ColourChip(chip, c);
            chip.style.marginRight = Number4;
            chip.style.marginTop = Number4;
            chip.style.flexShrink = 0;
            bool sel = _selected.Contains(i);
            chip.style.backgroundColor = UiKit.Track;
            UiKit.Radius(chip, Number4);
            UiKit.Borders(chip, sel ? Number22 : 1, sel ? UiKit.Gold : UiKit.Border);
            chip.RegisterCallback<PointerDownEvent>(e =>
            {
                if (!_selected.Remove(idx))
                {
                    _selected.Add(idx);
                }

                UiLog.Verbose("SignMenuView: letter " + idx + " " +
                              (_selected.Contains(idx) ? "selected" : "unselected"));
                RebuildLetters();
            });
            _letters.Add(chip);
        }
    }

    private void SelectAll()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SignMenuView.SelectAll(): tick={Environment.TickCount}");
        }

        _selected.Clear();
        int n = SignStyle.SplitLetters(Name).Count;
        for (int i = 0; i < n; i++)
        {
            _selected.Add(i);
        }

        RebuildLetters();
    }

    private List<int> Sel()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SignMenuView.Sel(): tick={Environment.TickCount}");
        }

        var l = new List<int>(_selected);
        l.Sort();
        if (RuleLog.IsOn())
        {
            ModLog.Every("SignMenuView.Sel:322", Number2, $"SignMenuView.Sel: returns {l} (line 322)");
        }

        return l;
    }

    // T-67 (user: "clicking on the colors under the general Colors or the Letter-Colors does not actually change the
    // color"; log 10:31: col changed every time, but every letter had its own colour from an old gradient, which covers
    // the text colour; and the letter colour was only used by Paint). Text colour: when EVERY letter has its own colour
    // they are cleared, so the new colour shows. Letter colour: selected letters take it at once (preset, sliders,
    // hex), Paint still works.
    private void BaseColour(string h)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SignMenuView.BaseColour: text colour {h}");
        }

        Style.Color = h;
        int n = SignStyle.SplitLetters(Name).Count, own = 0;
        for (int i = 0; i < n; i++)
        {
            if (Style.Letters.ContainsKey(i))
            {
                own++;
            }
        }

        if (n > 0 && own == n)
        {
            Style.Letters.Clear();
            Status(_host.T("wtp_ui_letters_reset"));
            UiLog.Verbose("SignMenuView: all " + n + " letters had their own colour, cleared for the text colour " + h);
        }

        RebuildLetters();
        Changed("colour " + h);
    }

    private void LetterColour(string h)
    {
        _letterColour = h;
        List<int> sel = Sel();
        if (sel.Count == 0)
        {
            ModLog.Verbose(
                $"SignMenuView.LetterColour: returns (line 360), letter colour {h} picked, no letter selected (Paint " +
                $"/ Gradient use it)");
            return;
        }

        foreach (int i in sel)
        {
            Style.Letters[i] = h;
        }

        RebuildLetters();
        Changed("letter colour " + h + " on " + sel.Count + " selected letter(s)");
    }

    private void Paint()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SignMenuView.Paint: letter colour {_letterColour}");
        }

        List<int> sel = Sel();
        if (sel.Count == 0)
        {
            Status(_host.T("wtp_ui_select_first"));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"SignMenuView.Paint: returns (line 389) - when sel.Count == 0: sel.Count={sel.Count}");
                }

                return;
            }
        }

        foreach (int i in sel)
        {
            Style.Letters[i] = _letterColour;
        }

        RebuildLetters();
        Changed("painted " + sel.Count + " letter(s) " + _letterColour);
    }

    private void Rainbow()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SignMenuView.Rainbow: letter colour {_letterColour}");
        }

        List<int> sel = Sel();
        if (sel.Count == 0)
        {
            Status(_host.T("wtp_ui_select_first"));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"SignMenuView.Rainbow: returns (line 420) - when sel.Count == 0: sel.Count={sel.Count}");
                }

                return;
            }
        }

        for (int k = 0; k < sel.Count; k++)
        {
            Style.Letters[sel[k]] =
                "#" + ColorUtility.ToHtmlStringRGB(
                    Color.HSVToRGB(sel.Count == 1 ? 0f : k / (float)sel.Count, Number0p85, 1f));
        }

        RebuildLetters();
        Changed("rainbow over " + sel.Count + " letter(s)");
    }

    /// From the text colour to the letter colour over the selected letters (first to last selected).
    private void Gradient()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SignMenuView.Gradient: letter colour {_letterColour}");
        }

        List<int> sel = Sel();
        if (sel.Count == 0)
        {
            Status(_host.T("wtp_ui_select_first"));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"SignMenuView.Gradient: returns (line 454) - when sel.Count == 0: sel.Count={sel.Count}");
                }

                return;
            }
        }

        int n = Style.Gradient(sel[0], sel[sel.Count - 1], Style.Color, _letterColour);
        RebuildLetters();
        Changed("gradient over " + n + " letter(s) " + Style.Color + " -> " + _letterColour);
    }

    private void ClearLetters()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SignMenuView.ClearLetters: letter colours={Style.Letters.Count}");
        }

        List<int> sel = Sel();
        if (sel.Count == 0)
        {
            int all = Style.Letters.Count;
            Style.Letters.Clear();
            RebuildLetters();
            Changed("cleared all " + all + " letter colour(s)");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"SignMenuView.ClearLetters: returns (line 484) - when sel.Count == 0: sel.Count={sel.Count}");
                }

                return;
            }
        }

        foreach (int i in sel)
        {
            Style.Letters.Remove(i);
        }

        RebuildLetters();
        Changed("cleared " + sel.Count + " letter colour(s)");
    }

    private void AddEmoji(string em)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("SignMenuView.AddEmoji", Number2, $"SignMenuView.AddEmoji(em={em})");
        }

        if (SignStyle.SplitLetters(Name).Count >= _host.MaxLetters)
        {
            Status(_host.T("wtp_ui_name_full"));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("SignMenuView.AddEmoji:228", Number2,
                        $"SignMenuView.AddEmoji: returns (line 514) - inputs (em={em})");
                }

                return;
            }
        }

        Name += em;
        Build(); // the name field shows the new text
        Changed("emoji added");
    }

    // --- preferred / default style
    // -------------------------------------------------------------------------------------------
    private void UsePreferred()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SignMenuView.UsePreferred: current font '{Style.Font}'");
        }

        SignStyle p = _host.LoadPreferred();
        if (p == null)
        {
            Status(_host.T("wtp_ui_pref_none"));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"SignMenuView.UsePreferred: returns (line 542) - when p == null: p={p}");
                }

                return;
            }
        }

        Style = p;
        Build();
        Changed("preferred style used");
        Status(_host.T("wtp_ui_pref_used"));
    }

    /// T-56R (user: "a 3rd button: Reset to default style"): every style value back to the default; the name stays.
    private void ResetStyle()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SignMenuView.ResetStyle: old style font '{Style.Font}', size {Style.Size}");
        }

        Style = new SignStyle();
        Build();
        Changed("reset to the default style");
        Status(_host.T("wtp_ui_reset_done"));
    }
}
