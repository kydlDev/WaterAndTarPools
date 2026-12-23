// PoolShapeTests.Part3.cs - more members of PoolShapeTests (class split: no class over 500 lines)

using System.Collections;
using System.Collections.Generic;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;
using static WaterAndTarPools.Debug.PoolObserver;
using static WaterAndTarPools.Debug.PoolSnapshot;
using static WaterAndTarPools.Debug.PoolTankTests;
using static WaterAndTarPools.Debug.PoolTestOut;
using static WaterAndTarPools.Debug.PoolTests;

namespace WaterAndTarPools.Debug;

internal static partial class PoolShapeTests
{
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

    /// Pours the strokes, then holds: `c.EndPour` = the snapshot right after the last stroke.
    private static IEnumerator ShapePour(ShapeCtx c, int strokes)
    {
        float next = Time.time;
        int done = 0;
        while (done < strokes && !Cancel)
        {
            if (Time.time >= next)
            {
                ShapeStroke(c);
                done++;
                next = Time.time + DefaultPourInterval;
            }

            Sample(c.R);
            yield return new WaitForSeconds(SampleSeconds);
        }

        c.EndPour = Sample(c.R);
        float tEnd = Time.time;
        while (Time.time < tEnd + ShapeHold && !Cancel)
        {
            Sample(c.R);
            yield return new WaitForSeconds(SampleSeconds);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.ShapePour: poured={c.R.Poured}, strokes={strokes}");
        }
    }

    private static string VerdictWord(List<string> why)
    {
        string word = why.Count == 0 ? "PASS" : "FAIL (" + string.Join("; ", why.ToArray()) + ")";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.VerdictWord: returns {word}");
        }

        return word;
    }

    private static string RimText(ShapeNumbers n)
    {
        string text = n.Basin ? " (rim " + F2(n.RimLevel) + ")" : "";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.RimText: returns '{text}'");
        }

        return text;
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
        string summary = label + ": " + VerdictWord(why) +
                         " - poured " + F2(n.P) + ", capacity " + F2(n.Cap) + ", in tank " + F2(n.InTank) +
                         " (after the pour " + F2(endPour.TankIn) + "), on the ring " + F2(fin.Ring) +
                         ", elsewhere in the grid " + F2(fin.Total - fin.TankIn - fin.Ring) + ", level " +
                         F2(n.Level) + RimText(n) + ", on the obstacle " +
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
        if (n.OnObstacle > HeightTolerance)
        {
            why.Add(F2(n.OnObstacle) + " m3 stands on the obstacle (it should flow around it)");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.ShapeWhy: returns {why.Count} reason(s)");
        }

        return why;
    }

    /// The rim switch must act as set: on = the overflow is removed at the rim, off = nothing is.
    private static List<string> RimWhy(ShapeNumbers n, bool full, float over)
    {
        var why = new List<string>();
        bool overflowing = full && n.Rim;
        if (overflowing && n.B.RimRemoved < RimShare * over)
        {
            why.Add("rim switch on: only " + F2(n.B.RimRemoved) + " m3 removed at the rim, want about " + F2(over));
        }

        if (overflowing && n.B.Thin > ThinShare * over)
        {
            why.Add("rim switch on: " + F2(n.B.Thin) + " m3 still ran over the rim");
        }

        if (!n.Rim && n.B.RimRemoved > HeightTolerance)
        {
            why.Add("rim switch off: " + F2(n.B.RimRemoved) + " m3 removed at the rim");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.RimWhy: returns {why.Count} reason(s) (full={full}, over={over})");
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
        if (Mathf.Abs(n.InTank - want) > Mathf.Max(MinVolumeTolerance, tolerance * n.Cap))
        {
            why.Add("in tank " + F2(n.InTank) + " m3, want " + F2(want));
        }

        if (full && Mathf.Abs(n.Level - n.RimLevel) > LevelTolerance)
        {
            why.Add("level " + F2(n.Level) + ", want the rim " + F2(n.RimLevel));
        }

        why.AddRange(RimWhy(n, full, over));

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
        if (n.InTank > StrayShare * n.P)
        {
            why.Add("no basin, yet " + F2(n.InTank) + " m3 stayed around the landing point");
        }

        if (n.B.RimRemoved > HeightTolerance)
        {
            why.Add("not enclosed, yet " + F2(n.B.RimRemoved) + " m3 removed at a 'rim'");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.OpenWhy: returns {why.Count} reason(s) (inTank={n.InTank})");
        }

        return why;
    }

    /// One synthetic shape under test.
    private sealed class ShapeCtx
    {
        internal TarPitStats.Budget B0;
        internal float Cap, RimY, Vol;
        internal Snap EndPour;
        internal Vector3 O, Centre;
        internal Obs R;
        internal Tank T;
        internal LiquidVolume V;
    }

    /// The numbers a shape verdict is made from (`RimLevel` = the expected rim in world y).
    private sealed class ShapeNumbers
    {
        internal TarPitStats.Budget B;
        internal bool Basin, Rim;
        internal float P, InTank, Cap, Level, OnObstacle, RimLevel;
    }
}
