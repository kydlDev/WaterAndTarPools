// SignMenuView.Part3.cs - more members of SignMenuView (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Ui;
using UnityEngine;
using UnityEngine.UIElements;
using WaterAndTarPools.Core;
using WaterAndTarPools.Signs;

namespace WaterAndTarPools.Ui;

public sealed partial class SignMenuView
{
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
}
