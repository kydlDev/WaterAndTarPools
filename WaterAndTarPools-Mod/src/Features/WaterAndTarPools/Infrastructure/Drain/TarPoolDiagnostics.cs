// TarPoolDiagnostics.cs - Grid checks, pool identity text and the explanation of water receiver selection. Kept ...

using System;
using System.Collections.Generic;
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
internal static class TarPoolDiagnostics
{
    private const double LogSeconds = 2d;
    private const int MaxGridWidth = 512;
    private const int IdxEdgeMargin = 2, IdxNext = 3; // landing checks: index 2 = edge safety margin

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
            lines.Add(CandidateLine(v, p, selected));
        }

        lines.Insert(0, "pool selection scan: landing=" + p.ToString("0.00") + " waterCandidates=" + water +
                        " nonWaterVolumesIgnored=" + other +
                        " selected=" + (selected != null
                            ? "poolId=" + selected.GetInstanceID()
                            : "none (a fresh pump pool would be spawned unless the point is sea/lake water)"));
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPoolDiagnostics.DescribeWaterSelection: returns {lines.Count} line(s) (water={water})");
        }

        return lines;
    }

    private static string CandidateLine(LiquidVolume v, Vector3 p, LiquidVolume selected)
    {
        bool pump = TarPits.IsPumpPool(v);
        bool geometry = HasUsableGridGeometry(v);
        bool inside = geometry && GridCoversPoint(v, p);
        bool margin = inside && TarPits.Contains(v, p, 1.5f);
        string decision = Decision(v, selected, new[] { geometry, inside, margin, pump });
        string line = "pool selection candidate: poolId=" + v.GetInstanceID() + " name=\"" + v.name + "\" pos=" +
                      v.transform.position.ToString("0.0") +
                      " pumpPool=" + pump + " grid=" + v.m_width + "x" + v.m_width + " cell=" +
                      v.m_scale.ToString("0.000", CultureInfo.InvariantCulture) +
                      " coversPoint=" + inside + " selectionMargin=" + margin + " decision=\"" + decision + "\"";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPoolDiagnostics.CandidateLine: returns {line}");
        }

        return line;
    }

    /// `ok` = geometry, inside, margin, pump.
    private static string Decision(LiquidVolume v, LiquidVolume selected, bool[] ok)
    {
        string decision;
        if (!ok[0])
        {
            decision = "REJECT invalid grid geometry";
        }
        else if (!ok[1])
        {
            decision = "REJECT landing point outside grid";
        }
        else if (!ok[IdxEdgeMargin])
        {
            decision = "REJECT landing point within 1.5m edge safety margin";
        }
        else if (!ok[IdxNext])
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

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPoolDiagnostics.Decision: returns {decision} (pool {v.GetInstanceID()})");
        }

        return decision;
    }

    internal static bool HasUsableGridGeometry(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.HasUsableGridGeometry", LogSeconds,
                $"TarPoolDiagnostics.HasUsableGridGeometry(v={v})");
        }

        return v != null && v.m_width > 0 && v.m_width <= MaxGridWidth && ScaleIsUsable(v.m_scale);
    }

    private static bool ScaleIsUsable(float scale)
    {
        bool usable = scale > 0f && !float.IsNaN(scale) && !float.IsInfinity(scale);
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.ScaleIsUsable", LogSeconds,
                $"TarPoolDiagnostics.ScaleIsUsable: returns {usable} (scale={scale})");
        }

        return usable;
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
            ModLog.Every("TarPoolDiagnostics.DescribeVolume", LogSeconds, $"TarPoolDiagnostics.DescribeVolume(v={v})");
        }

        string text = v == null ? "pool=<none/destroyed>" : DescribeLive(v);
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.DescribeVolume:70", LogSeconds,
                $"TarPoolDiagnostics.DescribeVolume: returns {text} (v={v})");
        }

        return text;
    }

    private static GridRead ReadGrid(LiquidVolume v)
    {
        var g = new GridRead();
        try
        {
            g.Ready = PoolDebug.Ready(v);
            using (PoolDebug.Lock(v))
            {
                List<float> d = PoolDebug.DepthList(v);
                List<float> h = PoolDebug.HeightList(v);
                g.Depths = d != null ? d.Count : -1;
                g.Heights = h != null ? h.Count : -1;
            }
        }
        catch (Exception e)
        {
            g.Error = e.GetType().Name;
            ModLog.Verbose($"TarPoolDiagnostics: grid of {v} not readable: {e.GetType().FullName}: {e.Message}");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.ReadGrid", LogSeconds,
                $"TarPoolDiagnostics.ReadGrid: returns ready={g.Ready}, depths={g.Depths}, heights={g.Heights}");
        }

        return g;
    }

    private static string CountText(int count)
    {
        string text = count < 0 ? "null" : count.ToString(CultureInfo.InvariantCulture);
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.CountText", LogSeconds, $"TarPoolDiagnostics.CountText: returns {text}");
        }

        return text;
    }

    private static string DescribeLive(LiquidVolume v)
    {
        int w = v.m_width;
        long expected = w >= 0 ? (w + 1L) * (w + 1L) : -1L;
        GridRead g = ReadGrid(v);
        bool scaleValid = ScaleIsUsable(v.m_scale);
        bool sized = g.Depths >= expected && g.Heights >= expected;
        bool shaped = g.Ready && w > 0 && expected > 0;
        bool valid = shaped && scaleValid && sized && g.Error == null;
        string text = "poolId=" + v.GetInstanceID() + " name=\"" + v.name + "\" pos=" +
                      v.transform.position.ToString("0.00") + " liquid=" + TarPits.LiquidOf(v) + " pumpPool=" +
                      TarPits.IsPumpPool(v) + " grid=" + w + "x" + w + " cell=" +
                      v.m_scale.ToString("0.000", CultureInfo.InvariantCulture) + "m heightsReady=" + g.Ready +
                      " depthCells=" + CountText(g.Depths) + " heightCells=" + CountText(g.Heights) +
                      " expectedCells=" + expected.ToString(CultureInfo.InvariantCulture) + " gridValid=" + valid +
                      (g.Error != null ? " gridError=" + g.Error : "");
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.DescribeLive", LogSeconds,
                $"TarPoolDiagnostics.DescribeLive: returns {text.Length} chars (valid={valid})");
        }

        return text;
    }

    internal static bool GridIsValid(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.GridIsValid", LogSeconds, $"TarPoolDiagnostics.GridIsValid(v={v})");
        }

        bool valid = HasUsableGridGeometry(v) && CellsPresent(v);
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.GridIsValid:108", LogSeconds,
                $"TarPoolDiagnostics.GridIsValid: returns {valid} (v={v})");
        }

        return valid;
    }

    /// True when the pool is ready and holds a depth and a height for every grid cell.
    private static bool CellsPresent(LiquidVolume v)
    {
        long expected = (v.m_width + 1L) * (v.m_width + 1L);
        bool present = false;
        if (expected > 0 && expected <= int.MaxValue)
        {
            try
            {
                present = PoolDebug.Ready(v) && CountsCover(v, expected);
            }
            catch (Exception ex)
            {
                ModLog.Verbose($"TarPoolDiagnostics.CellsPresent: {v}: {ex.GetType().FullName}: {ex.Message}");
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.CellsPresent", LogSeconds,
                $"TarPoolDiagnostics.CellsPresent: returns {present} (expected={expected})");
        }

        return present;
    }

    private static bool CountsCover(LiquidVolume v, long expected)
    {
        bool covers;
        using (PoolDebug.Lock(v))
        {
            List<float> d = PoolDebug.DepthList(v);
            List<float> h = PoolDebug.HeightList(v);
            covers = d != null && h != null && d.Count >= expected && h.Count >= expected;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPoolDiagnostics.CountsCover", LogSeconds,
                $"TarPoolDiagnostics.CountsCover: returns {covers} (expected={expected})");
        }

        return covers;
    }

    /// What the grid reading of one pool found.
    private sealed class GridRead
    {
        internal int Depths = -1, Heights = -1;
        internal string Error;
        internal bool Ready;
    }
}
