// HeightField.Part2.cs - more members of HeightField (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using System.Globalization;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

internal static partial class HeightField
{
    /// True when the cell (x, y) lies inside a grid of w + 1 cells per side.
    internal static bool InGrid(int x, int y, int w)
    {
        bool inside = x >= 0 && y >= 0 && x <= w && y <= w;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.InGrid", 2d, $"HeightField.InGrid: returns {inside} (x={x}, y={y}, w={w})");
        }

        return inside;
    }

    // One basin: runs downhill from `start`, then a priority flood raises the level over the connected low cells until
    // `remaining` is used up. Spill >= 0: the level reached a lip and a cell behind it is lower; `remaining` is what
    // still has to go somewhere. EdgeLeft > 0: the level reached the border of the grid (MinSpillDepth over its lowest
    // border cell). levelCap: the level never goes above it, the rest is Capped (W-2). dropThin: this pass is outside
    // the rim, a film thinner than MinSpillDepth is not kept.
    internal static Pass FloodPass(IList<float> d, IList<float> h, int w, int start, FillOptions o, ref float remaining,
        FloodStep step)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("Pass.FloodPass", Number22,
                $"Pass.FloodPass(d={d}, h={h}, w={w}, start={start}, o={o}, remaining={remaining}, step={step})");
        }

        float buried = o.Buried, maxDepth = o.MaxDepth;
        bool overflow = o.Overflow, isSpill = step.IsSpill, dropThin = step.DropThin;
        float levelCap = step.LevelCap;
        var p = new Pass { Spill = -1, EdgeCell = -1 };
        int stride = w + 1, n = stride * stride;
        int cur = Descend(d, h, w, start, buried);
        bool[] inRegion = new bool[n];
        bool[] inFrontier = new bool[n];
        var region = new List<int> { cur };
        inRegion[cur] = true;
        var frontier = new List<int>();
        int[] ox = { 1, -1, 0, 0 }, oy = { 0, 0, 1, -1 };
        Action<int> addNeighbours = c =>
        {
            int cx = c % stride, cy = c / stride;
            for (int k = 0; k < 4; k++)
            {
                // Stryker disable once Arithmetic : the offsets are symmetric (+1 / -1 and -4..4), so a flipped sign
                // visits the same cells in another order
                int x = cx + ox[k], y = cy + oy[k];
                if (x < 0 || y < 0 || x > w || y > w)
                {
                    continue;
                }

                int i = y * stride + x;
                if (inRegion[i] || inFrontier[i] || h[i] <= buried)
                {
                    continue;
                }

                inFrontier[i] = true;
                frontier.Add(i);
            }
        };
        addNeighbours(cur);
        float level = h[cur] + d[cur], rem = remaining;
        bool edge = false, capped = false;
        int edgeF = -1;
        float edgeFs = float.MaxValue;
        int partial = -1;
        float partialAmt = 0f;
        while (rem > Epsilon7 && (frontier.Count > 0 || edgeF >= 0))
        {
            float cap = edgeF >= 0 ? edgeFs + MinSpillDepth : float.MaxValue;
            int fk = -1;
            float fs = float.MaxValue;
            for (int k = 0; k < frontier.Count; k++)
            {
                int f0 = frontier[k];
                float s = h[f0] + d[f0];
                if (s < fs)
                {
                    fs = s;
                    fk = k;
                }
            }

            float target = Math.Min(Math.Min(fs, cap), levelCap);
            float need = region.Count * Math.Max(0f, target - level);
            if (rem < need)
            {
                level += rem / region.Count;
                rem = 0f;
                break;
            }

            rem -= need;
            level = Math.Max(level, target);
            if (levelCap <= fs && levelCap <= cap)
            {
                capped = true;
                break;
            }

            if (cap <= fs)
            {
                edge = true;
                break;
            }

            int f = frontier[fk];
            frontier[fk] = frontier[frontier.Count - 1];
            frontier.RemoveAt(frontier.Count - 1);
            int fx = f % stride, fy = f / stride;
            if (IsBorder(fx, fy, w))
            {
                if (fs < edgeFs)
                {
                    edgeFs = fs;
                    edgeF = f;
                }

                continue;
            }

            float join = Math.Max(0f, level - fs);
            if (overflow && join > SpillJoin)
            {
                p.Spill = f;
                break;
            }

            if (join > rem)
            {
                partial = f;
                partialAmt = rem;
                rem = 0f;
                break;
            }

            rem -= join;
            region.Add(f);
            inRegion[f] = true;
            addNeighbours(f);
        }

        if (edge)
        {
            if (edgeF >= 0 && rem > Epsilon7)
            {
                p.EdgeCell = edgeF;
                p.EdgeLeft = rem;
            }

            rem = 0f;
        }
        else if (capped)
        {
            p.Capped = rem;
            rem = 0f;
        }
        else if (rem > Epsilon7 && p.Spill < 0)
        {
            // closed basin (nothing left on the frontier, no way out): the level just rises - unless it is capped at
            // the rim
            float up = rem / region.Count;
            if (level + up > levelCap)
            {
                float fit = Math.Max(0f, levelCap - level) * region.Count;
                p.Capped = rem - fit;
                level = levelCap;
            }
            else
            {
                level += up;
            }

            rem = 0f;
        }
        else
        {
            // nothing else to do for this case
        }

        p.Level = level;
        p.Region = region.Count;
        // A thin film outside the rim is not tracked (W-3) - but only a film that comes to REST here. Liquid that is
        // still on its way (it reached the grid border or spills on over a further lip) is a stream, however thin it
        // lies where it starts: it goes on to the edge (next pool / runoff) or the next basin. Before 2026-10-20 the
        // whole rest of a stroke was dropped here as soon as the first cell outside the rim was thin (in game: 100 of
        // 100 m3 'ran over the rim (thin, not tracked)' at a full pool on a slope).
        bool thinSpill = isSpill && dropThin && !edge;
        if (thinSpill && p.Spill < 0 && level - h[cur] < MinSpillDepth)
        {
            // Nothing else of this pass counts, so nothing is counted twice.
            p.Thin = remaining;
            p.EdgeLeft = 0f;
            p.EdgeCell = -1;
            p.Capped = 0f;
            p.Spill = -1;
            remaining = 0f;
            {
                Pass floodPass = p;
                if (RuleLog.IsOn())
                {
                    RuleLog.Every("Pass.FloodPass:548", Number22, $"Pass.FloodPass: returns {floodPass} (line 548)");
                }

                return floodPass;
            }
        }

        float consumed = remaining - rem, added = 0f, clipped = 0f;
        foreach (int i in region)
        {
            float want = level - h[i], nd = Math.Min(want, maxDepth * 2f);
            if (want > nd && want > d[i])
            {
                clipped += want - Math.Max(nd, d[i]);
            }

            if (nd > d[i])
            {
                added += nd - d[i];
                d[i] = nd;
            }
        }

        if (partial >= 0 && partialAmt > 0f)
        {
            d[partial] += partialAmt;
            added += partialAmt;
        }

        p.Added = added;
        p.Clipped = clipped;
        p.Numeric = consumed - p.EdgeLeft - p.Capped - added - clipped;
        remaining = rem;
        {
            Pass floodPassResult = p;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("Pass.FloodPass:585", Number22, $"Pass.FloodPass: returns {floodPassResult} (line 585)");
            }

            return floodPassResult;
        }
    }

    /// Raises the cells under built pieces (and trees / rocks / bushes: every object is just height, W-4) into the
    /// ground heights and moves only the liquid the piece really displaces (step 12): a cell's surface was (old ground
    /// + depth); after the ground rises to `top` the liquid above `top` stays where it is (a submerged piece), only the
    /// part below `top` is pushed to the open 4-neighbours, or to the nearest open cell found over the wall cells. It
    /// is never deleted (W-5): with no open cell anywhere it stays. `prevTop`: the top each cell had at the last pass.
    /// The game rewrites every height to the terrain once a second, but the liquid on a cell that was already raised to
    /// the same top stood on that top, so nothing is displaced again (step 9). `lastMoved`: cells that displaced liquid
    /// at the last pass, to count repeats (RepeatCells should be 0 for a pool at rest).
    internal static RaiseResult RaiseCells(IList<float> h, IList<float> d, int w, IDictionary<int, float> raise,
        IDictionary<int, float> prevTop,
        ICollection<int> lastMoved)
    {
        var r = new RaiseResult();
        int stride = w + 1, n = stride * stride;
        bool[] isWall = new bool[n];
        var walls = new List<int>();
        var push = new List<KeyValuePair<int, float>>();
        foreach (KeyValuePair<int, float> kv in raise)
        {
            int i = kv.Key;
            float top = kv.Value;
            if (i < 0 || i >= n || top <= h[i] + WallMinRise)
            {
                continue;
            }

            float
                baseH = h[i],
                pt = 0f; // assigned up front: a chained out-variable breaks Stryker's mutants (Safe Mode)
            if (prevTop != null && prevTop.TryGetValue(i, out pt) && pt > baseH)
            {
                baseH = pt;
            }

            h[i] = top;
            r.Raised++;
            isWall[i] = true;
            walls.Add(i);
            if (d[i] <= 0f)
            {
                continue;
            }

            if (top - baseH <= WallMinRise)
            {
                r.KeptCells++;
                r.KeptDepth += d[i];
                continue;
            }

            float stay = Math.Max(0f, baseH + d[i] - top), move = d[i] - stay;
            if (stay > 0f)
            {
                r.KeptCells++;
                r.KeptDepth += stay;
            }

            if (move <= 0f)
            {
                continue;
            }

            d[i] = stay;
            push.Add(new KeyValuePair<int, float>(i, move));
        }

        if (push.Count == 0)
        {
            return r;
        }

        int[] ox = { 1, -1, 0, 0 }, oy = { 0, 0, 1, -1 };
        int[] target = null;
        foreach (KeyValuePair<int, float> kv in push)
        {
            int i = kv.Key;
            float amt = kv.Value;
            int cx = i % stride, cy = i / stride, free = 0;
            for (int k = 0; k < Number4; k++)
            {
                int x = cx + ox[k], y = cy + oy[k];
                if (InGrid(x, y, w) && !isWall[y * stride + x])
                {
                    free++;
                }
            }

            r.DisplacedCells++;
            r.Moved.Add(i);
            if (lastMoved != null && lastMoved.Contains(i))
            {
                r.RepeatCells++;
                r.RepeatDepth += amt;
            }

            if (free > 0)
            {
                float share = amt / free;
                for (int k = 0; k < Number4; k++)
                {
                    int x = cx + ox[k], y = cy + oy[k];
                    if (InGrid(x, y, w) && !isWall[y * stride + x])
                    {
                        d[y * stride + x] += share;
                    }
                }

                r.Displaced += amt;
                continue;
            }

            r.NoOpenNeighbour++;
            if (target == null)
            {
                target = HeightWalls.NearestOpenCells(isWall, walls, w);
            }

            int t = target[i];
            if (t < 0)
            {
                d[i] += amt;
                r.UnplacedCells++;
                r.Unplaced += amt;
                continue;
            } // no open cell in the whole grid: it stays, it is NOT deleted

            d[t] += amt;
            r.Displaced += amt;
            r.Far += amt;
        }

        return r;
    }

    private static string F(float v)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.F", Number22, $"HeightField.F(v={v})");
        }

        return v.ToString("0.000", CultureInfo.InvariantCulture);
    }
}
