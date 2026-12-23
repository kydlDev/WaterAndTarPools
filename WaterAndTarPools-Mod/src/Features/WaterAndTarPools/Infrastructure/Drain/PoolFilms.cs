// PoolFilms.cs - Thin films of liquid around a pump pool run off fast (split from DrainTarPit's ...

using System;
using System.Collections.Generic;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPits;
using static WaterAndTarPools.Drain.TarPitStats;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Thin films of liquid around a pump pool run off fast (split from DrainTarPit's TarPitSettle, T-069).
/// </summary>
internal static class PoolFilms
{
    private const float Epsilon0p0005 = 0.0005f;
    private const int AllNeighbours = 8;
    private const double LogSeconds = 2d;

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

    private static bool ShedAllowed(LiquidVolume v)
    {
        bool allowed = ModSettings.PoolShedFilm.Value && IsLiquid(v) && IsPumpPool(v) && HeightsReady(v);
        if (allowed)
        {
            ZNetView nv = Nview(v);
            allowed = nv != null && nv.IsValid() && nv.IsOwner();
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFilms.ShedAllowed", LogSeconds, $"PoolFilms.ShedAllowed: returns {allowed} (v={v})");
        }

        return allowed;
    }

    internal static void ShedFilms(LiquidVolume v, float dt)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFilms.ShedFilms", LogSeconds, $"PoolFilms.ShedFilms(v={v}, dt={dt})");
        }

        int w = v.m_width, n = (w + 1) * (w + 1);
        List<float> d, h;
        if (!GridReady(v, n, out d, out h))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolFilms.ShedFilms:30", LogSeconds,
                    $"PoolFilms.ShedFilms: returns, not allowed or grid not ready (v={v}, dt={dt}, n={n})");
            }

            return;
        }

        if (_filmGot.Length < n)
        {
            _filmGot = new bool[n];
        }

        var tally = new ShedTally();
        using (Hold(v))
        {
            Array.Clear(_filmGot, 0, n);
            ShedAll(d, h, w, dt, tally);
            if (tally.Changed)
            {
                FDirty.SetValue(v, true);
            }
        }

        RecordShed(v, tally);
        if (tally.Changed)
        {
            FNeedsSaving.SetValue(v, true);
        }
    }

    private static bool GridReady(LiquidVolume v, int n, out List<float> d, out List<float> h)
    {
        d = ShedAllowed(v) ? Depths(v) : null;
        h = d != null ? Heights(v) : null;
        bool ready = d != null && h != null && d.Count >= n && h.Count >= n;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFilms.GridReady", LogSeconds, $"PoolFilms.GridReady: returns {ready} (v={v}, n={n})");
        }

        return ready;
    }

    private static void ShedAll(List<float> d, List<float> h, int w, float dt, ShedTally tally)
    {
        float film = ModSettings.PoolFilmDepth.Value;
        int stride = w + 1;
        for (int y = 0; y <= w; y++)
        {
            for (int x = 0; x <= w; x++)
            {
                int i = y * stride + x;
                float di = d[i];
                if (di > 0f && di < film && !_filmGot[i])
                {
                    ShedCell(d, h, new KeyValuePair<int, int>(x, y), w, film, dt, tally);
                }
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFilms.ShedAll", LogSeconds,
                $"PoolFilms.ShedAll: edge={tally.Edge}, evap={tally.Evap}, w={w}");
        }
    }

    /// One thin cell: leaves at the border, slides to the lowest neighbour, or evaporates when it lies flat.
    private static void ShedCell(List<float> d, List<float> h, KeyValuePair<int, int> at, int w, float film, float dt,
        ShedTally tally)
    {
        int x = at.Key, y = at.Value, stride = w + 1, i = y * stride + x;
        float di = d[i];
        if (x <= 1 || y <= 1 || x >= w - 1 || y >= w - 1)
        {
            tally.Edge += di; // runs off the grid
            d[i] = 0f;
            tally.Changed = true;
        }
        else
        {
            bool deeper;
            int best = LowestNeighbour(d, h, i, film, stride, out deeper);
            if (best >= 0)
            {
                d[best] += di;
                d[i] = 0f;
                _filmGot[best] = true;
                tally.Changed = true;
            }
            else if (!deeper && ModSettings.PoolFilmEvaporates.Value)
            {
                // [Drain] PoolFilmEvaporates (default off) - it was bound but never read, so thin pools always
                // evaporated
                float ev = Mathf.Min(di, FilmEvaporation * dt);
                tally.Evap += ev;
                d[i] = di - ev;
                tally.Changed = true;
            }
            else
            {
                // nothing else to do for this case
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFilms.ShedCell", LogSeconds,
                $"PoolFilms.ShedCell(x={x}, y={y}, depth={di}, changed={tally.Changed})");
        }
    }

    /// The lowest neighbour surface below this cell's (-1 = none); `deeper` = a neighbour holds a full-depth liquid.
    private static int LowestNeighbour(List<float> d, List<float> h, int i, float film, int stride, out bool deeper)
    {
        float bs = h[i] + d[i] - 0.004f;
        int best = -1;
        deeper = false;
        for (int k = 0; k < AllNeighbours; k++)
        {
            int j = i + Ny[k] * stride + Nx[k];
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFilms.LowestNeighbour", LogSeconds,
                $"PoolFilms.LowestNeighbour: returns {best} (cell={i}, deeper={deeper})");
        }

        return best;
    }

    private static void RecordShed(LiquidVolume v, ShedTally tally)
    {
        float edgeSum = tally.Edge, evapSum = tally.Evap;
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFilms.RecordShed", LogSeconds,
                $"PoolFilms.RecordShed(edge={edgeSum}, evap={evapSum}, v={v})");
        }
    }

    internal sealed class ShedTally
    {
        internal bool Changed;

        // depth sums (cell units) that left the pool in this pass, for the editor's budget
        internal float Edge, Evap;

        internal ShedTally()
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ShedTally.ShedTally", LogSeconds, $"ShedTally.ShedTally: edge={Edge}, evap={Evap}");
            }
        }
    }
}
