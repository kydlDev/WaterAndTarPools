// PoolSnapshot.Part2.cs - more members of PoolSnapshot (class split: no class over 500 lines)

using System;
using KydlCore.Common;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Debug;

internal static partial class PoolSnapshot
{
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
}
