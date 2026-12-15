// HeightField.Part2.cs - more members of HeightField (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using System.Globalization;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

internal static partial class HeightField
{
    private const double InGridEvery = 2d;

    /// True when the cell (x, y) lies inside a grid of w + 1 cells per side.
    internal static bool InGrid(int x, int y, int w)
    {
        bool inside = x >= 0 && y >= 0 && x <= w && y <= w;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.InGrid", InGridEvery,
                $"HeightField.InGrid: returns {inside} (x={x}, y={y}, w={w})");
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
        bool isSpill = step.IsSpill, dropThin = step.DropThin;
        float levelCap = step.LevelCap;
        var p = new Pass { Spill = -1, EdgeCell = -1 };
        int stride = w + 1, n = stride * stride;
        int cur = Descend(d, h, w, start, buried);
        var st = new FloodState(d, h, w, buried, new bool[n], new bool[n]) { Rem = remaining };
        st.Region.Add(cur);
        st.InRegion[cur] = true;
        AddNeighbours(st, cur);
        st.Level = h[cur] + d[cur];
        RunFlood(st, ref p, levelCap, o.Overflow);
        SettleEnd(st, ref p, levelCap);
        p.Level = st.Level;
        p.Region = st.Region.Count;
        // A thin film outside the rim is not tracked (W-3) - but only a film that comes to REST here. Liquid that is
        // still on its way (it reached the grid border or spills on over a further lip) is a stream, however thin it
        // lies where it starts: it goes on to the edge (next pool / runoff) or the next basin. Before 2026-10-20 the
        // whole rest of a stroke was dropped here as soon as the first cell outside the rim was thin (in game: 100 of
        // 100 m3 'ran over the rim (thin, not tracked)' at a full pool on a slope).
        bool thinSpill = isSpill && dropThin && !st.Edge;
        Conclude(st, ref p, ref remaining, thinSpill && p.Spill < 0 && st.Level - h[cur] < MinSpillDepth, maxDepth);
        if (RuleLog.IsOn())
        {
            RuleLog.Every("Pass.FloodPass:done", Number22, $"Pass.FloodPass: returns {p} (remaining={remaining})");
        }

        return p;
    }

    private static void RunFlood(FloodState st, ref Pass p, float levelCap, bool overflow)
    {
        int steps = 0;
        while (st.Rem > Epsilon7 && (st.Frontier.Count > 0 || st.EdgeF >= 0) &&
               FloodStepOnce(st, ref p, levelCap, overflow))
        {
            steps++;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("Pass.RunFlood", Number22, $"Pass.RunFlood: steps={steps}, rem={st.Rem}, level={st.Level}");
        }
    }

    /// Ends a flood pass: a thin film outside the rim is dropped (`thin`), else the depths are written.
    private static void Conclude(FloodState st, ref Pass p, ref float remaining, bool thin, float maxDepth)
    {
        if (thin)
        {
            // Nothing else of this pass counts, so nothing is counted twice.
            p.Thin = remaining;
            p.EdgeLeft = 0f;
            p.EdgeCell = -1;
            p.Capped = 0f;
            p.Spill = -1;
            remaining = 0f;
        }
        else
        {
            WriteDepths(st, ref p, remaining, maxDepth);
            remaining = st.Rem;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("Pass.Conclude", Number22, $"Pass.Conclude: thin={thin}, remaining={remaining}");
        }
    }

    /// The working state of one flood pass: the region of cells under the level and the frontier around it.
    private sealed class FloodState
    {
        internal readonly IList<float> D, H;
        internal readonly int W, Stride;
        internal readonly float Buried;
        internal readonly bool[] InRegion, InFrontier;
        internal readonly List<int> Region = new(), Frontier = new();
        internal float Level, Rem, EdgeFs = float.MaxValue, PartialAmt;
        internal int EdgeF = -1, Partial = -1;
        internal bool Edge, Capped;

        internal FloodState(IList<float> d, IList<float> h, int w, float buried, bool[] inRegion, bool[] inFrontier)
        {
            D = d;
            H = h;
            W = w;
            Stride = w + 1;
            Buried = buried;
            InRegion = inRegion;
            InFrontier = inFrontier;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("FloodState.FloodState", Number22, $"FloodState.FloodState(w={w}, buried={buried})");
            }
        }
    }

    private static readonly int[] FloodOx = { 1, -1, 0, 0 }, FloodOy = { 0, 0, 1, -1 };

    private static void AddNeighbours(FloodState st, int c)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.AddNeighbours", Number22, $"HeightField.AddNeighbours(c={c})");
        }

        int cx = c % st.Stride, cy = c / st.Stride;
        for (int k = 0; k < Number4; k++)
        {
            // Stryker disable once Arithmetic : the offsets are symmetric (+1 / -1 and -4..4), so a flipped sign
            // visits the same cells in another order
            int x = cx + FloodOx[k], y = cy + FloodOy[k];
            int i = y * st.Stride + x;
            if (InGrid(x, y, st.W) && !st.InRegion[i] && !st.InFrontier[i] && st.H[i] > st.Buried)
            {
                st.InFrontier[i] = true;
                st.Frontier.Add(i);
            }
        }
    }

    /// Index (in the frontier list) of the cell with the lowest surface, and that surface.
    private static int LowestFrontier(FloodState st, out float surface)
    {
        int fk = -1;
        float fs = float.MaxValue;
        for (int k = 0; k < st.Frontier.Count; k++)
        {
            int f0 = st.Frontier[k];
            float s = st.H[f0] + st.D[f0];
            if (s < fs)
            {
                fs = s;
                fk = k;
            }
        }

        surface = fs;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.LowestFrontier", Number22,
                $"HeightField.LowestFrontier: returns {fk} (surface={fs}, frontier={st.Frontier.Count})");
        }

        return fk;
    }

    /// One step of the priority flood: raises the level to the lowest frontier cell and takes that cell in. false =
    /// this pass is over (liquid used up, level cap or grid edge reached, spill over a lip, partial cell).
    private static bool FloodStepOnce(FloodState st, ref Pass p, float levelCap, bool overflow)
    {
        float cap = st.EdgeF >= 0 ? st.EdgeFs + MinSpillDepth : float.MaxValue;
        int fk = LowestFrontier(st, out float fs);
        float target = Math.Min(Math.Min(fs, cap), levelCap);
        float need = st.Region.Count * Math.Max(0f, target - st.Level);
        bool go = false;
        if (st.Rem < need)
        {
            st.Level += st.Rem / st.Region.Count;
            st.Rem = 0f;
        }
        else
        {
            st.Rem -= need;
            st.Level = Math.Max(st.Level, target);
            if (levelCap <= fs && levelCap <= cap)
            {
                st.Capped = true;
            }
            else if (cap <= fs)
            {
                st.Edge = true;
            }
            else
            {
                go = TakeFrontierCell(st, ref p, fk, fs, overflow);
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.FloodStepOnce", Number22,
                $"HeightField.FloodStepOnce: returns {go} (level={st.Level}, rem={st.Rem}, need={need}, cap={cap})");
        }

        return go;
    }

    /// Takes the lowest frontier cell into the region (or notes it as the border / a lip / the partial cell).
    private static bool TakeFrontierCell(FloodState st, ref Pass p, int fk, float fs, bool overflow)
    {
        int f = st.Frontier[fk];
        st.Frontier[fk] = st.Frontier[st.Frontier.Count - 1];
        st.Frontier.RemoveAt(st.Frontier.Count - 1);
        bool go = true;
        if (IsBorder(f % st.Stride, f / st.Stride, st.W))
        {
            if (fs < st.EdgeFs)
            {
                st.EdgeFs = fs;
                st.EdgeF = f;
            }
        }
        else
        {
            float join = Math.Max(0f, st.Level - fs);
            if (overflow && join > SpillJoin)
            {
                p.Spill = f;
                go = false;
            }
            else if (join > st.Rem)
            {
                st.Partial = f;
                st.PartialAmt = st.Rem;
                st.Rem = 0f;
                go = false;
            }
            else
            {
                st.Rem -= join;
                st.Region.Add(f);
                st.InRegion[f] = true;
                AddNeighbours(st, f);
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.TakeFrontierCell", Number22,
                $"HeightField.TakeFrontierCell: returns {go} (cell={f}, surface={fs}, spill={p.Spill})");
        }

        return go;
    }

    /// What is left when the loop ends: the grid edge, the level cap, or a closed basin whose level just rises.
    private static void SettleEnd(FloodState st, ref Pass p, float levelCap)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.SettleEnd", Number22,
                $"HeightField.SettleEnd(edge={st.Edge}, capped={st.Capped}, rem={st.Rem}, levelCap={levelCap})");
        }

        if (st.Edge)
        {
            if (st.EdgeF >= 0 && st.Rem > Epsilon7)
            {
                p.EdgeCell = st.EdgeF;
                p.EdgeLeft = st.Rem;
            }

            st.Rem = 0f;
        }
        else if (st.Capped)
        {
            p.Capped = st.Rem;
            st.Rem = 0f;
        }
        else if (st.Rem > Epsilon7 && p.Spill < 0)
        {
            // closed basin (nothing left on the frontier, no way out): the level just rises - unless it is capped at
            // the rim
            float up = st.Rem / st.Region.Count;
            if (st.Level + up > levelCap)
            {
                float fit = Math.Max(0f, levelCap - st.Level) * st.Region.Count;
                p.Capped = st.Rem - fit;
                st.Level = levelCap;
            }
            else
            {
                st.Level += up;
            }

            st.Rem = 0f;
        }
        else
        {
            // nothing else to do for this case
        }
    }

    /// Writes the new depths of the region (clipped at twice the maximum depth) and the partial cell.
    private static void WriteDepths(FloodState st, ref Pass p, float remaining, float maxDepth)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.WriteDepths", Number22,
                $"HeightField.WriteDepths(region={st.Region.Count}, level={st.Level}, remaining={remaining})");
        }

        float consumed = remaining - st.Rem, added = 0f, clipped = 0f;
        foreach (int i in st.Region)
        {
            float want = st.Level - st.H[i], nd = Math.Min(want, maxDepth * 2f);
            if (want > nd && want > st.D[i])
            {
                clipped += want - Math.Max(nd, st.D[i]);
            }

            if (nd > st.D[i])
            {
                added += nd - st.D[i];
                st.D[i] = nd;
            }
        }

        if (st.Partial >= 0 && st.PartialAmt > 0f)
        {
            st.D[st.Partial] += st.PartialAmt;
            added += st.PartialAmt;
        }

        p.Added = added;
        p.Clipped = clipped;
        p.Numeric = consumed - p.EdgeLeft - p.Capped - added - clipped;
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
        var t = new RaiseTarget(r, isWall, walls, push);
        foreach (KeyValuePair<int, float> kv in raise)
        {
            RaiseOne(h, d, kv.Key, kv.Value, prevTop, t, n);
        }

        int[] target = null;
        foreach (KeyValuePair<int, float> kv in push)
        {
            DisplaceOne(d, w, kv.Key, kv.Value, lastMoved, t, ref target);
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("RaiseResult.RaiseCells", Number22,
                $"RaiseResult.RaiseCells: returns {r} (raised={r.Raised}, displaced cells={r.DisplacedCells})");
        }

        return r;
    }

    private sealed class RaiseTarget
    {
        internal readonly RaiseResult R;
        internal readonly bool[] IsWall;
        internal readonly List<int> Walls;
        internal readonly List<KeyValuePair<int, float>> Push;

        internal RaiseTarget(RaiseResult r, bool[] isWall, List<int> walls, List<KeyValuePair<int, float>> push)
        {
            R = r;
            IsWall = isWall;
            Walls = walls;
            Push = push;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("RaiseTarget.RaiseTarget", Number22, $"RaiseTarget.RaiseTarget(walls={walls.Count})");
            }
        }
    }

    /// Raises cell i to `top`: it becomes a wall; the liquid below `top` is queued to be pushed away, the part above
    /// stays (a submerged piece).
    private static void RaiseOne(IList<float> h, IList<float> d, int i, float top, IDictionary<int, float> prevTop,
        RaiseTarget t, int n)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.RaiseOne", Number22, $"HeightField.RaiseOne(i={i}, top={top}, n={n})");
        }

        if (i >= 0 && i < n && top > h[i] + WallMinRise)
        {
            float baseH = BaseHeight(h[i], prevTop, i);
            h[i] = top;
            t.R.Raised++;
            t.IsWall[i] = true;
            t.Walls.Add(i);
            if (d[i] > 0f)
            {
                PushAway(d, i, new KeyValuePair<float, float>(baseH, top), t);
            }
        }
    }

    /// The ground height the liquid of cell i stood on: the top of a piece raised there at the last pass, if higher.
    private static float BaseHeight(float ground, IDictionary<int, float> prevTop, int i)
    {
        float baseH = ground,
            pt = 0f; // assigned up front: a chained out-variable breaks Stryker's mutants (Safe Mode)
        if (prevTop != null && prevTop.TryGetValue(i, out pt) && pt > baseH)
        {
            baseH = pt;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.BaseHeight", Number22, $"HeightField.BaseHeight: returns {baseH} (i={i})");
        }

        return baseH;
    }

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
            RuleLog.Every("HeightField.PushAway", Number22, $"HeightField.PushAway: cell {i} stay={stay}, move={move}");
        }
    }

    /// Moves the displaced liquid `amt` of wall cell i to its open 4-neighbours, or to the nearest open cell.
    private static void DisplaceOne(IList<float> d, int w, int i, float amt, ICollection<int> lastMoved,
        RaiseTarget t, ref int[] target)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.DisplaceOne", Number22, $"HeightField.DisplaceOne(i={i}, amt={amt}, w={w})");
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
        for (int k = 0; k < Number4; k++)
        {
            int x = cx + FloodOx[k], y = cy + FloodOy[k];
            if (InGrid(x, y, w) && !isWall[y * stride + x])
            {
                free++;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.OpenNeighbours", Number22, $"HeightField.OpenNeighbours: returns {free} (i={i})");
        }

        return free;
    }

    /// Adds `at.Value` to every open 4-neighbour of cell `at.Key`.
    private static void ShareToNeighbours(IList<float> d, bool[] isWall, int w, KeyValuePair<int, float> at)
    {
        int stride = w + 1, cx = at.Key % stride, cy = at.Key / stride;
        for (int k = 0; k < Number4; k++)
        {
            int x = cx + FloodOx[k], y = cy + FloodOy[k];
            if (InGrid(x, y, w) && !isWall[y * stride + x])
            {
                d[y * stride + x] += at.Value;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("HeightField.ShareToNeighbours", Number22,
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
            RuleLog.Every("HeightField.PlaceFar", Number22, $"HeightField.PlaceFar: cell {i} amt={amt}, to={to}");
        }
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
