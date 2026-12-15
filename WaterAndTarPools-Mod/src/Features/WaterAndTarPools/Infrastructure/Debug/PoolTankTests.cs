// PoolTankTests.cs - members

using System.Collections;
using System.Collections.Generic;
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
internal static partial class PoolTankTests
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
            new Variant { Name = "B-default-inject", InjectOn = true },
            new Variant { Name = "C-noshed-flood", Shed = false },
            new Variant { Name = "D-noshed-noboost-flood", Shed = false, Boost = 1f },
            new Variant
            {
                Name = "E-noshed-noboost-slowflow-inject",
                Shed = false,
                Boost = 1f,
                Flow = 1f,
                InjectOn = true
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
                IEnumerator run = TankRun(vr.Name, 10, 6f, 8, vr.InjectOn, res);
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

        TankCtx c = SpawnTank(label, radius, wallH, strokes, inject);
        if (c.V == null)
        {
            res.Summary = label + ": FAILED - no pool prefab (see the log)";
            yield break;
        }

        LiquidVolume v = c.V;
        Tank tank = c.T;
        float t0 = Time.time;
        while (!PoolDebug.Ready(v) && Time.time < t0 + Number15 && !Cancel)
        {
            yield return null;
        }

        if (!PoolDebug.Ready(v))
        {
            res.Summary = label + ": FAILED - the pool never got its ground heights";
            DiscardTank(v);
            yield break;
        }

        t0 = Time.time;
        Snap st = null;
        while (Time.time < t0 + Number6 && !Cancel)
        {
            yield return new WaitForSeconds(0.5f);
            st = Take(v, tank);
            if (HeightsWithin(st, tank, new KeyValuePair<float, float>(Number0p01, Number0p012)))
            {
                break;
            }
        }

        string failure = HeightsFailure(label, st, c);
        if (failure != null)
        {
            res.Summary = failure;
            Out("TANK RESULT " + res.Summary);
            DiscardTank(v);
            yield break;
        }

        var r = new Obs { Label = "T", V = v, Tank = tank, T0 = Time.time };
        Sample(r);
        float next = Time.time;
        int done = 0;
        while (done < strokes && !Cancel)
        {
            if (Time.time >= next)
            {
                TankStroke(c, r, inject);
                done++;
                next = Time.time + DefaultPourInterval;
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

        res.Summary = TankSummary(label, c, r, endPour);
        Out("TANK RESULT " + res.Summary);
        DiscardTank(v);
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
        internal bool InjectOn;
        internal string Name;
        internal bool? Shed, Overflow, Runoff;
    }

    internal sealed class Result
    {
        internal string Summary = "(no result)";
    }

    private static string SnapshotText(Snap st)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.SnapshotText(present={st != null})");
        }

        if (st != null && st.Valid)
        {
            const string snapshotText = "valid";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolTankTests.SnapshotText: returns {snapshotText}");
            }

            return snapshotText;
        }

        var snapshotText2 = "INVALID " + (st != null ? st.InvalidReason : "missing");
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.SnapshotText: returns {snapshotText2}");
        }

        return snapshotText2;
    }

    private static string FinalText(Snap fin)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.FinalText(present={fin != null})");
        }

        if (fin != null && fin.Valid)
        {
            const string finalText = "valid";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolTankTests.FinalText: returns {finalText}");
            }

            return finalText;
        }

        var finalText2 = fin != null ? fin.InvalidReason : "missing";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.FinalText: returns {finalText2}");
        }

        return finalText2;
    }
}
