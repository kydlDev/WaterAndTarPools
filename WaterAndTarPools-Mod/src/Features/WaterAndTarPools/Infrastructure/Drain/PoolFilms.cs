// PoolFilms.cs - Thin films of liquid around a pump pool run off fast (split from DrainTarPit's ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPits;
using static WaterAndTarPools.Drain.TarPitStats;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Thin films of liquid around a pump pool run off fast (split from DrainTarPit's TarPitSettle, T-069).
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
[SuppressMessage("Major Code Smell", "S138:Functions should not have too many lines of code",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell",
    "S134:Control flow statements \"if\", \"for\", \"while\", \"switch\" and \"try\" should not be nested too deeply",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static class PoolFilms
{
    private const float Epsilon0p0005 = 0.0005f;
    private const int Number8 = 8;
    private const double Number2 = 2d;

    internal const float ShedInterval = 0.15f; // s between passes

    private const float FilmEvaporation = 0.05f; // m/s for a film that lies flat

    // --- thin films run off fast
    // -------------------------------------------------------------------------------------- The game's simulation
    // spreads liquid thinly and slowly: what runs over the rim of a pool (or is pushed off a wall cell by ApplyWalls)
    // lingered as a film on the outside of the walls and on the ground for minutes. Every ShedInterval the owner goes
    // through the cells of its pump pools that hold less than [Drain] PoolFilmDepth of liquid: a film with lower liquid
    // / ground next to it moves ALL its liquid to the lowest neighbour (about one cell per pass, so it visibly slides
    // down), a film that reaches the border of the grid leaves, and a film that lies flat with nothing deeper next to
    // it evaporates. The shore of a pool (a thin cell next to a deeper one at the same level) has no lower neighbour
    // and stays.
    internal static readonly Dictionary<LiquidVolume, float> ShedTimers = new();
    private static bool[] _filmGot = new bool[0];
    private static readonly int[] Nx = { 1, -1, 0, 0, 1, 1, -1, -1 }, Ny = { 0, 0, 1, -1, 1, -1, 1, -1 };

    internal static void ShedFilms(LiquidVolume v, float dt)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFilms.ShedFilms", Number2, $"PoolFilms.ShedFilms(v={v}, dt={dt})");
        }

        if (!ModSettings.PoolShedFilm.Value || !IsLiquid(v) || !IsPumpPool(v) || !HeightsReady(v))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolFilms.ShedFilms:30", Number2,
                    $"PoolFilms.ShedFilms: returns (line 30) - inputs (v={v}, dt={dt})");
            }

            return;
        }

        ZNetView nv = Nview(v);
        if (nv == null || !nv.IsValid() || !nv.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolFilms.ShedFilms:32", Number2,
                    $"PoolFilms.ShedFilms: returns (line 32) - inputs (v={v}, dt={dt})");
            }

            return;
        }

        List<float> d = Depths(v);
        List<float> h = Heights(v);
        int w = v.m_width, stride = w + 1, n = stride * stride;
        if (d == null || h == null || d.Count < n || h.Count < n)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolFilms.ShedFilms:35", Number2,
                    $"PoolFilms.ShedFilms: returns (line 35) - inputs (v={v}, dt={dt})");
            }

            return;
        }

        float film = ModSettings.PoolFilmDepth.Value;
        if (_filmGot.Length < n)
        {
            _filmGot = new bool[n];
        }

        bool changed = false;
        float
            edgeSum = 0f,
            evapSum = 0f; // depth sums (cell units) that left the pool in this pass, for the editor's budget
        using (Hold(v))
        {
            Array.Clear(_filmGot, 0, n);
            for (int y = 0; y <= w; y++)
            {
                for (int x = 0; x <= w; x++)
                {
                    int i = y * stride + x;
                    float di = d[i];
                    if (di <= 0f || di >= film || _filmGot[i])
                    {
                        continue;
                    }

                    if (x <= 1 || y <= 1 || x >= w - 1 || y >= w - 1)
                    {
                        edgeSum += di;
                        d[i] = 0f;
                        changed = true;
                        continue;
                    } // runs off the grid

                    float bs = h[i] + di - 0.004f;
                    int best = -1;
                    bool deeper = false;
                    for (int k = 0; k < Number8; k++)
                    {
                        int j = (y + Ny[k]) * stride + x + Nx[k];
                        if (d[j] >= film)
                        {
                            deeper = true;
                        }

                        float sj = h[j] + d[j];
                        if (sj < bs)
                        {
                            bs = sj;
                            best = j;
                        }
                    }

                    if (best >= 0)
                    {
                        d[best] += di;
                        d[i] = 0f;
                        _filmGot[best] = true;
                        changed = true;
                    }
                    else if (!deeper && ModSettings.PoolFilmEvaporates.Value)
                    {
                        float ev = Mathf.Min(di, FilmEvaporation * dt);
                        evapSum += ev;
                        d[i] = di - ev;
                        changed = true;
                        // [Drain] PoolFilmEvaporates (default off) - it was bound but never read, so thin pools always
                        // evaporated
                    }
                    else
                    {
                        // nothing else to do for this case
                    }
                }
            }

            if (changed)
            {
                FDirty.SetValue(v, true);
            }
        }

        if (edgeSum > 0f || evapSum > 0f)
        {
            Budget bg = BudgetOf(v);
            float c2 = v.m_scale * v.m_scale;
            bg.ShedEdge += edgeSum * c2;
            bg.Evap += evapSum * c2;
            if (TarPitLedger.Active(v) && (edgeSum + evapSum) * c2 > Epsilon0p0005)
            {
                float after = TotalVolume(v);
                TarPitLedger.Checkpoint(v, "shed", after + (edgeSum + evapSum) * c2, after,
                    "(films off the grid border " + (edgeSum * c2).ToString("0.000") + " m3, evaporated " +
                    (evapSum * c2).ToString("0.000") + " m3)");
            }
        }

        if (changed)
        {
            FNeedsSaving.SetValue(v, true);
        }
    }
}
