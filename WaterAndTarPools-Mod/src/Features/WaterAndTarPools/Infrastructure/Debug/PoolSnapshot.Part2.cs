// PoolSnapshot.Part2.cs - more members of PoolSnapshot (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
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

        bool escapes = false;
        if (_h[seed] < level)
        {
            Array.Clear(_seen, 0, stride * stride);
            escapes = FloodEscapes(seed, new KeyValuePair<int, int>(w, stride), level, diag, keep);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.Escapes: returns {escapes} (seed={seed}, w={w}, level={level}, keep={keep})");
        }

        return escapes;
    }

    /// The flood itself: `grid` = (w, stride). Stops at the first border cell when `keep` is null.
    private static bool FloodEscapes(int seed, KeyValuePair<int, int> grid, float level, bool diag, int[] keep)
    {
        int w = grid.Key, stride = grid.Value;
        int[] q = keep ?? _q;
        int head = 0, tail = 0;
        q[tail++] = seed;
        _seen[seed] = true;
        int kk = diag ? AllNeighbours : StraightNeighbours;
        bool reached = false;
        bool wantAll = keep != null;
        while (head < tail && (wantAll || !reached))
        {
            int i = q[head++];
            int x = i % stride, y = i / stride;
            reached = reached || OnGridBorder(x, y, w);
            tail = SpreadFlood(q, tail, new KeyValuePair<int, int>(i, kk), grid, level);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.FloodEscapes: returns {reached} (seed={seed}, visited={tail})");
        }

        return reached;
    }

    private static bool OnGridBorder(int x, int y, int w)
    {
        bool border = x <= 1 || y <= 1 || x >= w - 1 || y >= w - 1;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.OnGridBorder: returns {border} (x={x}, y={y}, w={w})");
        }

        return border;
    }

    private static bool InsideGrid(int x, int y, int w)
    {
        bool inside = x >= 0 && y >= 0 && x <= w && y <= w;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.InsideGrid: returns {inside} (x={x}, y={y}, w={w})");
        }

        return inside;
    }

    /// Queues the unvisited cells next to cell `at.Key` (`at.Value` neighbours) that are lower than level.
    private static int SpreadFlood(int[] q, int tail, KeyValuePair<int, int> at, KeyValuePair<int, int> grid,
        float level)
    {
        int w = grid.Key, stride = grid.Value;
        int x = at.Key % stride, y = at.Key / stride;
        for (int k = 0; k < at.Value; k++)
        {
            int nx = x + Ox[k], ny = y + Oy[k];
            int j = ny * stride + nx;
            if (InsideGrid(nx, ny, w) && !_seen[j] && _h[j] < level)
            {
                _seen[j] = true;
                q[tail++] = j;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Snap.SpreadFlood: returns {tail} (cell={at.Key}, level={level})");
        }

        return tail;
    }
}
