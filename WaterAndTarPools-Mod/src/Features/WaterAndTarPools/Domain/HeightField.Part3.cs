// HeightField.Part3.cs - more members of HeightField (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using System.Text;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

internal static partial class HeightField
{
    private static int ClampStart(int w, int start)
    {
        int stride = w + 1;
        int cx = Math.Max(1, Math.Min(w - 1, start % stride)), cy = Math.Max(1, Math.Min(w - 1, start / stride));
        int cell = cx + cy * stride;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.ClampStart", LogSeconds,
                $"HeightField.ClampStart: returns {cell} (start={start}, w={w})");
        }

        return cell;
    }

    private static string DescribePool(Basin pool)
    {
        string rim = float.IsInfinity(pool.Rim) ? "closed" : F(pool.Rim);
        string kind = pool.Enclosed ? "enclosed" : "not enclosed (just runs downhill)";
        string text = "pool: floor " + F(pool.Floor) + ", rim " + rim + ", " + pool.Cells + " cells, " + kind;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.DescribePool", LogSeconds, $"HeightField.DescribePool: returns '{text}'");
        }

        return text;
    }

    /// Floods basin after basin, following each spill, until nothing is left or the pass limit; returns what is left.
    private static float SpillLoop(IList<float> d, IList<float> h, GridSpec g, SpillJob job, int start, float volume)
    {
        bool capAtRim = job.O.RimDisappear && job.Pool.Enclosed;
        var run = new SpillRun { Left = volume, Cur = start };
        for (int pass = 0; pass < MaxSpillPasses && run.Left > Epsilon6; pass++)
        {
            if (!SpillStep(d, h, g, job, run, new KeyValuePair<int, bool>(pass, capAtRim)))
            {
                break;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.SpillLoop", LogSeconds,
                $"HeightField.SpillLoop: returns {run.Left} (passes={job.R.Passes})");
        }

        return run.Left;
    }

    /// One basin of the spill loop (`at` = pass number, capAtRim); true when the liquid runs on to the next basin.
    private static bool SpillStep(IList<float> d, IList<float> h, GridSpec g, SpillJob job, SpillRun run,
        KeyValuePair<int, bool> at)
    {
        int pass = at.Key;
        bool capAtRim = at.Value;
        FillResult r = job.R;
        Basin pool = job.Pool;
        Pass p = FloodPass(d, h, g.W, run.Cur, job.O, ref run.Left,
            new FloodStep(pass > 0, run.Outside, capAtRim && !run.Outside ? pool.Rim : float.PositiveInfinity));
        r.Passes++;
        AccountPass(r, p, pass, run.Outside, capAtRim);
        if (pass < FirstPasses)
        {
            DescribePass(job.Path, p, pass, run.Outside);
        }

        bool go = p.Spill >= 0 && CrossLip(job, run, p, at);

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.SpillStep", LogSeconds,
                $"HeightField.SpillStep: returns {go} (pass={pass}, left={run.Left}, outside={run.Outside})");
        }

        return go;
    }

    /// The flood ran over a lip at `p.Spill`: counts a rim crossing, and returns false when the rest is removed there.
    private static bool CrossLip(SpillJob job, SpillRun run, Pass p, KeyValuePair<int, bool> at)
    {
        int pass = at.Key;
        bool capAtRim = at.Value;
        FillResult r = job.R;
        Basin pool = job.Pool;
        bool external = run.Outside || pool.Inside == null || !pool.Inside[p.Spill];
        if (pass < FirstPasses)
        {
            job.Path.Append(external ? ", runs over the RIM" : ", runs over an inner lip");
        }

        bool go = true;
        if (external && !run.Outside)
        {
            r.RimCrossings++;
            if (capAtRim)
            {
                r.RimRemoved += run.Left;
                run.Left = 0f;
                go = false;
            }
            else
            {
                run.Outside = true;
            }
        }

        if (go)
        {
            run.Cur = p.Spill;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.CrossLip", LogSeconds,
                $"HeightField.CrossLip: returns {go} (pass={pass}, external={external}, left={run.Left})");
        }

        return go;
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
            RuleLog.Every("FillResult.Fill", LogSeconds,
                $"FillResult.Fill(d={d}, h={h}, w={w}, start={start}, volume={volume}, o={o})");
        }

        var r = new FillResult { Poured = volume };
        var path = new StringBuilder();
        int cur = ClampStart(w, start);
        if (h[cur] <= o.Buried)
        {
            int best = NearestUsableCell(h, w, cur, o.Buried);
            if (best < 0)
            {
                r.Unplaced = volume;
                r.Path = "no reachable cell near the landing point";
                if (RuleLog.IsOn())
                {
                    RuleLog.Every("FillResult.Fill:236", LogSeconds, $"FillResult.Fill: returns {r} (no usable cell)");
                }

                return r;
            }

            cur = best;
        }

        r.Start = cur;
        int low = Descend(d, h, w, cur, o.Buried);
        Basin pool = FindBasin(d, h, w, low, o.Buried);
        r.Pool = pool;
        path.Append(DescribePool(pool));
        float left = SpillLoop(d, h, new GridSpec(w, o.Buried), new SpillJob(r, pool, o, path), cur, volume);
        if (left > Epsilon6)
        {
            r.Unplaced += left;
            path.Append(" | ").Append(F(left)).Append(" left after ").Append(r.Passes).Append(" basins");
        }

        r.Path = path.ToString();
        if (RuleLog.IsOn())
        {
            RuleLog.Every("FillResult.Fill:356", LogSeconds,
                $"FillResult.Fill: returns {r} (passes={r.Passes}, left={left}, path={r.Path})");
        }

        return r;
    }

    /// The closest cell (within 4 cells) whose ground is above the buried threshold, or -1.
    private static int NearestUsableCell(IList<float> h, int w, int cur, float buried)
    {
        int stride = w + 1;
        int best = -1, bd = int.MaxValue, cx0 = cur % stride, cy0 = cur / stride;
        for (int dy = -StraightNeighbours; dy <= StraightNeighbours; dy++)
        {
            for (int dx = -StraightNeighbours; dx <= StraightNeighbours; dx++)
            {
                // Stryker disable once Arithmetic : the offsets are symmetric (+1 / -1 and -4..4), so a flipped sign
                // visits the same cells in another order
                int x = cx0 + dx, y = cy0 + dy;
                int i = y * stride + x;
                bool inside = x >= 1 && y >= 1 && x <= w - 1 && y <= w - 1;
                if (inside && h[i] > buried && dx * dx + dy * dy < bd)
                {
                    bd = dx * dx + dy * dy;
                    best = i;
                }
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.NearestUsableCell", LogSeconds,
                $"HeightField.NearestUsableCell: returns {best} (cur={cur}, buried={buried})");
        }

        return best;
    }

    /// Adds one flood pass to the totals: where the liquid went (retained, other basins, outside, removed, unplaced).
    private static void AccountPass(FillResult r, Pass p, int pass, bool outside, bool capAtRim)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.AccountPass", LogSeconds,
                $"HeightField.AccountPass(pass={pass}, outside={outside}, capAtRim={capAtRim}, added={p.Added})");
        }

        r.OverflowRemoved += Math.Max(0f, p.Thin);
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
        if (p.EdgeLeft > 0f && capAtRim && !outside)
        {
            r.RimRemoved += p.EdgeLeft;
        }
        else if (p.EdgeLeft > 0f)
        {
            r.ToEdge += p.EdgeLeft;
            r.EdgeCell = p.EdgeCell;
        }
        else
        {
            // nothing left the grid in this pass
        }
    }

    private static void DescribePass(StringBuilder path, Pass p, int pass, bool outside)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.DescribePass", LogSeconds,
                $"HeightField.DescribePass(pass={pass}, outside={outside}, region={p.Region})");
        }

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

    private sealed class SpillJob
    {
        internal readonly FillOptions O;
        internal readonly StringBuilder Path;
        internal readonly Basin Pool;
        internal readonly FillResult R;

        internal SpillJob(FillResult r, Basin pool, FillOptions o, StringBuilder path)
        {
            R = r;
            Pool = pool;
            O = o;
            Path = path;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SpillJob.SpillJob", LogSeconds, $"SpillJob.SpillJob(poolCells={pool.Cells})");
            }
        }
    }

    /// The running state of a spill loop: what is left, whether the liquid is outside the rim, the cell it floods next.
    private sealed class SpillRun
    {
        internal int Cur;
        internal float Left;
        internal bool Outside;
    }
}
