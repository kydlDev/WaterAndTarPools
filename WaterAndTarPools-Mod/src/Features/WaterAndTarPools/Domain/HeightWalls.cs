// HeightWalls.cs - Wall-cell helpers of the height field (split out of HeightField, release gate G04). ...

using System.Collections.Generic;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Wall-cell helpers of the height field (split out of HeightField, release gate G04). Pure, no Unity or game
///     types: compiled into the unit tests too.
/// </summary>
internal static class HeightWalls
{
    private const double LogSeconds = 2d;
    private const int StraightNeighbours = 4;

    private static List<int> SeedNearest(bool[] isWall, List<int> walls, int w, int[] target)
    {
        int stride = w + 1;
        var queue = new List<int>();
        int[] ox = { 1, -1, 0, 0 }, oy = { 0, 0, 1, -1 };
        foreach (int i in walls)
        {
            int cx = i % stride, cy = i / stride;
            for (int k = 0; k < StraightNeighbours; k++)
            {
                // Stryker disable once Arithmetic : the offsets are symmetric (+1 / -1 and -4..4), so a flipped sign
                // visits the same cells in another order
                int x = cx + ox[k], y = cy + oy[k];
                if (!HeightField.InGrid(x, y, w) || isWall[y * stride + x])
                {
                    continue;
                }

                target[i] = y * stride + x;
                queue.Add(i);
                break;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"HeightWalls.SeedNearest: returns {queue.Count} seeded wall cell(s) of {walls.Count}");
        }

        return queue;
    }

    private static void SpreadNearest(bool[] isWall, int w, int[] target, List<int> queue)
    {
        int stride = w + 1, head = 0;
        int[] ox = { 1, -1, 0, 0 }, oy = { 0, 0, 1, -1 };
        while (head < queue.Count)
        {
            int i = queue[head++], cx = i % stride, cy = i / stride;
            for (int k = 0; k < StraightNeighbours; k++)
            {
                // Stryker disable once Arithmetic : the offsets are symmetric (+1 / -1 and -4..4), so a flipped sign
                // visits the same cells in another order
                int x = cx + ox[k], y = cy + oy[k];
                if (!HeightField.InGrid(x, y, w))
                {
                    continue;
                }

                int j = y * stride + x;
                if (!isWall[j] || target[j] >= 0)
                {
                    continue;
                }

                target[j] = target[i];
                queue.Add(j);
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"HeightWalls.SpreadNearest: reached {head} queued cell(s) (w={w})");
        }
    }

    /// For every wall cell the nearest open (non-wall) cell, walking over the wall cells in 4-neighbour steps; -1 when
    /// the grid has none.
    internal static int[] NearestOpenCells(bool[] isWall, List<int> walls, int w)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"HeightWalls.NearestOpenCells(isWall={isWall}, walls={walls}, w={w})");
        }

        int stride = w + 1, n = stride * stride;
        int[] target = new int[n];
        for (int i = 0; i < n; i++)
        {
            target[i] = -1;
        }

        List<int> queue = SeedNearest(isWall, walls, w, target);
        SpreadNearest(isWall, w, target, queue);
        {
            int[] nearestOpenCells = target;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"HeightWalls.NearestOpenCells: returns {nearestOpenCells} (line 424)");
            }

            return nearestOpenCells;
        }
    }

    internal static double Sum(IList<float> d, int n)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightWalls.Sum", LogSeconds, $"HeightWalls.Sum(d={d}, n={n})");
        }

        double s = 0d;
        for (int i = 0; i < n; i++)
        {
            s += d[i];
        }

        {
            double sum = s;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("HeightWalls.Sum:432", LogSeconds, $"HeightWalls.Sum: returns {sum} (line 432)");
            }

            return sum;
        }
    }
}
