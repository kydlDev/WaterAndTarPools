// PoolSnapshot.cs - Pool Snapshot

using System;
using System.Collections.Generic;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;
using static WaterAndTarPools.Debug.PoolTankTests;
using static WaterAndTarPools.Debug.PoolTestOut;

namespace WaterAndTarPools.Debug;

/// Reads a pool's depth / height lists into a snapshot (volume, level, where the water is) and finds the level at which
/// its basin overflows (PoolTests).
internal static partial class PoolSnapshot
{
    private const float Number0p03 = 0.03f;
    private const int Number24 = 24;
    private const int Number2 = 2;
    private const float Number0p01 = 0.01f;
    private const int Number4 = 4;
    private const int Number8 = 8;
    private const float Number0p02 = 0.02f;
    private const float Epsilon0p001 = 0.001f;
    private const int Number512 = 512;

    internal const float MaxLevelProbe = 12.5f; // top of the height range a pool grid can hold (m_maxDepth 12 + margin)

    internal static float[] _d { get; set; } = new float[0];
    internal static float[] _h { get; set; } = new float[0];
    internal static bool[] _seen { get; set; } = new bool[0];
    internal static int[] _q { get; set; } = new int[0];
    internal static readonly int[] Ox = { 1, -1, 0, 0, 1, 1, -1, -1 }, Oy = { 0, 0, 1, -1, 1, -1, 1, -1 };

    internal static Snap Take(LiquidVolume v, Tank tank)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.Take(v={v}, tank={tank})");
        }

        var s = new Snap();
        string bad = CheckPool(v, s);
        if (bad == null)
        {
            bad = CopyGrids(v, s);
        }

        if (bad != null)
        {
            ModLog.Verbose($"Snap.Take: rejected, reason={bad}");
            return Reject(s, bad);
        }

        s.Valid = true;
        s.InvalidReason = "";
        int w = v.m_width;
        float c2 = v.m_scale * v.m_scale;
        int deep = Tally(s, tank, w, c2);
        s.Walls = TarPitWalls.WallCellCount(v);
        if (deep >= 0)
        {
            MeasureRegion(v, s, deep, c2);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.Take: returns {s} (valid, wet={s.Wet}, deep={deep})");
        }

        return s;
    }

    private static Snap Reject(Snap s, string reason)
    {
        s.InvalidReason = reason;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.Take: returns {s} (invalid: {reason})");
        }

        return s;
    }

    /// Why the pool cannot be sampled (null = fine); also stores the width and cell scale in the snapshot.
    private static string CheckPool(LiquidVolume v, Snap s)
    {
        string reason = null;
        if (v == null)
        {
            reason = "pool object is null or destroyed";
        }
        else if (!TarPits.All.Contains(v))
        {
            reason = "pool is not in the registry any more (stale / unloaded / replaced)";
        }
        else
        {
            s.Width = v.m_width;
            s.CellScale = v.m_scale;
            reason = NotReadyReason(v) ?? DimensionReason(v);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.CheckPool: returns {reason ?? "ok"} (pool {v})");
        }

        return reason;
    }

    private static string NotReadyReason(LiquidVolume v)
    {
        string reason = null;
        try
        {
            if (!PoolDebug.Ready(v))
            {
                reason = "game reports height grid not ready";
            }
        }
        catch (Exception e)
        {
            reason = "could not read height-ready flag: " + e.GetType().Name + ": " + e.Message;
            ModLog.Warn("Snap.NotReadyReason: " + reason);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.NotReadyReason: returns {reason ?? "ready"} (pool {v})");
        }

        return reason;
    }

    private static string DimensionReason(LiquidVolume v)
    {
        int w = v.m_width;
        string reason = null;
        bool badScale = v.m_scale <= 0f || float.IsNaN(v.m_scale) || float.IsInfinity(v.m_scale);
        if (w <= 0 || w > Number512 || badScale)
        {
            reason = "invalid dimensions or cell scale (width=" + w + ", scale=" + v.m_scale +
                     "; allowed width 1..512)";
        }
        else if ((w + 1L) * (w + 1L) > int.MaxValue)
        {
            reason = "grid is too large";
        }
        else
        {
            // the grid is usable: no reason to refuse
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.DimensionReason: returns {reason ?? "ok"} (width={w}, scale={v.m_scale})");
        }

        return reason;
    }

    /// Copies the pool's depth and height lists into the scratch arrays under the pool's lock; null = done.
    private static string CopyGrids(LiquidVolume v, Snap s)
    {
        int n = (v.m_width + 1) * (v.m_width + 1);
        if (_d.Length < n)
        {
            _d = new float[n];
            _h = new float[n];
            _seen = new bool[n];
            _q = new int[n];
        }

        string reason = null;
        try
        {
            using (PoolDebug.Lock(v))
            {
                List<float> dl = PoolDebug.DepthList(v);
                List<float> hl = PoolDebug.HeightList(v);
                s.DepthCount = dl != null ? dl.Count : -1;
                s.HeightCount = hl != null ? hl.Count : -1;
                if (dl == null || hl == null || dl.Count < n || hl.Count < n)
                {
                    reason = "depth/height grids are null or shorter than expected " + n + " cells (depths=" +
                             s.DepthCount + ", heights=" + s.HeightCount + ")";
                }
                else
                {
                    dl.CopyTo(0, _d, 0, n);
                    hl.CopyTo(0, _h, 0, n);
                }
            }
        }
        catch (Exception e)
        {
            reason = "failed to read grid: " + e.GetType().Name + ": " + e.Message;
            ModLog.Warn("Snap.CopyGrids: " + reason);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.CopyGrids: returns {reason ?? "copied"} (cells={n})");
        }

        return reason;
    }

    private sealed class Sums
    {
        internal double Total, Border, TankIn, Ring;
        internal int Deep = -1;
        internal float Deepest = 0.002f;

        internal Sums()
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Sums.Sums: deepest starts at {Deepest}");
            }
        }
    }

    private static bool OnBorder(int x, int y, int w)
    {
        bool border = x <= 1 || y <= 1 || x >= w - 1 || y >= w - 1;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Snap.OnBorder", Number24, $"Snap.OnBorder: returns {border} (x={x}, y={y}, w={w})");
        }

        return border;
    }

    /// Adds up the water of the whole grid (total, border, tank, ring); returns the deepest wet cell, or -1.
    private static int Tally(Snap s, Tank tank, int w, float c2)
    {
        int stride = w + 1, n = stride * stride, cc = w / 2;
        var sums = new Sums();
        for (int i = 0; i < n; i++)
        {
            if (_d[i] > Epsilon0p001)
            {
                s.Wet++;
                AddCell(sums, i, i % stride, i / stride, new TankView(tank, w));
            }
        }

        s.Total = (float)sums.Total * c2;
        s.Border = (float)sums.Border * c2;
        s.TankIn = (float)sums.TankIn * c2;
        s.Ring = (float)sums.Ring * c2;
        s.CentreH = _h[cc * stride + cc];
        if (tank != null)
        {
            s.RingH = _h[cc * stride + cc + tank.R + 1];
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.Tally: returns {sums.Deep} (wet={s.Wet}, total={s.Total})");
        }

        return sums.Deep;
    }

    private sealed class TankView
    {
        internal readonly Tank Tank;
        internal readonly int W;

        internal TankView(Tank tank, int w)
        {
            Tank = tank;
            W = w;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TankView.TankView(tank={tank}, w={w})");
            }
        }
    }

    private static void AddCell(Sums sums, int i, int x, int y, TankView t)
    {
        float d = _d[i];
        sums.Total += d;
        if (OnBorder(x, y, t.W))
        {
            sums.Border += d;
        }

        if (t.Tank != null)
        {
            int cc = t.W / 2;
            int cheb = Mathf.Max(Mathf.Abs(x - cc), Mathf.Abs(y - cc));
            if (cheb <= t.Tank.R)
            {
                sums.TankIn += d;
            }
            else if (cheb <= t.Tank.R + t.Tank.Ring)
            {
                sums.Ring += d;
            }
            else
            {
                // outside the tank and its ring: only the total counts
            }
        }

        if (d > sums.Deepest)
        {
            sums.Deepest = d;
            sums.Deep = i;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Snap.AddCell", Number24, $"Snap.AddCell(cell={i}, depth={d}, total={sums.Total})");
        }
    }

    /// Level, region, spread and spill levels of the water body around the deepest cell.
    private static void MeasureRegion(LiquidVolume v, Snap s, int deep, float c2)
    {
        int w = v.m_width, stride = w + 1;
        Vector3 o = v.transform.position;
        float surf = _h[deep] + _d[deep];
        s.Level = o.y + surf;
        double inside = FloodRegion(s, deep, w, surf, out float smin, out float smax);
        s.Inside = (float)inside * c2;
        s.Outside = s.Total - s.Inside;
        s.Spread = smax > smin ? smax - smin : 0f;
        int pass;
        s.Spill4 = o.y + SpillLevel(deep, w, stride, false, out pass);
        s.Spill8 = o.y + SpillLevel(deep, w, stride, true, out pass);
        s.Pass = pass >= 0
            ? "(" + F2(o.x + (pass % stride - w / Number2) * v.m_scale) + ", " + F2(o.y + _h[pass]) + ", " +
              F2(o.z + (pass / stride - w / Number2) * v.m_scale) + ")"
            : "-";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.MeasureRegion: level={s.Level}, region={s.Region}, spill4={s.Spill4}, pass={s.Pass}");
        }
    }

    /// Breadth-first over the cells below `surf` from the deepest cell; returns the summed depth, fills the region.
    private static double FloodRegion(Snap s, int deep, int w, float surf, out float smin, out float smax)
    {
        int stride = w + 1, head = 0, tail = 0;
        Array.Clear(_seen, 0, stride * stride);
        _q[tail++] = deep;
        _seen[deep] = true;
        double inside = 0;
        smin = float.MaxValue;
        smax = float.MinValue;
        while (head < tail)
        {
            int i = _q[head++];
            s.Region++;
            inside += _d[i];
            if (_d[i] > Number0p02)
            {
                float sf = _h[i] + _d[i];
                smin = Math.Min(smin, sf);
                smax = Math.Max(smax, sf);
            }

            tail = EnqueueLower(i, w, surf, tail);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.FloodRegion: returns {inside} (region={s.Region}, smin={smin}, smax={smax})");
        }

        return inside;
    }

    private static int EnqueueLower(int i, int w, float surf, int tail)
    {
        int stride = w + 1, x = i % stride, y = i / stride;
        for (int k = 0; k < Number4; k++)
        {
            int nx = x + Ox[k], ny = y + Oy[k];
            bool inside = nx >= 0 && ny >= 0 && nx <= w && ny <= w;
            int j = ny * stride + nx;
            if (!inside || _seen[j] || _h[j] >= surf - Number0p01)
            {
                continue;
            }

            _seen[j] = true;
            _q[tail++] = j;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Snap.EnqueueLower", Number24, $"Snap.EnqueueLower: returns {tail} (cell={i}, surf={surf})");
        }

        return tail;
    }

    // The lowest level at which water standing at `seed` would run out over the border of the grid: the smallest L for
    // which cells lower than L connect the seed to the border. = the lowest point of the walls around it. MaxLevelProbe
    // when the basin is closed up to the top of what the grid can hold. pass = a cell of the saddle (a wall top / gap
    // at that level), -1 if none was found.
    internal static float SpillLevel(int seed, int w, int stride, bool diag, out int pass)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.SpillLevel(seed={seed}, w={w}, stride={stride}, diag={diag})");
        }

        pass = -1;
        float lo = _h[seed], hi = MaxLevelProbe;
        if (Escapes(seed, w, stride, hi, diag, null))
        {
            for (int it = 0; it < Number24; it++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Escapes(seed, w, stride, mid, diag, null))
                {
                    hi = mid;
                }
                else
                {
                    lo = mid;
                }
            }

            // the region just below the saddle: a cell next to it whose height is within 3 cm above `lo` is part of
            // the lowest rim
            Escapes(seed, w, stride, lo, diag, _q);
            pass = SaddleCell(w, stride, diag, lo, hi);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.SpillLevel: returns {hi} (pass={pass}, seed={seed}, diag={diag})");
        }

        return hi;
    }

    private static int SaddleCell(int w, int stride, bool diag, float lo, float hi)
    {
        int kk = diag ? 8 : 4, n = stride * stride, found = -1;
        for (int i = 0; i < n && found < 0; i++)
        {
            if (_seen[i])
            {
                found = NextToSeen(i, w, stride, kk, lo, hi);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.SaddleCell: returns {found} (lo={lo}, hi={hi}, diag={diag})");
        }

        return found;
    }

    private static int NextToSeen(int i, int w, int stride, int kk, float lo, float hi)
    {
        int x = i % stride, y = i / stride, found = -1;
        for (int k = 0; k < kk && found < 0; k++)
        {
            int nx = x + Ox[k], ny = y + Oy[k];
            bool inside = nx >= 0 && ny >= 0 && nx <= w && ny <= w;
            int j = ny * stride + nx;
            if (inside && !_seen[j] && InBand(_h[j], lo, hi))
            {
                found = j;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Snap.NextToSeen", Number24, $"Snap.NextToSeen: returns {found} (cell={i}, lo={lo}, hi={hi})");
        }

        return found;
    }

    private static bool InBand(float height, float lo, float hi)
    {
        bool inBand = height >= lo && height <= hi + Number0p03;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Snap.InBand", Number24, $"Snap.InBand: returns {inBand} (height={height}, lo={lo}, hi={hi})");
        }

        return inBand;
    }

    // --- snapshot of a pool ------------------------------------------------------------------------------------------
    internal sealed class Snap
    {
        internal float Inside, Outside, TankIn, Ring, CentreH, RingH, CellScale;

        internal string InvalidReason = "not sampled", Pass = "-";
        internal float Total, Level, Border, Spread, Spill4 = float.NaN, Spill8 = float.NaN;
        internal bool Valid;
        internal int Wet, Region, Walls, Width, DepthCount = -1, HeightCount = -1;

        /// Step 4: the measurement state - VALID-WET, VALID-EMPTY (a real zero), or INVALID (never a volume result).
        internal string State
        {
            get
            {
                if (!Valid)
                {
                    return "INVALID";
                }

                return Wet > 0 ? "VALID-WET" : "VALID-EMPTY";
            }
        }
    }
}
