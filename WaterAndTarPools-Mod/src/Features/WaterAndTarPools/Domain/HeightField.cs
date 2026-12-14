// HeightField.cs - The liquid rules of the pump pools as a plain height field (user spec W-1 - W-5, PLAN ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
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
