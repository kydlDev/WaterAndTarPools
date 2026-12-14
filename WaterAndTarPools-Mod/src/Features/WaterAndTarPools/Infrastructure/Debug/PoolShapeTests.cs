// PoolShapeTests.cs - Synthetic tests of the liquid rules (steps 8, 9, 13, 14, 15 of

using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using BepInEx.Configuration;
using DrainTarPit.Drain;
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

/// <summary>
///     Synthetic tests of the liquid rules (steps 8, 9, 13, 14, 15 of
///     _agent/DrainTarPit_Water_and_Tar_First_15_Steps.md). Each test spawns a fresh pump pool, forces known heights
///     (PoolShapes), pours through the real deposit path and checks the result against numbers known by construction:
///     shape <name>
///         [water|tar] [rim0|rim1] [strokes] one shape (PoolShapes.All) with [Drain] PoolRimDisappear off / on. walls
///         <open| thick| submerged| full| real>
///             the wall pass against synthetic pieces put into standing water (real = real colliders). suite all of
///             them in a fixed order, then a PASS / FAIL table. PoolRimDisappear and PoolRunoff are set for the test
///             and put back afterwards (runoff off: the tests must
///             not spawn pools beyond the grid);
///             the walls tests also turn PoolShedFilm off (only the wall pass may change the total).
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
[SuppressMessage("Major Code Smell", "S1200:Classes should not be coupled to too many other classes",
    Justification = "Composition root of the feature; splitting would only move the same dependencies")]
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S109",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static partial class PoolShapeTests
{
    private const double Number2 = 2d;
    private const float Number0p02 = 0.02f;
    private const float Number0p01 = 0.01f;
    private const float Number6 = 6f;
    private const float Number15 = 15f;
    private const float Number12 = 12f;
    private const float Number4 = 4f;
    private const int Number42 = 4;
    private const float Number0p15 = 0.15f;
    private const float Number0p1 = 0.1f;
    private const float Number0p8 = 0.8f;
    private const float Number0p05 = 0.05f;
    private const float Number0p5 = 0.5f;

    private const float ShapeHold = 15f, WallsWatch = 6f;

    // --- helpers
    // ----------------------------------------------------------------------------------------------------------
    private static LiquidVolume _spawned;

    internal static IEnumerator ShapeTest(string shape, PumpLiquid liquid, bool rim, int strokes)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.ShapeTest(shape={shape}, liquid={liquid}, rim={rim}, strokes={strokes})");
        }

        var res = new Result();
        IEnumerator run = ShapeRun(shape, liquid, rim, strokes, res);
        while (run.MoveNext())
        {
            yield return run.Current;
        }

        Say(res.Summary);
    }

    internal static IEnumerator WallsTest(string kind)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsTest(kind={kind})");
        }

        var res = new Result();
        IEnumerator run = WallsRun(kind, res);
        while (run.MoveNext())
        {
            yield return run.Current;
        }

        Say(res.Summary);
    }

    internal static IEnumerator Suite()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.Suite: local player present={Player.m_localPlayer != null}");
        }

        var runs = new List<string>();
        Out(
            "=== SUITE (step 15): shapes for water with the rim switch off and on, tar parity, wall-correction " +
            "controls. About 9 minutes; dtp ptest stop cancels.");
        foreach (bool rim in new[] { false, true })
        {
            foreach (string s in PoolShapes.All)
            {
                runs.Add("shape " + s + " water " + (rim ? "rim1" : "rim0"));
            }
        }

        foreach (string s in new[] { "closed", "gap", "inside" })
        {
            runs.Add("shape " + s + " tar rim0");
        }

        runs.Add("shape closed tar rim1");
        foreach (string k in new[] { "open", "thick", "submerged", "full" })
        {
            runs.Add("walls " + k);
        }

        var results = new List<string>();
        int pass = 0, fail = 0;
        foreach (string spec in runs)
        {
            if (Cancel)
            {
                break;
            }

            string[] a = spec.Split(' ');
            var res = new Result();
            IEnumerator run = a[0] == "walls"
                ? WallsRun(a[1], res)
                : ShapeRun(a[1], a[2] == "tar" ? PumpLiquid.Tar : PumpLiquid.Water, a[3] == "rim1", 6, res);
            while (run.MoveNext())
            {
                yield return run.Current;
            }

            yield return new WaitForFixedUpdate();
            Out("after " + spec + ": " + TarPitTracking.PlayerLiquidLine());
            results.Add(res.Summary);
            if (res.Summary.Contains(": PASS"))
            {
                pass++;
            }
            else
            {
                fail++;
            }

            yield return new WaitForSeconds(1f);
        }

        Out("=== SUITE RESULTS: " + pass + " PASS, " + fail + " FAIL/INCOMPLETE of " + runs.Count +
            (Cancel ? " (cancelled)" : ""));
        foreach (string s in results)
        {
            Say(s);
        }
    }

    // --- one shape
    // ---------------------------------------------------------------------------------------------------------------
    internal static IEnumerator ShapeRun(string shape, PumpLiquid liquid, bool rim, int strokes, Result res)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"PoolShapeTests.ShapeRun(shape={shape}, liquid={liquid}, rim={rim}, strokes={strokes}, res={res})");
        }

        string label = "shape " + shape + " " + liquid.ToString().ToLowerInvariant() + " rim" + (rim ? "1" : "0");
        if (!PoolShapes.Known(shape))
        {
            res.Summary = label + ": FAILED - unknown shape (" + string.Join(", ", PoolShapes.All) + ")";
            yield break;
        }

        var tank = new Tank { R = 8, Floor = -1f, Top = 0f, Shape = shape };
        ConfigFile cfg = Plugin.Instance.Config;
        bool oldSave = cfg.SaveOnConfigSet,
            oRim = ModSettings.PoolRimDisappear.Value,
            oRun = ModSettings.PoolRunoff.Value;
        cfg.SaveOnConfigSet = false;
        ModSettings.PoolRimDisappear.Value = rim;
        ModSettings.PoolRunoff.Value = false;
        LiquidVolume v = null;
        try
        {
            IEnumerator spawn = SpawnSynthetic(tank, liquid, label, res);
            while (spawn.MoveNext())
            {
                yield return spawn.Current;
            }

            v = _spawned;
            if (v == null)
            {
                yield break;
            }

            Vector3 o = v.transform.position;
            float c2 = v.m_scale * v.m_scale,
                vol = DrainTarPit.ModSettings.VolumePerStroke.Value,
                cap = PoolShapes.Capacity(tank, c2),
                rimY = PoolShapes.ExpectedRim(tank);
            Out("=== " + label.ToUpperInvariant() + ": R " + tank.R + ", H " + F2(tank.Top - tank.Floor) + " m, " +
                strokes + " strokes of " + F2(vol) + " m3, capacity by construction " + F2(cap) +
                " m3 up to y " + (float.IsNaN(rimY) ? "n/a (no basin)" : F2(o.y + rimY)) + "; PoolRimDisappear=" + rim +
                " PoolRunoff=False (test); " + TarPoolDiagnostics.DescribeVolume(v));
            Out(EnvLine(o));
            Out(ConfigLine());
            var centre = new Vector3(o.x, o.y + tank.Floor, o.z);
            var r = new Obs { Label = "S", V = v, Tank = tank, T0 = Time.time };
            TarPitStats.Budget b0 = Copy(PoolDebug.BudgetFor(v));
            Sample(r);
            float next = Time.time;
            int done = 0;
            while (done < strokes && !Cancel)
            {
                if (Time.time >= next)
                {
                    TarPitDeposit.DepositLocal(v, centre, vol);
                    r.Poured += vol;
                    done++;
                    next = Time.time + DefaultPourInterval;
                }

                Sample(r);
                yield return new WaitForSeconds(SampleSeconds);
            }

            Snap endPour = Sample(r);
            float tEnd = Time.time;
            while (Time.time < tEnd + ShapeHold && !Cancel)
            {
                Sample(r);
                yield return new WaitForSeconds(SampleSeconds);
            }

            Snap fin = r.Last;
            if (fin == null || !fin.Valid || !endPour.Valid)
            {
                res.Summary = label + ": FAILED - invalid snapshot; " + TarPoolDiagnostics.DescribeVolume(v);
                Out("SHAPE RESULT " + res.Summary);
                yield break;
            }

            TarPitStats.Budget b = Diff(PoolDebug.BudgetFor(v), b0);
            float onObstacle, level;
            TankNumbers(v, tank, out onObstacle, out level);
            foreach (string l in TarPitLedger.LinesSince(v, r.T0))
            {
                Out("LEDGER " + l);
            }

            TarPitLedger.Book book = TarPitLedger.Of(v);
            float P = r.Poured, inTank = fin.TankIn, over = Mathf.Max(0f, P - cap);
            var why = new List<string>();
            bool basin = !float.IsNaN(rimY);
            if (book.Unbalanced > 0)
            {
                why.Add(book.Unbalanced + " stroke(s) did not balance");
            }

            if (basin)
            {
                float want = Mathf.Min(P, cap);
                if (Mathf.Abs(inTank - want) > Mathf.Max(Number0p5, 0.05f * cap))
                {
                    why.Add("in tank " + F2(inTank) + " m3, want " + F2(want));
                }

                if (P > cap && Mathf.Abs(level - (o.y + rimY)) > Number0p05)
                {
                    why.Add("level " + F2(level) + ", want the rim " + F2(o.y + rimY));
                }

                if (P > cap && rim && b.RimRemoved < Number0p8 * over)
                {
                    why.Add(
                        "rim switch on: only " + F2(b.RimRemoved) + " m3 removed at the rim, want about " + F2(over));
                }

                if (P > cap && rim && b.Thin > Number0p1 * over)
                {
                    why.Add("rim switch on: " + F2(b.Thin) + " m3 still ran over the rim");
                }

                if (!rim && b.RimRemoved > Number0p01)
                {
                    why.Add("rim switch off: " + F2(b.RimRemoved) + " m3 removed at the rim");
                }
            }
            else
            {
                if (inTank > Number0p15 * P)
                {
                    why.Add("no basin, yet " + F2(inTank) + " m3 stayed around the landing point");
                }

                if (b.RimRemoved > Number0p01)
                {
                    why.Add("not enclosed, yet " + F2(b.RimRemoved) + " m3 removed at a 'rim'");
                }
            }

            if (onObstacle > Number0p01)
            {
                why.Add(F2(onObstacle) + " m3 stands on the obstacle (it should flow around it)");
            }

            res.Summary = label + ": " + (why.Count == 0 ? "PASS" : "FAIL (" + string.Join("; ", why.ToArray()) + ")") +
                          " - poured " + F2(P) + ", capacity " + F2(cap) + ", in tank " + F2(inTank) +
                          " (after the pour " + F2(endPour.TankIn) + "), on the ring " + F2(fin.Ring) +
                          ", elsewhere in the grid " + F2(fin.Total - fin.TankIn - fin.Ring) + ", level " + F2(level) +
                          (basin ? " (rim " + F2(o.y + rimY) + ")" : "") + ", on the obstacle " + F2(onObstacle) +
                          "; budget: stayed " + F2(b.Stayed) + " (inner " + F2(b.Inner) + ", outside rim " +
                          F2(b.OutsideRim) +
                          "), rimRemoved " + F2(b.RimRemoved) + ", overflow thin " + F2(b.Thin) + ", edge " +
                          F2(b.Edge) + ", unplaced " + F2(b.Lost) + ", shedEdge " + F2(b.ShedEdge) + ", evap " +
                          F2(b.Evap) + "; " + TarPitLedger.Summary(v);
            Out("SHAPE RESULT " + res.Summary);
        }
        finally
        {
            ModSettings.PoolRimDisappear.Value = oRim;
            ModSettings.PoolRunoff.Value = oRun;
            cfg.SaveOnConfigSet = oldSave;
            if (v != null)
            {
                TarPoolDebug.DestroyForTest(v);
                Synth.Remove(v);
            }
        }
    }
}
