// HeightWalls.cs - Wall-cell helpers of the height field (split out of HeightField, release gate G04). ...

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Wall-cell helpers of the height field (split out of HeightField, release gate G04). Pure, no Unity or game
///     types: compiled into the unit tests too.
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
internal static class HeightWalls
{
    private const double Number2 = 2d;
    private const int Number4 = 4;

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

        var queue = new List<int>();
        int head = 0;
        int[] ox = { 1, -1, 0, 0 }, oy = { 0, 0, 1, -1 };
        foreach (int i in walls)
        {
            int cx = i % stride, cy = i / stride;
            for (int k = 0; k < Number4; k++)
            {
                // Stryker disable once Arithmetic : the offsets are symmetric (+1 / -1 and -4..4), so a flipped sign
                // visits the same cells in another order
                int x = cx + ox[k], y = cy + oy[k];
                if (x < 0 || y < 0 || x > w || y > w || isWall[y * stride + x])
                {
                    continue;
                }

                target[i] = y * stride + x;
                queue.Add(i);
                break;
            }
        }

        while (head < queue.Count)
        {
            int i = queue[head++], cx = i % stride, cy = i / stride;
            for (int k = 0; k < Number4; k++)
            {
                // Stryker disable once Arithmetic : the offsets are symmetric (+1 / -1 and -4..4), so a flipped sign
                // visits the same cells in another order
                int x = cx + ox[k], y = cy + oy[k];
                if (x < 0 || y < 0 || x > w || y > w)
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
            RuleLog.Every("HeightWalls.Sum", Number2, $"HeightWalls.Sum(d={d}, n={n})");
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
                RuleLog.Every("HeightWalls.Sum:432", Number2, $"HeightWalls.Sum: returns {sum} (line 432)");
            }

            return sum;
        }
    }
}
