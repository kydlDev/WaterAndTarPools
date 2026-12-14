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
internal static class PoolSnapshot
{
    internal const float MaxLevelProbe = 12.5f; // top of the height range a pool grid can hold (m_maxDepth 12 + margin)

    internal static float[] _d = new float[0], _h = new float[0];
    internal static bool[] _seen = new bool[0];
    internal static int[] _q = new int[0];
    internal static readonly int[] Ox = { 1, -1, 0, 0, 1, 1, -1, -1 }, Oy = { 0, 0, 1, -1, 1, -1, 1, -1 };

    internal static Snap Take(LiquidVolume v, Tank tank)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.Take(v={v}, tank={tank})");
        }

        var s = new Snap();
        if (v == null)
        {
            s.InvalidReason = "pool object is null or destroyed";
            {
                Snap take = s;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"Snap.Take: returns {take} (line 47)");
                }

                return take;
            }
        }

        if (!TarPits.All.Contains(v))
        {
            s.InvalidReason = "pool is not in the registry any more (stale / unloaded / replaced)";
            {
                Snap takeResult = s;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"Snap.Take: returns {takeResult} (line 48)");
                }

                return takeResult;
            }
        }

        int w = v.m_width;
        s.Width = w;
        s.CellScale = v.m_scale;
        try
        {
            if (!PoolDebug.Ready(v))
            {
                s.InvalidReason = "game reports height grid not ready";
                {
                    Snap takeValue = s;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Verbose($"Snap.Take: returns {takeValue} (line 53)");
                    }

                    return takeValue;
                }
            }
        }
        catch (Exception e)
        {
            s.InvalidReason = "could not read height-ready flag: " + e.GetType().Name;
            {
                Snap take2 = s;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"Snap.Take: returns {take2} (line 55)");
                }

                return take2;
            }
        }

        if (w <= 0 || w > 512 || v.m_scale <= 0f || float.IsNaN(v.m_scale) || float.IsInfinity(v.m_scale))
        {
            s.InvalidReason = "invalid dimensions or cell scale (width=" + w + ", scale=" + v.m_scale +
                              "; allowed width 1..512)";
            {
                Snap take3 = s;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"Snap.Take: returns {take3} (line 59)");
                }

                return take3;
            }
        }

        long nLong = (w + 1L) * (w + 1L);
        if (nLong > int.MaxValue)
        {
            s.InvalidReason = "grid is too large";
            {
                Snap take4 = s;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"Snap.Take: returns {take4} (line 62)");
                }

                return take4;
            }
        }

        int stride = w + 1, n = (int)nLong;
        if (_d.Length < n)
        {
            _d = new float[n];
            _h = new float[n];
            _seen = new bool[n];
            _q = new int[n];
        }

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
                    s.InvalidReason = "depth/height grids are null or shorter than expected " + n + " cells (depths=" +
                                      s.DepthCount + ", heights=" + s.HeightCount + ")";
                    {
                        Snap take5 = s;
                        if (RuleLog.IsOn())
                        {
                            ModLog.Verbose($"Snap.Take: returns {take5} (line 75)");
                        }

                        return take5;
                    }
                }

                dl.CopyTo(0, _d, 0, n);
                hl.CopyTo(0, _h, 0, n);
            }
        }
        catch (Exception e)
        {
            s.InvalidReason = "failed to read grid: " + e.GetType().Name + ": " + e.Message;
            {
                Snap take6 = s;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"Snap.Take: returns {take6} (line 83)");
                }

                return take6;
            }
        }

        s.Valid = true;
        s.InvalidReason = "";
        float c2 = v.m_scale * v.m_scale;
        Vector3 o = v.transform.position;
        int cc = w / 2;
        int deep = -1;
        float dm = 0.002f;
        double sum = 0, bor = 0, tin = 0, ring = 0;
        for (int i = 0; i < n; i++)
        {
            float d = _d[i];
            if (d <= 0.001f)
            {
                continue;
            }

            int x = i % stride, y = i / stride;
            s.Wet++;
            sum += d;
            if (x <= 1 || y <= 1 || x >= w - 1 || y >= w - 1)
            {
                bor += d;
            }

            if (tank != null)
            {
                int cheb = Mathf.Max(Mathf.Abs(x - cc), Mathf.Abs(y - cc));
                if (cheb <= tank.R)
                {
                    tin += d;
                }
                else if (cheb <= tank.R + tank.Ring)
                {
                    ring += d;
                }
            }

            if (d > dm)
            {
                dm = d;
                deep = i;
            }
        }

        s.Total = (float)sum * c2;
        s.Border = (float)bor * c2;
        s.TankIn = (float)tin * c2;
        s.Ring = (float)ring * c2;
        s.CentreH = _h[cc * stride + cc];
        if (tank != null)
        {
            s.RingH = _h[cc * stride + cc + tank.R + 1];
        }

        s.Walls = TarPitWalls.WallCellCount(v);
        if (deep < 0)
        {
            Snap take7 = s;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Snap.Take: returns {take7} (line 107)");
            }

            return take7;
        }

        float surf = _h[deep] + _d[deep];
        s.Level = o.y + surf;
        Array.Clear(_seen, 0, n);
        int head = 0, tail = 0;
        _q[tail++] = deep;
        _seen[deep] = true;
        double inside = 0;
        float smin = float.MaxValue, smax = float.MinValue;
        while (head < tail)
        {
            int i = _q[head++];
            s.Region++;
            inside += _d[i];
            if (_d[i] > 0.02f)
            {
                float sf = _h[i] + _d[i];
                if (sf < smin)
                {
                    smin = sf;
                }

                if (sf > smax)
                {
                    smax = sf;
                }
            }

            int x = i % stride, y = i / stride;
            for (int k = 0; k < 4; k++)
            {
                int nx = x + Ox[k], ny = y + Oy[k];
                if (nx < 0 || ny < 0 || nx > w || ny > w)
                {
                    continue;
                }

                int j = ny * stride + nx;
                if (_seen[j] || _h[j] >= surf - 0.01f)
                {
                    continue;
                }

                _seen[j] = true;
                _q[tail++] = j;
            }
        }

        s.Inside = (float)inside * c2;
        s.Outside = s.Total - s.Inside;
        s.Spread = smax > smin ? smax - smin : 0f;
        int pass;
        s.Spill4 = o.y + SpillLevel(deep, w, stride, false, out pass);
        s.Spill8 = o.y + SpillLevel(deep, w, stride, true, out pass);
        s.Pass = pass >= 0
            ? "(" + F2(o.x + (pass % stride - w / 2) * v.m_scale) + ", " + F2(o.y + _h[pass]) + ", " +
              F2(o.z + (pass / stride - w / 2) * v.m_scale) + ")"
            : "-";
        {
            Snap take8 = s;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Snap.Take: returns {take8} (line 133)");
            }

            return take8;
        }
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
        if (!Escapes(seed, w, stride, hi, diag, null))
        {
            float spillLevel = hi;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Snap.SpillLevel: returns {spillLevel} (line 144)");
            }

            return spillLevel;
        }

        for (int it = 0; it < 24; it++)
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

        // the region just below the saddle: a cell next to it whose height is within 3 cm above `lo` is part of the
        // lowest rim
        Escapes(seed, w, stride, lo, diag, _q);
        int kk = diag ? 8 : 4, n = stride * stride;
        for (int i = 0; i < n && pass < 0; i++)
        {
            if (!_seen[i])
            {
                continue;
            }

            int x = i % stride, y = i / stride;
            for (int k = 0; k < kk; k++)
            {
                int nx = x + Ox[k], ny = y + Oy[k];
                if (nx < 0 || ny < 0 || nx > w || ny > w)
                {
                    continue;
                }

                int j = ny * stride + nx;
                if (!_seen[j] && _h[j] >= lo && _h[j] <= hi + 0.03f)
                {
                    pass = j;
                    break;
                }
            }
        }

        {
            float spillLevelResult = hi;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Snap.SpillLevel: returns {spillLevelResult} (line 165)");
            }

            return spillLevelResult;
        }
    }

    // flood from seed through cells lower than `level`; true when it reaches the grid's border zone. Leaves the visited
    // cells in _seen when `keep` != null.
    internal static bool Escapes(int seed, int w, int stride, float level, bool diag, int[] keep)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"Snap.Escapes(seed={seed}, w={w}, stride={stride}, level={level}, diag={diag}, keep={keep})");
        }

        int n = stride * stride;
        if (_h[seed] >= level)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"Snap.Escapes: returns false (line 173) - inputs (seed={seed}, w={w}, stride={stride}, " +
                    $"level={level}, diag={diag}, keep={keep})");
            }

            return false;
        }

        Array.Clear(_seen, 0, n);
        int[] q = keep ?? _q;
        int head = 0, tail = 0;
        q[tail++] = seed;
        _seen[seed] = true;
        int kk = diag ? 8 : 4;
        bool out_ = false;
        while (head < tail)
        {
            int i = q[head++];
            int x = i % stride, y = i / stride;
            if (x <= 1 || y <= 1 || x >= w - 1 || y >= w - 1)
            {
                out_ = true;
                if (keep == null)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Verbose(
                            $"Snap.Escapes: returns true (line 181) - inputs (seed={seed}, w={w}, stride={stride}, " +
                            $"level={level}, diag={diag}, keep={keep})");
                    }

                    return true;
                }
            }

            for (int k = 0; k < kk; k++)
            {
                int nx = x + Ox[k], ny = y + Oy[k];
                if (nx < 0 || ny < 0 || nx > w || ny > w)
                {
                    continue;
                }

                int j = ny * stride + nx;
                if (_seen[j] || _h[j] >= level)
                {
                    continue;
                }

                _seen[j] = true;
                q[tail++] = j;
            }
        }

        {
            bool escapes = out_;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Snap.Escapes: returns {escapes} (line 191)");
            }

            return escapes;
        }
    }

    // --- snapshot of a pool ------------------------------------------------------------------------------------------
    internal sealed class Snap
    {
        public float Inside, Outside, TankIn, Ring, CentreH, RingH, CellScale;

        public string InvalidReason = "not sampled", Pass = "-";
        public float Total, Level, Border, Spread, Spill4 = float.NaN, Spill8 = float.NaN;
        public bool Valid;
        public int Wet, Region, Walls, Width, DepthCount = -1, HeightCount = -1;

        /// Step 4: the measurement state - VALID-WET, VALID-EMPTY (a real zero), or INVALID (never a volume result).
        public string State => !Valid ? "INVALID" : Wet > 0 ? "VALID-WET" : "VALID-EMPTY";
    }
}
