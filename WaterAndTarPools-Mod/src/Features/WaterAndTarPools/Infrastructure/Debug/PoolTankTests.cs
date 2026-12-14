// PoolTankTests.cs - members

using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using BepInEx.Configuration;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;
using static WaterAndTarPools.Debug.PoolObserver;
using static WaterAndTarPools.Debug.PoolSnapshot;
using static WaterAndTarPools.Debug.PoolTestOut;
using static WaterAndTarPools.Debug.PoolTests;

namespace WaterAndTarPools.Debug;

/// The synthetic tank tests (tank, matrix): a fresh pool whose heights are forced to a closed tank, so the geometry is
/// known exactly (PoolTests).
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell",
    "S3218:Inner class members should not shadow outer class \"static\" or type members",
    Justification = "Nested type field deliberately mirrors the outer name")]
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
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class PoolTankTests
{
    private const float Number1002 = 100f;
    private const float Number0p012 = 0.01f;
    private const int Number3 = 3;

    private const float Epsilon0p001 = 0.001f;
    private const float Number0p01 = 0.01f;
    private const float Number100 = 100f;
    private const float Number6 = 6f;
    private const float Number15 = 15f;
    private const int Number2 = 2;
    private const float Number10 = 10f;
    private const int Number30 = 30;
    private const float Number12 = 12f;
    private const float Number0p5 = 0.5f;
    private const double Number22 = 2d;

    private const float HoldAfterPour = 25f; // tank test: watch time after the last stroke
    internal static readonly Dictionary<LiquidVolume, Tank> Synth = new();

    internal static bool IsSynthetic(LiquidVolume v, out bool realWalls)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Tank.IsSynthetic", Number22, $"Tank.IsSynthetic(v={v})");
        }

        Tank t;
        realWalls = false;
        if (Synth.Count == 0 || v == null || !Synth.TryGetValue(v, out t))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Tank.IsSynthetic:41", Number22,
                    $"Tank.IsSynthetic: returns false (line 41) - inputs (v={v})");
            }

            return false;
        }

        realWalls = t.RealWalls;
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Tank.IsSynthetic:43", Number22,
                    $"Tank.IsSynthetic: returns true (line 43) - inputs (v={v})");
            }

            return true;
        }
    }

    /// Called from the UpdateHeights postfix (TarPitHooks.Patch_UpdateHeights) with the pool's lock held: forces the
    /// heights of a test pool to the tank.
    internal static void ApplySynthetic(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Tank.ApplySynthetic", Number22, $"Tank.ApplySynthetic(v={v})");
        }

        Tank t;
        if (Synth.Count == 0 || !Synth.TryGetValue(v, out t))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Tank.ApplySynthetic:52", Number22,
                    $"Tank.ApplySynthetic: returns (line 52) - inputs (v={v})");
            }

            return;
        }

        List<float> h = PoolDebug.HeightList(v);
        int w = v.m_width, stride = w + 1, n = stride * stride, c = w / 2;
        if (h == null || h.Count < n)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Tank.ApplySynthetic:55", Number22,
                    $"Tank.ApplySynthetic: returns (line 55) - inputs (v={v})");
            }

            return;
        }

        using (PoolDebug.Lock(v))
        {
            for (int i = 0; i < n; i++)
            {
                h[i] = PoolShapes.Height(t, i % stride - c, i / stride - c);
            }

            PoolDebug.MarkChanged(v);
            if (t.Block != null && t.Block.Count > 0)
            {
                TarPitWalls.ApplyWallCells(v, t.Block);
            }
        }
    }

    internal static IEnumerator Matrix()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.Matrix: local player present={Player.m_localPlayer != null}");
        }

        Variant[] variants = new[]
        {
            new Variant { Name = "A-default-flood" },
            new Variant { Name = "B-default-inject", Inject = true },
            new Variant { Name = "C-noshed-flood", Shed = false },
            new Variant { Name = "D-noshed-noboost-flood", Shed = false, Boost = 1f },
            new Variant
            {
                Name = "E-noshed-noboost-slowflow-inject",
                Shed = false,
                Boost = 1f,
                Flow = 1f,
                Inject = true
            },
            new Variant { Name = "F-noshed-nooverflow-norunoff-flood", Shed = false, Overflow = false, Runoff = false }
        };
        Out("=== MATRIX of " + variants.Length +
            " tank tests (R 10, walls 6 m, 8 strokes). Settings are put back afterwards.");
        var results = new List<string>();
        ConfigFile cfg = Plugin.Instance.Config;
        bool oldSave = cfg.SaveOnConfigSet;
        float oShed = ModSettings.PoolShedFilm.Value ? 1f : 0f,
            oBoost = DrainTarPit.ModSettings.PitFlowBoost.Value,
            oFlow = ModSettings.WaterFlow.Value;
        bool oOver = ModSettings.PoolOverflow.Value, oRun = ModSettings.PoolRunoff.Value;
        cfg.SaveOnConfigSet = false;
        try
        {
            foreach (Variant vr in variants)
            {
                if (Cancel)
                {
                    break;
                }

                if (vr.Shed.HasValue)
                {
                    ModSettings.PoolShedFilm.Value = vr.Shed.Value;
                }

                if (vr.Boost.HasValue)
                {
                    DrainTarPit.ModSettings.PitFlowBoost.Value = vr.Boost.Value;
                }

                if (vr.Flow.HasValue)
                {
                    ModSettings.WaterFlow.Value = vr.Flow.Value;
                }

                if (vr.Overflow.HasValue)
                {
                    ModSettings.PoolOverflow.Value = vr.Overflow.Value;
                }

                if (vr.Runoff.HasValue)
                {
                    ModSettings.PoolRunoff.Value = vr.Runoff.Value;
                }

                var res = new Result();
                IEnumerator run = TankRun(vr.Name, 10, 6f, 8, vr.Inject, res);
                while (run.MoveNext())
                {
                    yield return run.Current;
                }

                results.Add(res.Summary);
                ModSettings.PoolShedFilm.Value = oShed > Number0p5;
                DrainTarPit.ModSettings.PitFlowBoost.Value = oBoost;
                ModSettings.WaterFlow.Value = oFlow;
                ModSettings.PoolOverflow.Value = oOver;
                ModSettings.PoolRunoff.Value = oRun;
                yield return new WaitForSeconds(1f);
            }
        }
        finally
        {
            ModSettings.PoolShedFilm.Value = oShed > Number0p5;
            DrainTarPit.ModSettings.PitFlowBoost.Value = oBoost;
            ModSettings.WaterFlow.Value = oFlow;
            ModSettings.PoolOverflow.Value = oOver;
            ModSettings.PoolRunoff.Value = oRun;
            cfg.SaveOnConfigSet = oldSave;
        }

        Out("=== MATRIX RESULTS (kept = pool volume right after the last stroke / poured; final = after " +
            F2(HoldAfterPour) + " s more)");
        foreach (string s in results)
        {
            Say(s);
        }
    }

    internal static IEnumerator TankTest(int radius, float wallH, int strokes, bool inject)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Result.TankTest(radius={radius}, wallH={wallH}, strokes={strokes}, inject={inject})");
        }

        var res = new Result();
        IEnumerator run = TankRun(inject ? "tank-inject" : "tank-flood", radius, wallH, strokes, inject, res);
        while (run.MoveNext())
        {
            yield return run.Current;
        }

        Say(res.Summary);
    }

    internal static IEnumerator TankRun(string label, int radius, float wallH, int strokes, bool inject, Result res)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"Result.TankRun(label={label}, radius={radius}, wallH={wallH}, strokes={strokes}, inject={inject}, " +
                $"res={res})");
        }

        Vector3 land;
        if (!Crosshair(out land))
        {
            land = Player.m_localPlayer.transform.position + Player.m_localPlayer.transform.forward * Number12;
        }

        radius = Mathf.Clamp(radius, Number3, Number30);
        var tank = new Tank { R = radius, Floor = -1f };
        tank.Top = tank.Floor + Mathf.Clamp(wallH, 1f, Number10);
        LiquidVolume v = TarPoolDebug.SpawnForTest(land);
        if (v == null)
        {
            res.Summary = label + ": FAILED - no pool prefab (see the log)";
            yield break;
        }

        Synth[v] = tank;
        Out("=== TANK " + label + ": R " + radius + " cells (" + F2((Number2 * radius + 1) * v.m_scale) +
            " m square), walls " + F2(tank.Top - tank.Floor) + " m high, " + strokes + " strokes of " +
            F2(DrainTarPit.ModSettings.VolumePerStroke.Value) +
            " m3, mode " + (inject ? "inject (even spread, no FloodPass)" : "flood (the real FloodPass)") +
            "; synthetic tank observer=" + TarPoolDiagnostics.DescribeVolume(v));
        Out(EnvLine(land));
        Out(ConfigLine());
        float t0 = Time.time;
        while (!PoolDebug.Ready(v) && Time.time < t0 + Number15 && !Cancel)
        {
            yield return null;
        }

        if (!PoolDebug.Ready(v))
        {
            res.Summary = label + ": FAILED - the pool never got its ground heights";
            TarPoolDebug.DestroyForTest(v);
            Synth.Remove(v);
            yield break;
        }

        t0 = Time.time;
        Snap st = null;
        while (Time.time < t0 + Number6 && !Cancel)
        {
            yield return new WaitForSeconds(0.5f);
            st = Take(v, tank);
            if (st.Valid && Mathf.Abs(st.CentreH - tank.Floor) < Number0p01 &&
                Mathf.Abs(st.RingH - tank.Top) < Number0p012)
            {
                break;
            }
        }

        Out("tank heights in the pool: centre " + F(st != null && st.Valid ? st.CentreH : float.NaN) + " (want " +
            F(tank.Floor) + "), wall " + F(st != null && st.Valid ? st.RingH : float.NaN) + " (want " + F(tank.Top) +
            "); snapshot " +
            (st != null && st.Valid ? "valid" : "INVALID " + (st != null ? st.InvalidReason : "missing")) +
            "; observer=" + TarPoolDiagnostics.DescribeVolume(v));
        if (st == null || !st.Valid || Mathf.Abs(st.CentreH - tank.Floor) >= Number0p01 ||
            Mathf.Abs(st.RingH - tank.Top) >= Number0p01)
        {
            res.Summary = label + ": FAILED - synthetic tank grid/heights were not valid and applied; " +
                          TarPoolDiagnostics.DescribeVolume(v);
            Out("TANK RESULT " + res.Summary);
            TarPoolDebug.DestroyForTest(v);
            Synth.Remove(v);
            yield break;
        }

        Vector3 o = v.transform.position;
        var centre = new Vector3(o.x, o.y + tank.Floor, o.z);
        int cellsIn = (2 * radius + 1) * (2 * radius + 1);
        float c2 = v.m_scale * v.m_scale, areaIn = cellsIn * c2, vol = DrainTarPit.ModSettings.VolumePerStroke.Value;
        var r = new Obs { Label = "T", V = v, Tank = tank, T0 = Time.time };
        Sample(r);
        float next = Time.time;
        int done = 0;
        while (done < strokes && !Cancel)
        {
            if (Time.time >= next)
            {
                if (inject)
                {
                    Inject(v, tank, vol);
                }
                else
                {
                    TarPitDeposit.DepositLocal(v, centre, vol);
                }

                r.Poured += vol;
                done++;
                next = Time.time + DefaultPourInterval;
                r.Expected = o.y + tank.Floor + r.Poured / areaIn;
            }

            Sample(r);
            yield return new WaitForSeconds(SampleSeconds);
        }

        Snap endPour = Sample(r);
        float tEnd = Time.time;
        while (Time.time < tEnd + HoldAfterPour && !Cancel)
        {
            Sample(r);
            yield return new WaitForSeconds(SampleSeconds);
        }

        Snap fin = r.Last;
        if (!endPour.Valid || fin == null || !fin.Valid)
        {
            res.Summary = label + ": FAILED - invalid grid snapshot (after-pour=" +
                          (endPour.Valid ? "valid" : endPour.InvalidReason) + ", final=" +
                          (fin != null && fin.Valid ? "valid" : fin != null ? fin.InvalidReason : "missing") +
                          "); observer=" + TarPoolDiagnostics.DescribeVolume(v);
            Out("TANK RESULT " + res.Summary);
            TarPoolDebug.DestroyForTest(v);
            Synth.Remove(v);
            yield break;
        }

        float kept = endPour.Total / Mathf.Max(0.01f, r.Poured), levelRise = endPour.Level - (o.y + tank.Floor);
        TarPitStats.Budget b = PoolDebug.BudgetFor(v);
        res.Summary = label + ": poured " + F2(r.Poured) + " m3 -> after the last stroke " + F2(endPour.Total) +
                      " in the pool (" + F2(kept * Number100) + " %), final " + F2(fin.Total) + " (" +
                      F2(fin.Total / Mathf.Max(Number0p01, r.Poured) * Number1002) + " %); " +
                      "level rise " + F2(levelRise) + " m (expected " + F2(r.Poured / areaIn) + ", " +
                      F2(levelRise / Mathf.Max(Epsilon0p001, r.Poured / areaIn) * Number1002) +
                      " %), final level rise " +
                      F2(fin.Level - (o.y + tank.Floor)) + ", max level rise " + F2(r.MaxLevel - (o.y + tank.Floor)) +
                      "; final: in tank " + F2(fin.TankIn) + ", on wall cells " + F2(fin.Ring) + ", elsewhere " +
                      F2(fin.Total - fin.TankIn - fin.Ring) + ", grid edge " + F2(fin.Border) + "; reloads " +
                      r.Reloads + ", saves " + r.Saves + ", drops " + r.Drops +
                      "; mod budget: stayed " + F2(b.Stayed) + " edge " + F2(b.Edge) + " thin " + F2(b.Thin) +
                      " lost " + F2(b.Lost) + " shedEdge " + F2(b.ShedEdge) + " evap " + F2(b.Evap) + " wallPushed " +
                      F2(b.WallPushed) + " wallDestroyed " + F2(b.WallLost) + " wallPasses " + b.WallPasses;
        Out("TANK RESULT " + res.Summary);
        TarPoolDebug.DestroyForTest(v);
        Synth.Remove(v);
    }

    // water spread evenly over the tank cells: bypasses FloodPass entirely
    internal static void Inject(LiquidVolume v, Tank t, float volume)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Result.Inject(v={v}, t={t}, volume={volume})");
        }

        int w = v.m_width, stride = w + 1, c = w / 2, cells = (2 * t.R + 1) * (2 * t.R + 1);
        float per = volume / (cells * v.m_scale * v.m_scale);
        List<float> d = PoolDebug.DepthList(v);
        using (PoolDebug.Lock(v))
        {
            for (int y = c - t.R; y <= c + t.R; y++)
            {
                for (int x = c - t.R; x <= c + t.R; x++)
                {
                    d[y * stride + x] += per;
                }
            }

            PoolDebug.MarkChanged(v);
        }
    }

    // --- synthetic tanks ---------------------------------------------------------------------------------------------
    /// A synthetic pool: Shape picks the heights (PoolShapes), RealWalls = also raise the cells under real colliders
    /// (wall-correction test against a building / bush, step 8), Block = synthetic piece cells (cell -> top) run
    /// through the real wall pass every second (TarPitWalls.ApplyWallCells).
    internal sealed class Tank
    {
        internal Dictionary<int, float> Block;
        internal float Floor = -1f;
        internal int R;
        internal bool RealWalls;
        internal int Ring = 3;
        internal string Shape = "closed";
        internal float Top;
    }

    // --- the synthetic tank
    // ----------------------------------------------------------------------------------------------
    internal sealed class Variant
    {
        internal float? Boost, Flow;
        internal bool Inject;
        internal string Name;
        internal bool? Shed, Overflow, Runoff;
    }

    internal sealed class Result
    {
        internal string Summary = "(no result)";
    }
}
