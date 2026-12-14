// TarPoolDiagnostics.cs - Grid checks, pool identity text and the explanation of water receiver selection. Kept ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Grid checks, pool identity text and the explanation of water receiver selection. Kept separate from TarPool so
///     the production deposit class stays under the project's class-size limit (PROJECT_RULES rule 8) and does not
///     format debug-only candidate lists on strokes.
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
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class TarPoolDiagnostics
{
    private const double Number2 = 2d;
    private const int Number512 = 512;

    /// Test-log explanation of every loaded water-volume candidate at a landing point. Each candidate is a separate log
    /// line.
    internal static List<string> DescribeWaterSelection(Vector3 p, LiquidVolume selected)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPoolDiagnostics.DescribeWaterSelection(p={p}, selected={selected})");
        }

        var lines = new List<string>();
        int water = 0;
        int other = 0;
        foreach (LiquidVolume v in TarPits.All)
        {
            if (v == null)
            {
                continue;
            }

            if (v.m_liquidType != LiquidType.Water)
            {
                other++;
                continue;
            }

            water++;
            bool pump = TarPits.IsPumpPool(v);
            bool geometry = v.m_width > 0 && v.m_width <= 512 && v.m_scale > 0f && !float.IsNaN(v.m_scale) &&
                            !float.IsInfinity(v.m_scale);
            bool inside = geometry && GridCoversPoint(v, p);
            bool margin = inside && TarPits.Contains(v, p, 1.5f);
            string decision;
            if (!geometry)
            {
                decision = "REJECT invalid grid geometry";
            }
            else if (!inside)
            {
                decision = "REJECT landing point outside grid";
            }
            else if (!margin)
            {
                decision = "REJECT landing point within 1.5m edge safety margin";
            }
            else if (!pump)
            {
                decision = "REJECT non-pump water pool";
            }
            else if (ReferenceEquals(v, selected))
            {
                decision = "SELECTED";
            }
            else
            {
                decision = "ELIGIBLE but not selected (another eligible pool has a nearer centre)";
            }

            lines.Add("pool selection candidate: poolId=" + v.GetInstanceID() + " name=\"" + v.name + "\" pos=" +
                      v.transform.position.ToString("0.0") +
                      " pumpPool=" + pump + " grid=" + v.m_width + "x" + v.m_width + " cell=" +
                      v.m_scale.ToString("0.000", CultureInfo.InvariantCulture) +
                      " coversPoint=" + inside + " selectionMargin=" + margin + " decision=\"" + decision + "\"");
        }

        lines.Insert(0, "pool selection scan: landing=" + p.ToString("0.00") + " waterCandidates=" + water +
                        " nonWaterVolumesIgnored=" + other +
                        " selected=" + (selected != null
                            ? "poolId=" + selected.GetInstanceID()
                            : "none (a fresh pump pool would be spawned unless the point is sea/lake water)"));
        {
            List<string> describeWaterSelection = lines;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"TarPoolDiagnostics.DescribeWaterSelection: returns {describeWaterSelection} (line 49)");
            }

            return describeWaterSelection;
        }
    }

    internal static bool HasUsableGridGeometry(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.HasUsableGridGeometry", Number2,
                $"TarPoolDiagnostics.HasUsableGridGeometry(v={v})");
        }

        return v != null && v.m_width > 0 && v.m_width <= Number512 &&
               v.m_scale > 0f && !float.IsNaN(v.m_scale) && !float.IsInfinity(v.m_scale);
    }

    internal static bool GridCoversPoint(LiquidVolume v, Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPoolDiagnostics.GridCoversPoint(v={v}, p={p})");
        }

        if (!HasUsableGridGeometry(v))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPoolDiagnostics.GridCoversPoint: returns false (line 62) - inputs (v={v}, p={p})");
            }

            return false;
        }

        {
            bool inGrid = TarPits.InGrid(v, TarPits.ToGrid(v, p));
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPoolDiagnostics.GridCoversPoint: returns {inGrid} (line 63)");
            }

            return inGrid;
        }
    }

    /// Diagnostic identity for test and verbose deposit logs. Instance ID is stable for the lifetime of this Unity
    /// object (not across game sessions).
    internal static string DescribeVolume(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.DescribeVolume", Number2, $"TarPoolDiagnostics.DescribeVolume(v={v})");
        }

        if (v == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPoolDiagnostics.DescribeVolume:70", Number2,
                    $"TarPoolDiagnostics.DescribeVolume: returns \"pool=<none/destroyed>\" (line 70) - inputs (v={v})");
            }

            return "pool=<none/destroyed>";
        }

        int w = v.m_width;
        long expected = w >= 0 ? (w + 1L) * (w + 1L) : -1L;
        int depths = -1, heights = -1;
        bool ready = false;
        string gridError = null;
        try
        {
            ready = PoolDebug.Ready(v);
            using (PoolDebug.Lock(v))
            {
                List<float> d = PoolDebug.DepthList(v);
                List<float> h = PoolDebug.HeightList(v);
                depths = d != null ? d.Count : -1;
                heights = h != null ? h.Count : -1;
            }
        }
        catch (Exception e)
        {
            gridError = e.GetType().Name;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPoolDiagnostics: grid of {v} not readable: {e.GetType().FullName}: {e.Message}");
            }
        }

        bool scaleValid = v.m_scale > 0f && !float.IsNaN(v.m_scale) && !float.IsInfinity(v.m_scale);
        bool valid = ready && w > 0 && scaleValid && expected > 0 && depths >= expected && heights >= expected &&
                     gridError == null;
        return "poolId=" + v.GetInstanceID() + " name=\"" + v.name + "\" pos=" + v.transform.position.ToString("0.00") +
               " liquid=" + TarPits.LiquidOf(v) + " pumpPool=" + TarPits.IsPumpPool(v) + " grid=" + w + "x" + w +
               " cell=" + v.m_scale.ToString("0.000", CultureInfo.InvariantCulture) +
               "m heightsReady=" + ready + " depthCells=" +
               (depths < 0 ? "null" : depths.ToString(CultureInfo.InvariantCulture)) + " heightCells=" +
               (heights < 0 ? "null" : heights.ToString(CultureInfo.InvariantCulture)) +
               " expectedCells=" + expected.ToString(CultureInfo.InvariantCulture) + " gridValid=" + valid +
               (gridError != null ? " gridError=" + gridError : "");
    }

    internal static bool GridIsValid(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.GridIsValid", Number2, $"TarPoolDiagnostics.GridIsValid(v={v})");
        }

        if (v == null || v.m_width <= 0 || v.m_width > Number512 || v.m_scale <= 0f || float.IsNaN(v.m_scale) ||
            float.IsInfinity(v.m_scale))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPoolDiagnostics.GridIsValid:99", Number2,
                    $"TarPoolDiagnostics.GridIsValid: returns false (line 99) - inputs (v={v})");
            }

            return false;
        }

        long expected = (v.m_width + 1L) * (v.m_width + 1L);
        if (expected <= 0 || expected > int.MaxValue)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPoolDiagnostics.GridIsValid:101", Number2,
                    $"TarPoolDiagnostics.GridIsValid: returns false (line 101) - inputs (v={v})");
            }

            return false;
        }

        try
        {
            if (!PoolDebug.Ready(v))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPoolDiagnostics.GridIsValid:104", Number2,
                        $"TarPoolDiagnostics.GridIsValid: returns false (line 104) - inputs (v={v})");
                }

                return false;
            }

            using (PoolDebug.Lock(v))
            {
                List<float> d = PoolDebug.DepthList(v);
                List<float> h = PoolDebug.HeightList(v);
                {
                    bool gridIsValid = d != null && h != null && d.Count >= expected && h.Count >= expected;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("TarPoolDiagnostics.GridIsValid:108", Number2,
                            $"TarPoolDiagnostics.GridIsValid: returns {gridIsValid} (line 108)");
                    }

                    return gridIsValid;
                }
            }
        }
        catch (Exception ex)
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPoolDiagnostics.GridIsValid:111", Number2,
                        $"TarPoolDiagnostics.GridIsValid: returns false (line 111) - inputs " +
                        $"(v={v}), {ex.GetType().FullName}: {ex.Message}");
                }

                return false;
            }
        }
    }
}
