// SignMenuView.Part2.cs - more members of SignMenuView (class split: no class over 500 lines)

using System.Collections.Generic;
using KydlCore.Common;
using WaterAndTarPools.Core;
using WaterAndTarPools.Signs;

namespace WaterAndTarPools.Ui;

public sealed partial class SignMenuView
{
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
            ModLog.Every("SignMenuView.AddEmoji", LogSeconds, $"SignMenuView.AddEmoji(em={em})");
        }

        if (SignStyle.SplitLetters(Name).Count >= _host.MaxLetters)
        {
            Status(_host.T("wtp_ui_name_full"));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("SignMenuView.AddEmoji:228", LogSeconds,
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
