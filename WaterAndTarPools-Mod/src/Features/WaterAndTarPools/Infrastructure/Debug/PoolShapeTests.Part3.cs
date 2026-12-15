// PoolShapeTests.Part3.cs - more members of PoolShapeTests (class split: no class over 500 lines)

using System.Collections.Generic;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;
using static WaterAndTarPools.Debug.PoolObserver;
using static WaterAndTarPools.Debug.PoolSnapshot;
using static WaterAndTarPools.Debug.PoolTankTests;
using static WaterAndTarPools.Debug.PoolTestOut;

namespace WaterAndTarPools.Debug;

internal static partial class PoolShapeTests
{
    /// One synthetic shape under test.
    private sealed class ShapeCtx
    {
        internal Tank T;
        internal LiquidVolume V;
        internal Vector3 O, Centre;
        internal float Cap, RimY, Vol;
        internal Obs R;
        internal TarPitStats.Budget B0;
    }

    /// The numbers a shape verdict is made from (`RimLevel` = the expected rim in world y).
    private sealed class ShapeNumbers
    {
        internal float P, InTank, Cap, Level, OnObstacle, RimLevel;
        internal bool Basin, Rim;
        internal TarPitStats.Budget B;
    }

    /// Writes the header of a shape test and starts the observer. `opts` = (rim switch, strokes).
    private static ShapeCtx BeginShape(Tank tank, LiquidVolume v, string label, KeyValuePair<bool, int> opts)
    {
        Vector3 o = v.transform.position;
        float c2 = v.m_scale * v.m_scale;
        var c = new ShapeCtx
        {
            T = tank,
            V = v,
            O = o,
            Centre = new Vector3(o.x, o.y + tank.Floor, o.z),
            Cap = PoolShapes.Capacity(tank, c2),
            RimY = PoolShapes.ExpectedRim(tank),
            Vol = DrainTarPit.ModSettings.VolumePerStroke.Value,
            R = new Obs { Label = "S", V = v, Tank = tank, T0 = Time.time },
            B0 = Copy(PoolDebug.BudgetFor(v))
        };
        Out("=== " + label.ToUpperInvariant() + ": R " + tank.R + ", H " + F2(tank.Top - tank.Floor) + " m, " +
            opts.Value + " strokes of " + F2(c.Vol) + " m3, capacity by construction " + F2(c.Cap) +
            " m3 up to y " + (float.IsNaN(c.RimY) ? "n/a (no basin)" : F2(o.y + c.RimY)) + "; PoolRimDisappear=" +
            opts.Key + " PoolRunoff=False (test); " + TarPoolDiagnostics.DescribeVolume(v));
        Out(EnvLine(o));
        Out(ConfigLine());
        Sample(c.R);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.BeginShape: label={label}, cap={c.Cap}, rimY={c.RimY}");
        }

        return c;
    }

    private static void ShapeStroke(ShapeCtx c)
    {
        TarPitDeposit.DepositLocal(c.V, c.Centre, c.Vol);
        c.R.Poured += c.Vol;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.ShapeStroke: poured={c.R.Poured}, volume={c.Vol}");
        }
    }

    /// The one-line result of a shape run (the FAILED text when a snapshot was invalid).
    private static string ShapeSummary(string label, ShapeCtx c, Snap endPour, bool rim)
    {
        Snap fin = c.R.Last;
        string summary;
        if (fin == null || !fin.Valid || !endPour.Valid)
        {
            summary = label + ": FAILED - invalid snapshot; " + TarPoolDiagnostics.DescribeVolume(c.V);
        }
        else
        {
            summary = ShapeVerdict(label, c, new KeyValuePair<Snap, Snap>(endPour, fin), rim);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.ShapeSummary: returns {summary}");
        }

        return summary;
    }

    private static string ShapeVerdict(string label, ShapeCtx c, KeyValuePair<Snap, Snap> snaps, bool rim)
    {
        Snap endPour = snaps.Key, fin = snaps.Value;
        LiquidVolume v = c.V;
        var n = new ShapeNumbers
        {
            B = Diff(PoolDebug.BudgetFor(v), c.B0),
            P = c.R.Poured,
            InTank = fin.TankIn,
            Cap = c.Cap,
            Basin = !float.IsNaN(c.RimY),
            RimLevel = c.O.y + c.RimY,
            Rim = rim
        };
        TankNumbers(v, c.T, out n.OnObstacle, out n.Level);
        foreach (string l in TarPitLedger.LinesSince(v, c.R.T0))
        {
            Out("LEDGER " + l);
        }

        List<string> why = ShapeWhy(n, TarPitLedger.Of(v));
        string summary = label + ": " + (why.Count == 0 ? "PASS" : "FAIL (" + string.Join("; ", why.ToArray()) + ")") +
                         " - poured " + F2(n.P) + ", capacity " + F2(n.Cap) + ", in tank " + F2(n.InTank) +
                         " (after the pour " + F2(endPour.TankIn) + "), on the ring " + F2(fin.Ring) +
                         ", elsewhere in the grid " + F2(fin.Total - fin.TankIn - fin.Ring) + ", level " +
                         F2(n.Level) + (n.Basin ? " (rim " + F2(n.RimLevel) + ")" : "") + ", on the obstacle " +
                         F2(n.OnObstacle) + BudgetLine(n.B) + "; " + TarPitLedger.Summary(v);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.ShapeVerdict: returns {summary}");
        }

        return summary;
    }

    private static string BudgetLine(TarPitStats.Budget b)
    {
        string line = "; budget: stayed " + F2(b.Stayed) + " (inner " + F2(b.Inner) + ", outside rim " +
                      F2(b.OutsideRim) + "), rimRemoved " + F2(b.RimRemoved) + ", overflow thin " + F2(b.Thin) +
                      ", edge " + F2(b.Edge) + ", unplaced " + F2(b.Lost) + ", shedEdge " + F2(b.ShedEdge) +
                      ", evap " + F2(b.Evap);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.BudgetLine: returns {line}");
        }

        return line;
    }

    /// Why the run failed: an empty list = PASS.
    private static List<string> ShapeWhy(ShapeNumbers n, TarPitLedger.Book book)
    {
        var why = new List<string>();
        if (book.Unbalanced > 0)
        {
            why.Add(book.Unbalanced + " stroke(s) did not balance");
        }

        why.AddRange(n.Basin ? BasinWhy(n) : OpenWhy(n));
        if (n.OnObstacle > Number0p01)
        {
            why.Add(F2(n.OnObstacle) + " m3 stands on the obstacle (it should flow around it)");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.ShapeWhy: returns {why.Count} reason(s)");
        }

        return why;
    }

    /// An enclosed shape: it must fill to its capacity and its rim, and the rim switch must act as set.
    private static List<string> BasinWhy(ShapeNumbers n)
    {
        var why = new List<string>();
        const float tolerance = 0.05f;
        float want = Mathf.Min(n.P, n.Cap), over = Mathf.Max(0f, n.P - n.Cap);
        bool full = n.P > n.Cap;
        if (Mathf.Abs(n.InTank - want) > Mathf.Max(Number0p5, tolerance * n.Cap))
        {
            why.Add("in tank " + F2(n.InTank) + " m3, want " + F2(want));
        }

        if (full && Mathf.Abs(n.Level - n.RimLevel) > Number0p05)
        {
            why.Add("level " + F2(n.Level) + ", want the rim " + F2(n.RimLevel));
        }

        if (full && n.Rim && n.B.RimRemoved < Number0p8 * over)
        {
            why.Add("rim switch on: only " + F2(n.B.RimRemoved) + " m3 removed at the rim, want about " + F2(over));
        }

        if (full && n.Rim && n.B.Thin > Number0p1 * over)
        {
            why.Add("rim switch on: " + F2(n.B.Thin) + " m3 still ran over the rim");
        }

        if (!n.Rim && n.B.RimRemoved > Number0p01)
        {
            why.Add("rim switch off: " + F2(n.B.RimRemoved) + " m3 removed at the rim");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.BasinWhy: returns {why.Count} reason(s) (want={want}, over={over})");
        }

        return why;
    }

    /// A shape with no basin: nothing may stay around the landing point and nothing may be removed at a rim.
    private static List<string> OpenWhy(ShapeNumbers n)
    {
        var why = new List<string>();
        if (n.InTank > Number0p15 * n.P)
        {
            why.Add("no basin, yet " + F2(n.InTank) + " m3 stayed around the landing point");
        }

        if (n.B.RimRemoved > Number0p01)
        {
            why.Add("not enclosed, yet " + F2(n.B.RimRemoved) + " m3 removed at a 'rim'");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.OpenWhy: returns {why.Count} reason(s) (inTank={n.InTank})");
        }

        return why;
    }

    /// True when every height of the pool is the tank's synthetic one.
    private static bool SyntheticApplied(LiquidVolume v, Tank tank)
    {
        int w = v.m_width, stride = w + 1, n = stride * stride, c = w / 2;
        bool ok;
        using (PoolDebug.Lock(v))
        {
            List<float> h = PoolDebug.HeightList(v);
            ok = h != null && h.Count >= n;
            for (int i = 0; ok && i < n; i++)
            {
                ok = !(Mathf.Abs(h[i] - PoolShapes.Height(tank, i % stride - c, i / stride - c)) > Number0p01);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.SyntheticApplied: returns {ok} (pool={v}, cells={n})");
        }

        return ok;
    }

    private static bool WallsKindKnown(string kind)
    {
        bool known = kind == "open" || kind == "thick" || kind == "submerged" || kind == "full" || kind == "real";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsKindKnown: returns {known} (kind={kind})");
        }

        return known;
    }

    /// One walls test: the tank, the pool, the synthetic piece and the numbers taken before it is put in.
    private sealed class WallsCtx
    {
        internal string Kind;
        internal Tank T;
        internal LiquidVolume V;
        internal Dictionary<int, float> Block;
        internal float Before, FirstPushed;
        internal double Wall0;
        internal TarPitStats.Budget B0;
    }

    /// Writes the header and injects four strokes evenly (about 0.87 m deep).
    private static WallsCtx WallsStart(string kind, Tank tank, LiquidVolume v)
    {
        string label = "walls " + kind;
        Out("=== " + label.ToUpperInvariant() + ": closed tank R " + tank.R +
            ", walls 2 m, 4 strokes injected evenly (about 0.87 m deep), then a synthetic piece is put into the " +
            "water; " + TarPoolDiagnostics.DescribeVolume(v));
        Out(EnvLine(v.transform.position));
        Out(ConfigLine());
        TarPitLedger.Of(v).LastDeposit = Time.time; // book the wall passes of this pool
        for (int k = 0; k < Number42; k++)
        {
            Inject(v, tank, DrainTarPit.ModSettings.VolumePerStroke.Value);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsStart: kind={kind}, pool={v}");
        }

        return new WallsCtx { Kind = kind, T = tank, V = v };
    }

    /// Takes the numbers before the piece and puts the piece into the water (the tank's `Block`).
    private static void WallsPlace(WallsCtx w)
    {
        LiquidVolume v = w.V;
        int cells = (v.m_width + 1) * (v.m_width + 1);
        w.Before = TarPits.TotalVolume(v);
        w.B0 = Copy(PoolDebug.BudgetFor(v));
        w.Wall0 = TarPitLedger.StageDelta(v, "wall");
        float top = TopFor(w.Kind, w.T.Floor, w.T.Top);
        w.Block = WallsBlock(w.Kind, v.m_width, cells, top);
        w.T.Block = w.Block;
        Out("piece: " +
            (w.Kind == "real"
                ? "none (real colliders around the tank are walls)"
                : w.Block.Count + " cells, top " + F2(v.transform.position.y + top)) + "; total before " +
            F(w.Before) + " m3");
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsPlace: kind={w.Kind}, block={w.Block.Count}, before={w.Before}");
        }
    }

    /// The synthetic piece: every cell for `full`, a square (1 or 4 cells from the centre) otherwise, none for `real`.
    private static Dictionary<int, float> WallsBlock(string kind, int width, int cells, float top)
    {
        int stride = width + 1, c = width / 2, half = kind == "open" ? 1 : 4;
        var block = new Dictionary<int, float>();
        if (kind == "full")
        {
            for (int i = 0; i < cells; i++)
            {
                block[i] = top;
            }
        }
        else if (kind != "real")
        {
            for (int y = c - half; y <= c + half; y++)
            {
                for (int x = c - half; x <= c + half; x++)
                {
                    block[y * stride + x] = top;
                }
            }
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsBlock: returns {block.Count} cells (kind={kind}, top={top})");
        }

        return block;
    }

    /// The water standing on the piece's cells, in m3.
    private static float OnBlock(WallsCtx w)
    {
        LiquidVolume v = w.V;
        int cells = (v.m_width + 1) * (v.m_width + 1);
        float onBlock = 0f;
        using (PoolDebug.Lock(v))
        {
            List<float> d = PoolDebug.DepthList(v);
            foreach (KeyValuePair<int, float> kv in w.Block)
            {
                if (kv.Key < cells)
                {
                    onBlock += d[kv.Key];
                }
            }
        }

        onBlock *= v.m_scale * v.m_scale;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.OnBlock: returns {onBlock} (pool={v})");
        }

        return onBlock;
    }

    private static string WallsSummary(WallsCtx w, float t0)
    {
        LiquidVolume v = w.V;
        string label = "walls " + w.Kind;
        float after = TarPits.TotalVolume(v);
        TarPitStats.Budget b = Diff(PoolDebug.BudgetFor(v), w.B0);
        float later = b.WallPushed - w.FirstPushed, onBlock = OnBlock(w);
        foreach (string l in TarPitLedger.LinesSince(v, t0))
        {
            Out("LEDGER " + l);
        }

        float wallDelta = (float)(TarPitLedger.StageDelta(v, "wall") - w.Wall0);
        List<string> why = WallsWhy(w, b, new KeyValuePair<float, float>(wallDelta, after),
            new KeyValuePair<float, float>(later, onBlock));
        string summary = label + ": " + (why.Count == 0 ? "PASS" : "FAIL (" + string.Join("; ", why.ToArray()) + ")") +
                         " - total " + F(w.Before) + " -> " + F(after) + " m3 (wall pass " + F(wallDelta) +
                         (w.Kind == "full" ? "; the rest is the game's drift of a film with no basin, info only" : "") +
                         "), displaced at the first pass " + F2(w.FirstPushed) +
                         ", later " + F2(later) + ", repeat " + F2(b.WallRepeat) + ", no open cell (stayed) " +
                         F2(b.WallLost) + ", standing on the piece " + F2(onBlock) + ", wall passes " + b.WallPasses;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsSummary: returns {summary}");
        }

        return summary;
    }

    /// Why a walls run failed (empty = PASS). `a` = (wall pass delta, total after), `m` = (moved later, on the piece).
    private static List<string> WallsWhy(WallsCtx w, TarPitStats.Budget b, KeyValuePair<float, float> a,
        KeyValuePair<float, float> m)
    {
        string kind = w.Kind;
        var why = new List<string>();
        if (Mathf.Abs(a.Key) > Number0p02)
        {
            why.Add("the wall pass changed the total by " + F(a.Key) + " m3");
        }

        // full: the whole grid is a piece and a 4 cm film lies on it - no basin anywhere. The game's own simulation
        // of that film drifts after the pass (T-17R: -0.21 m3 in 6 s, the only DRIFT in a log with a 60 s real-pool
        // hold and 20 enclosed runs), so only the wall pass is judged (user, D-026).
        if (kind != "full" && Mathf.Abs(a.Value - w.Before) > Number0p02)
        {
            why.Add("total changed " + F(a.Value - w.Before) + " m3");
        }

        if (m.Key > Number0p02)
        {
            why.Add(F2(m.Key) + " m3 moved again after the first pass (should settle)");
        }

        if (b.WallRepeat > Number0p02)
        {
            why.Add(F2(b.WallRepeat) + " m3 moved again from the same cells");
        }

        if (kind == "full" && b.WallLost <= 0f)
        {
            why.Add("no open cell anywhere, yet nothing was reported as staying");
        }

        if (kind == "submerged" && m.Value <= Number0p01)
        {
            why.Add("the water above the submerged piece was pushed away");
        }

        if ((kind == "open" || kind == "thick") && w.FirstPushed <= Number0p01)
        {
            why.Add("the piece displaced nothing");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsWhy: returns {why.Count} reason(s) (kind={kind})");
        }

        return why;
    }
}
