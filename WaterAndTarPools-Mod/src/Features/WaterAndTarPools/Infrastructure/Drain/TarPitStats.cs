// TarPitStats.cs - Numbers about a pool for the live editor and the test harness: the water budget (where ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPits;
using static WaterAndTarPools.Drain.TarPitWalls;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Numbers about a pool for the live editor and the test harness: the water budget (where the poured liquid went),
///     pool statistics, the last deposit.
/// </summary>
[SuppressMessage("Major Code Smell", "S3898:Value types should implement \"IEquatable<T>\"",
    Justification = "Small value type used as a plain record; never compared or used as a key")]
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S2223:Non-constant static fields should not be visible",
    Justification = "Config entries are assigned when the settings load (BepInEx Bind); they cannot be readonly")]
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static class TarPitStats
{
    private const float Epsilon0p001 = 0.001f;
    private const double Number22 = 2d;

    // --- numbers for the live editor (WaterEditor)
    // --------------------------------------------------------------------
    internal static string
        LastDiag = "-"; // the path of the last deposit: landing cell and every basin it ran through (owner only)

    internal static string LastDeposit = "-"; // what the last DepositLocal on this machine did (owner only)
    internal static readonly Dictionary<LiquidVolume, Budget> Budgets = new();

    internal static Budget BudgetOf(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Budget.BudgetOf", Number22, $"Budget.BudgetOf(v={v})");
        }

        Budget b;
        if (!Budgets.TryGetValue(v, out b))
        {
            Budgets[v] = b = new Budget();
        }

        {
            Budget budgetOf = b;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Budget.BudgetOf:41", Number22, $"Budget.BudgetOf: returns {budgetOf} (line 41)");
            }

            return budgetOf;
        }
    }

    internal static string BudgetText(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Budget.BudgetText(v={v})");
        }

        Budget b;
        if (v == null || !Budgets.TryGetValue(v, out b))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"Budget.BudgetText: returns \"nothing poured into this pool on this machine yet\" (line 61) - " +
                    $"inputs (v={v})");
            }

            return "nothing poured into this pool on this machine yet";
        }

        return "poured " + b.Poured.ToString("0.0") + " m3 -> stayed " + b.Stayed.ToString("0.0") + " (inner dips " +
               b.Inner.ToString("0.0") + ", outside the rim " + b.OutsideRim.ToString("0.0") +
               "), reached the grid edge " + b.Edge.ToString("0.0") +
               ", removed at the rim " + b.RimRemoved.ToString("0.0") + ", ran over the rim (thin, not tracked) " +
               b.Thin.ToString("0.0") + ", unplaced " + b.Lost.ToString("0.0") +
               "   |   later: films run off the grid border " + b.ShedEdge.ToString("0.0") + ", evaporated " +
               b.Evap.ToString("0.0") +
               "   |   wall pass: displaced to open cells " + b.WallPushed.ToString("0.0") +
               ", no open cell (stayed, not deleted) " + b.WallLost.ToString("0.0") +
               ", moved again from the same cells " + b.WallRepeat.ToString("0.0") + " in " + b.WallPasses + " passes";
    }

    internal static bool Stats(LiquidVolume v, out PoolStats s)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolStats.Stats(v={v})");
        }

        s = default;
        if (v == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolStats.Stats: returns false (line 92) - inputs (v={v})");
            }

            return false;
        }

        List<float> d = Depths(v);
        int w = v.m_width, n = (w + 1) * (w + 1);
        if (d == null || d.Count < n)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolStats.Stats: returns false (line 104) - inputs (v={v})");
            }

            return false;
        }

        float film = ModSettings.PoolFilmDepth.Value, sum = 0f;
        using (Hold(v))
        {
            for (int i = 0; i < n; i++)
            {
                float di = d[i];
                if (di <= Epsilon0p001)
                {
                    continue;
                }

                s.Wet++;
                sum += di;
                if (di > s.Max)
                {
                    s.Max = di;
                }

                if (di < film)
                {
                    s.Thin++;
                }
            }
        }

        s.Width = w;
        s.Scale = v.m_scale;
        s.Total = sum * v.m_scale * v.m_scale;
        ZNetView nv = Nview(v);
        s.Owner = nv != null && nv.IsValid() && nv.IsOwner();
        s.Pump = IsPumpPool(v);
        s.WallCells = WallCellCount(v);
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolStats.Stats: returns true (line 145) - inputs (v={v})");
            }

            return true;
        }
    }

    /// The loaded volume of this type whose grid centre is closest (in x / z) to p.
    internal static LiquidVolume Nearest(Vector3 p, LiquidType type)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolStats.Nearest(p={p}, type={type})");
        }

        LiquidVolume best = null;
        float bd = float.MaxValue;
        foreach (LiquidVolume v in All)
        {
            if (v == null || v.m_liquidType != type)
            {
                continue;
            }

            Vector3 o = v.transform.position;
            float dx = o.x - p.x, dz = o.z - p.z, dd = dx * dx + dz * dz;
            if (dd < bd)
            {
                bd = dd;
                best = v;
            }
        }

        {
            LiquidVolume nearest = best;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolStats.Nearest: returns {nearest} (line 182)");
            }

            return nearest;
        }
    }

    // Where did the poured liquid go? Counted per pool (owner only, since the world was loaded), shown by the editor:
    // Stayed = kept in this grid (of it: Inner = in further dips inside the pool, OutsideRim = in a basin outside the
    // rim), Edge = reached the border of the grid (continues into the next pool or runs off), Thin = ran over the RIM
    // and lay as a thin film outside (W-3, not tracked), RimRemoved = removed at the rim ([Drain] PoolRimDisappear on,
    // W-2), Lost = unplaced (no reachable cell / too many basins), ShedEdge = films that ShedFilms let run off the grid
    // border, Evap = films that ShedFilms evaporated. If 'Stayed' is a small part of 'Poured' the water is not staying
    // in the pool, and the other numbers say why.
    internal sealed class Budget
    {
        private const double Number2 = 2d;

        internal float Poured,
            Stayed,
            Inner,
            OutsideRim,
            Edge,
            Thin,
            RimRemoved,
            Lost,
            ShedEdge,
            Evap,
            WallPushed,
            WallLost,
            WallKept,
            WallRepeat;

        internal int WallPasses;

        internal Budget Clone()
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Budget.Clone", Number2, $"Budget.Clone(): tick={Environment.TickCount}");
            }

            return (Budget)MemberwiseClone();
        }
    }

    internal struct PoolStats
    {
        internal int Width;
        internal float Scale, Total, Max;
        internal int Wet, Thin, WallCells;
        internal bool Owner, Pump;
    }
}
