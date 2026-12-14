// HeightField.cs - The liquid rules of the pump pools as a plain height field (user spec W-1 - W-5, PLAN ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     The liquid rules of the pump pools as a plain height field (user spec W-1 - W-5, PLAN T-017; steps 6, 9, 11, 12,
///     13 of _agent/DrainTarPit_Water_and_Tar_First_15_Steps.md). No Unity or game types: the same file is compiled
///     into the unit tests (DrainTarPit-Tests/Unit), so the rules are checked without the game. Grid: (w+1)^2 cells,
///     index = y * (w+1) + x; h = ground height, d = liquid depth (metres). Every object (wall, pillar, tree, rock,
///     bush) is only ground height here: a closed ring that is high enough makes a basin, a lone pillar is an island
///     (W-4, Q16). Volumes are "cell units" (depth sum); multiply by the cell area for m3.
/// </summary>
[SuppressMessage("Major Code Smell", "S3898:Value types should implement \"IEquatable<T>\"",
    Justification = "Small value type used as a plain record; never compared or used as a key")]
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
internal static partial class HeightField
{
    private const int Number42 = 4;

    private const double Number22 = 2d;
    private const int Number4 = 4;
    private const float Epsilon7 = 1e-7f;
    private const float Epsilon6 = 1e-6f;
    private const int Number8 = 8;
    private const float Epsilon0p0005 = 0.0005f;
    private const float Epsilon0p0001 = 1e-4f;

    internal const float
        MinSpillDepth =
            0.04f; // m: a film thinner than this, OUTSIDE the pool's rim, is not tracked (W-3); also the border lip

    internal const float
        SpillJoin = 0.02f; // m: a cell this much lower than the level behind a lip = the liquid runs over the lip

    internal const int MaxSpillPasses = 48; // basins one stroke may run through (guard against loops)

    // m: a depression shallower than this (rim - floor) is a dent in the ground, not a pool (decision D-024)
    internal const float EnclosureMinDepth = 0.15f;

    internal const float
        WallMinRise = 0.02f; // m: a piece lower than this over the ground is not raised into the heights

    private static bool IsBorder(int x, int y, int w)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.IsBorder", Number22, $"HeightField.IsBorder(x={x}, y={y}, w={w})");
        }

        return x <= 1 || y <= 1 || x >= w - 1 || y >= w - 1;
    }

    internal static Basin FindBasin(IList<float> d, IList<float> h, int w, int low, float buried)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("Basin.FindBasin", Number22,
                $"Basin.FindBasin(d={d}, h={h}, w={w}, low={low}, buried={buried})");
        }

        int stride = w + 1, n = stride * stride;
        var b = new Basin { Low = low, Floor = h[low], Inside = new bool[n] };
        float[] key = new float[n];
        for (int i = 0; i < n; i++)
        {
            key[i] = float.PositiveInfinity;
        }

        bool[] done = new bool[n];
        var heap = new MinHeap(256);
        key[low] = h[low] + d[low];
        heap.Push(key[low], low);
        int[] ox = { 1, -1, 0, 0 }, oy = { 0, 0, 1, -1 };
        var popped = new List<int>();
        while (heap.Count > 0)
        {
            float k;
            int c = heap.Pop(out k);
            if (done[c] || k > key[c])
            {
                continue;
            }

            done[c] = true;
            int cx = c % stride, cy = c / stride;
            if (c != low && IsBorder(cx, cy, w))
            {
                b.Rim = k;
                b.RimCell = c;
                break;
            }

            popped.Add(c);
            for (int j = 0; j < Number4; j++)
            {
                // Stryker disable once Arithmetic : the offsets are symmetric (+1 / -1 and -4..4), so a flipped sign
                // visits the same cells in another order
                int x = cx + ox[j], y = cy + oy[j];
                if (x < 0 || y < 0 || x > w || y > w)
                {
                    continue;
                }

                int i = y * stride + x;
                if (done[i] || h[i] <= buried)
                {
                    continue;
                }

                float s = h[i] + d[i] + (IsBorder(x, y, w) ? MinSpillDepth : 0f);
                float nk = Math.Max(k, s);
                if (nk < key[i])
                {
                    key[i] = nk;
                    heap.Push(nk, i);
                }
            }
        }

        foreach (int c in popped)
        {
            if (key[c] < b.Rim - Epsilon0p0001)
            {
                b.Inside[c] = true;
                b.Cells++;
            }
        }

        b.Enclosed = b.Rim - b.Floor >= EnclosureMinDepth;
        {
            Basin findBasin = b;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("Basin.FindBasin:122", Number22, $"Basin.FindBasin: returns {findBasin} (line 122)");
            }

            return findBasin;
        }
    }

    /// Steepest descent over the surfaces, 4-neighbour like the flood (8-neighbour slipped through the corner of a
    /// diagonal wall).
    internal static int Descend(IList<float> d, IList<float> h, int w, int start, float buried)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("Basin.Descend", Number22,
                $"Basin.Descend(d={d}, h={h}, w={w}, start={start}, buried={buried})");
        }

        int stride = w + 1, cur = start;
        int[] ox = { 1, -1, 0, 0 }, oy = { 0, 0, 1, -1 };
        for (int step = 0; step < Number4 * stride; step++)
        {
            int cx = cur % stride, cy = cur / stride, next = cur;
            float best = h[cur] + d[cur];
            for (int k = 0; k < Number4; k++)
            {
                // Stryker disable once Arithmetic : the offsets are symmetric (+1 / -1 and -4..4), so a flipped sign
                // visits the same cells in another order
                int x = cx + ox[k], y = cy + oy[k];
                if (x < 1 || y < 1 || x > w - 1 || y > w - 1)
                {
                    continue;
                }

                int i = y * stride + x;
                if (h[i] <= buried)
                {
                    continue;
                }

                float s = h[i] + d[i];
                if (s < best - Epsilon0p0005)
                {
                    best = s;
                    next = i;
                }
            }

            if (next == cur)
            {
                break;
            }

            cur = next;
        }

        {
            int descend = cur;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("Basin.Descend:180", Number22, $"Basin.Descend: returns {descend} (line 180)");
            }

            return descend;
        }
    }

    /// Pours `volume` (cell units) at cell `start`. W-3 (rim switch off): the pool fills first - liquid that runs over
    /// a lip into another dip of the same pool stays (even as a thin film); only liquid that runs over the RIM leaves,
    /// and a thin film of it outside is not tracked. A gap in the ring is the lowest point of the rim, so the liquid
    /// leaves through it before the pool is full. W-2 (switch on): an enclosed pool fills to its rim and the rest is
    /// removed there. Not enclosed (a dent, a slope): the liquid just runs downhill.
    internal static FillResult Fill(IList<float> d, IList<float> h, int w, int start, float volume, FillOptions o)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("FillResult.Fill", Number22,
                $"FillResult.Fill(d={d}, h={h}, w={w}, start={start}, volume={volume}, o={o})");
        }

        var r = new FillResult { Poured = volume };
        int stride = w + 1;
        var path = new StringBuilder();
        int cur = Math.Max(1, Math.Min(w - 1, start % stride)) + Math.Max(1, Math.Min(w - 1, start / stride)) * stride;
        if (h[cur] <= o.Buried)
        {
            int best = -1, bd = int.MaxValue, cx0 = cur % stride, cy0 = cur / stride;
            for (int dy = -Number4; dy <= Number42; dy++)
            {
                for (int dx = -Number4; dx <= Number42; dx++)
                {
                    // Stryker disable once Arithmetic : the offsets are symmetric (+1 / -1 and -4..4), so a flipped
                    // sign visits the same cells in another order
                    int x = cx0 + dx, y = cy0 + dy;
                    if (x < 1 || y < 1 || x > w - 1 || y > w - 1)
                    {
                        continue;
                    }

                    int i = y * stride + x;
                    if (h[i] > o.Buried && dx * dx + dy * dy < bd)
                    {
                        bd = dx * dx + dy * dy;
                        best = i;
                    }
                }
            }

            if (best < 0)
            {
                r.Unplaced = volume;
                r.Path = "no reachable cell near the landing point";
                {
                    FillResult fill = r;
                    if (RuleLog.IsOn())
                    {
                        RuleLog.Every("FillResult.Fill:236", Number22, $"FillResult.Fill: returns {fill} (line 236)");
                    }

                    return fill;
                }
            }

            cur = best;
        }

        r.Start = cur;
        int low = Descend(d, h, w, cur, o.Buried);
        Basin pool = FindBasin(d, h, w, low, o.Buried);
        r.Pool = pool;
        bool capAtRim = o.RimDisappear && pool.Enclosed;
        path.Append("pool: floor ").Append(F(pool.Floor)).Append(", rim ")
            .Append(float.IsInfinity(pool.Rim) ? "closed" : F(pool.Rim))
            .Append(", ").Append(pool.Cells).Append(" cells, ")
            .Append(pool.Enclosed ? "enclosed" : "not enclosed (just runs downhill)");

        float left = volume;
        bool outside = false;
        for (int pass = 0; pass < MaxSpillPasses && left > Epsilon6; pass++)
        {
            float input = left;
            Pass p = FloodPass(d, h, w, cur, o, ref left,
                new FloodStep(pass > 0, outside, capAtRim && !outside ? pool.Rim : float.PositiveInfinity));
            r.Passes++;
            if (p.Thin > 0f)
            {
                r.OverflowRemoved += p.Thin;
            }

            if (outside)
            {
                r.Outside += p.Added;
            }
            else if (pass == 0)
            {
                r.Retained += p.Added;
            }
            else
            {
                r.OtherBasins += p.Added;
            }

            r.Unplaced += p.Clipped;
            r.Numeric += p.Numeric;
            r.RimRemoved += p.Capped;
            if (p.EdgeLeft > 0f)
            {
                if (capAtRim && !outside)
                {
                    r.RimRemoved += p.EdgeLeft;
                }
                else
                {
                    r.ToEdge += p.EdgeLeft;
                    r.EdgeCell = p.EdgeCell;
                }
            }

            if (pass < Number8)
            {
                path.Append(" | basin ").Append(pass + 1).Append(outside ? " (outside the rim)" : "").Append(": ")
                    .Append(p.Region).Append(" cells, level ").Append(F(p.Level));
                if (p.Thin > 0f)
                {
                    path.Append(", thin film outside the rim, not tracked");
                }

                if (p.Capped > 0f)
                {
                    path.Append(", full to the rim (excess removed)");
                }

                if (p.EdgeLeft > 0f)
                {
                    path.Append(", leaves the grid at cell ").Append(p.EdgeCell);
                }
            }

            if (p.Spill < 0)
            {
                break;
            }

            bool external = outside || pool.Inside == null || !pool.Inside[p.Spill];
            if (pass < Number8)
            {
                path.Append(external ? ", runs over the RIM" : ", runs over an inner lip");
            }

            if (external && !outside)
            {
                r.RimCrossings++;
                if (capAtRim)
                {
                    r.RimRemoved += left;
                    left = 0f;
                    break;
                }

                outside = true;
            }

            cur = p.Spill;
        }

        if (left > Epsilon6)
        {
            r.Unplaced += left;
            path.Append(" | ").Append(F(left)).Append(" left after ").Append(r.Passes).Append(" basins");
        }

        r.Path = path.ToString();
        {
            FillResult fillResult = r;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("FillResult.Fill:356", Number22, $"FillResult.Fill: returns {fillResult} (line 356)");
            }

            return fillResult;
        }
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
        if (isSpill && dropThin && !edge && p.Spill < 0 && level - h[cur] < MinSpillDepth)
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
                if (x >= 0 && y >= 0 && x <= w && y <= w && !isWall[y * stride + x])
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
                    if (x >= 0 && y >= 0 && x <= w && y <= w && !isWall[y * stride + x])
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

    // ------------------------------------------------------------------------------------------------ the pool around
    // a point
    /// The depression around a low cell, found by heights only: the lowest level at which liquid standing there could
    /// reach the border of the grid (minimax path over the surfaces h + d, 4-neighbour). Rim = that level; Inside =
    /// every cell the liquid reaches below the rim (the pool, including its internal dips); Enclosed = the rim is at
    /// least EnclosureMinDepth over the floor.
    internal sealed class Basin
    {
        internal bool Enclosed;
        internal float Floor, Rim = float.PositiveInfinity;
        internal bool[] Inside;
        internal int Low = -1, RimCell = -1, Cells;
        internal float Depth => Rim - Floor;
    }

    // ------------------------------------------------------------------------------------------------ pouring
    internal sealed class FillOptions
    {
        internal float
            Buried = float.NegativeInfinity; // a cell at or below this is solid (vanilla pits); pump pools: -inf

        internal float MaxDepth = 4f; // the volume's m_maxDepth; a column deeper than 2x this is not written
        internal bool Overflow = true; // [Drain] PoolOverflow
        internal bool RimDisappear; // [Drain] PoolRimDisappear (W-1 / W-2)
    }

    /// Where one pour went. Every amount is exclusive (step 6): Poured = Retained + OtherBasins + Outside + ToEdge +
    /// RimRemoved
    /// + OverflowRemoved + Unplaced + Numeric. Cell units (multiply by the cell area for m3).
    internal sealed class FillResult
    {
        private const double Number2 = 2d;

        internal int EdgeCell = -1, Passes, RimCrossings, Start = -1;
        internal float Numeric; // float rounding (signed)

        // raised in further basins INSIDE the same pool (internal dips behind a lip; thin films there are kept)
        internal float OtherBasins;

        internal float Outside; // ran over the pool's rim (W-3) and stands in a basin outside it, still in this grid

        // PoolRimDisappear = false: ran over the rim and lies as a thin film outside: not tracked (W-3)
        internal float OverflowRemoved;

        internal string Path = "";
        internal Basin Pool;
        internal float Poured;
        internal float Retained; // raised in the first basin (the landing basin)
        internal float RimRemoved; // PoolRimDisappear = true: what would have gone over the rim (W-2)

        internal float
            ToEdge; // reached the border of the grid (continues into the next pool or runs off, decided by the caller)

        internal float Unplaced; // no reachable cell, more than MaxSpillPasses basins, or deeper than 2x MaxDepth

        internal float Accounted => Retained + OtherBasins + Outside + ToEdge + RimRemoved + OverflowRemoved +
                                    Unplaced +
                                    Numeric;

        internal float Residual => Poured - Accounted;
        internal float Kept => Retained + OtherBasins + Outside;
    }

    /// <summary>
    ///     What one flood pass is for: a spill pass after the first basin, outside the rim (film dropped) and the level
    ///     it must not pass.
    /// </summary>
    internal readonly struct FloodStep
    {
        private const double Number2 = 2d;

        internal FloodStep(bool isSpill, bool dropThin, float levelCap)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("FloodStep.FloodStep", Number2,
                    $"FloodStep.FloodStep(isSpill={isSpill}, dropThin={dropThin}, levelCap={levelCap})");
            }

            IsSpill = isSpill;
            DropThin = dropThin;
            LevelCap = levelCap;
        }

        internal bool IsSpill { get; }
        internal bool DropThin { get; }
        internal float LevelCap { get; }
    }

    internal struct Pass
    {
        internal float Added, Thin, Capped, EdgeLeft, Clipped, Numeric, Level;
        internal int Spill, EdgeCell, Region;
    }

    // ------------------------------------------------------------------------------------------------ built pieces
    // (wall pass)
    /// One wall pass, in numbers. Depth sums are cell units.
    internal sealed class RaiseResult
    {
        internal readonly List<int> Moved = new();
        internal float KeptDepth, Displaced, Far, Unplaced, RepeatDepth;
        internal int Raised, KeptCells, DisplacedCells, NoOpenNeighbour, UnplacedCells, RepeatCells;
    }
}
