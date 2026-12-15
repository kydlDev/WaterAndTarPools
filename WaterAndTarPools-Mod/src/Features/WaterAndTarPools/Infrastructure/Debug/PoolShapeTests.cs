// PoolShapeTests.cs - Synthetic tests of the liquid rules (steps 8, 9, 13, 14, 15 of

using System.Collections;
using System.Collections.Generic;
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
            IEnumerator run = a[0] == "walls" ? WallsRun(a[1], res) : ShapeRunFor(a, res);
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

            ShapeCtx c = BeginShape(tank, v, label, new KeyValuePair<bool, int>(rim, strokes));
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

            Snap endPour = Sample(c.R);
            float tEnd = Time.time;
            while (Time.time < tEnd + ShapeHold && !Cancel)
            {
                Sample(c.R);
                yield return new WaitForSeconds(SampleSeconds);
            }

            res.Summary = ShapeSummary(label, c, endPour, rim);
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

    private static IEnumerator ShapeRunFor(string[] a, Result res)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.ShapeRunFor(parts={a.Length})");
        }

        PumpLiquid liquid = a[2] == "tar" ? PumpLiquid.Tar : PumpLiquid.Water;
        var shapeRunFor = ShapeRun(a[1], liquid, a[3] == "rim1", 6, res);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.ShapeRunFor: returns {shapeRunFor}");
        }

        return shapeRunFor;
    }
}
