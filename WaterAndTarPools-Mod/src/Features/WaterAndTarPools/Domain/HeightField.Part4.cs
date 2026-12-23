// HeightField.Part4.cs - more members of HeightField (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using System.Globalization;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

internal static partial class HeightField
{
    /// The liquid of the raised cell i (`range` = old base height, new top): the part above the top stays (a submerged
    /// piece), the part below is queued to be pushed away.
    private static void PushAway(IList<float> d, int i, KeyValuePair<float, float> range, RaiseTarget t)
    {
        float baseH = range.Key, top = range.Value;
        float stay = Math.Max(0f, baseH + d[i] - top), move = d[i] - stay;
        if (top - baseH <= WallMinRise)
        {
            stay = d[i];
            move = 0f;
        }

        if (stay > 0f)
        {
            t.R.KeptCells++;
            t.R.KeptDepth += stay;
        }

        if (move > 0f)
        {
            d[i] = stay;
            t.Push.Add(new KeyValuePair<int, float>(i, move));
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.PushAway", LogSeconds, $"HeightField.PushAway: cell {i} stay={stay}, " +
                                                              $"move={move}");
        }
    }

    /// Moves the displaced liquid `amt` of wall cell i to its open 4-neighbours, or to the nearest open cell.
    private static void DisplaceOne(IList<float> d, int w, int i, float amt, ICollection<int> lastMoved,
        RaiseTarget t, ref int[] target)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.DisplaceOne", LogSeconds, $"HeightField.DisplaceOne(i={i}, amt={amt}, w={w})");
        }

        RaiseResult r = t.R;
        int free = OpenNeighbours(t.IsWall, w, i);
        r.DisplacedCells++;
        r.Moved.Add(i);
        if (lastMoved != null && lastMoved.Contains(i))
        {
            r.RepeatCells++;
            r.RepeatDepth += amt;
        }

        if (free > 0)
        {
            ShareToNeighbours(d, t.IsWall, w, new KeyValuePair<int, float>(i, amt / free));
            r.Displaced += amt;
        }
        else
        {
            r.NoOpenNeighbour++;
            target ??= HeightWalls.NearestOpenCells(t.IsWall, t.Walls, w);
            PlaceFar(d, r, i, amt, target[i]);
        }
    }

    private static int OpenNeighbours(bool[] isWall, int w, int i)
    {
        int stride = w + 1, cx = i % stride, cy = i / stride, free = 0;
        for (int k = 0; k < StraightNeighbours; k++)
        {
            int x = cx + FloodOx[k], y = cy + FloodOy[k];
            if (InGrid(x, y, w) && !isWall[y * stride + x])
            {
                free++;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.OpenNeighbours", LogSeconds,
                $"HeightField.OpenNeighbours: returns {free} (i={i})");
        }

        return free;
    }

    /// Adds `at.Value` to every open 4-neighbour of cell `at.Key`.
    private static void ShareToNeighbours(IList<float> d, bool[] isWall, int w, KeyValuePair<int, float> at)
    {
        int stride = w + 1, cx = at.Key % stride, cy = at.Key / stride;
        for (int k = 0; k < StraightNeighbours; k++)
        {
            int x = cx + FloodOx[k], y = cy + FloodOy[k];
            if (InGrid(x, y, w) && !isWall[y * stride + x])
            {
                d[y * stride + x] += at.Value;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.ShareToNeighbours", LogSeconds,
                $"HeightField.ShareToNeighbours: cell {at.Key} share={at.Value}");
        }
    }

    /// No open neighbour: the liquid goes to the nearest open cell `to`; with none in the whole grid it stays (it is
    /// NOT deleted).
    private static void PlaceFar(IList<float> d, RaiseResult r, int i, float amt, int to)
    {
        if (to < 0)
        {
            d[i] += amt;
            r.UnplacedCells++;
            r.Unplaced += amt;
        }
        else
        {
            d[to] += amt;
            r.Displaced += amt;
            r.Far += amt;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.PlaceFar", LogSeconds, $"HeightField.PlaceFar: cell {i} amt={amt}, to={to}");
        }
    }

    private static string F(float v)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.F", LogSeconds, $"HeightField.F(v={v})");
        }

        return v.ToString("0.000", CultureInfo.InvariantCulture);
    }
}
