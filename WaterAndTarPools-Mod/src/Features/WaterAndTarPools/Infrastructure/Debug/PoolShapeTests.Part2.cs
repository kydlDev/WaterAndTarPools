// PoolShapeTests.Part2.cs - more members of PoolShapeTests (class split: no class over 500 lines)

using System.Collections;
using System.Collections.Generic;
using BepInEx.Configuration;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;
using static WaterAndTarPools.Debug.PoolTankTests;
using static WaterAndTarPools.Debug.PoolTestOut;
using static WaterAndTarPools.Debug.PoolTests;

namespace WaterAndTarPools.Debug;

internal static partial class PoolShapeTests
{
    // --- wall correction (steps 8 / 9)
    // ---------------------------------------------------------------------------------------------
    internal static IEnumerator WallsRun(string kind, Result res)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsRun(kind={kind}, res={res})");
        }

        string label = "walls " + kind;
        var tank = new Tank { R = 10, Floor = -1f, Top = 1f, Shape = "closed", RealWalls = kind == "real" };
        if (!WallsKindKnown(kind))
        {
            res.Summary = label + ": FAILED - use open | thick | submerged | full | real";
            yield break;
        }

        // shedding / runoff off: the wall pass alone must keep the total (T-16 'walls full' lost 0.30 m3 to border
        // films)
        ConfigFile cfg = Plugin.Instance.Config;
        bool oldSave = cfg.SaveOnConfigSet,
            oShed = ModSettings.PoolShedFilm.Value,
            oRun = ModSettings.PoolRunoff.Value;
        cfg.SaveOnConfigSet = false;
        ModSettings.PoolShedFilm.Value = false;
        ModSettings.PoolRunoff.Value = false;
        LiquidVolume v = null;
        try
        {
            IEnumerator spawn = SpawnSynthetic(tank, PumpLiquid.Water, label, res);
            while (spawn.MoveNext())
            {
                yield return spawn.Current;
            }

            v = _spawned;
            if (v == null)
            {
                yield break;
            }

            WallsCtx w = WallsStart(kind, tank, v);
            yield return new WaitForSeconds(3f);
            WallsPlace(w);
            float t0 = Time.time;
            while (PoolDebug.BudgetFor(v).WallPasses == w.B0.WallPasses && Time.time < t0 + WallPassTimeout && !Cancel)
            {
                yield return null;
            }

            w.FirstPushed = PoolDebug.BudgetFor(v).WallPushed - w.B0.WallPushed;
            yield return new WaitForSeconds(WallsWatch);
            res.Summary = WallsSummary(w, t0);
            Out("WALLS RESULT " + res.Summary);
        }
        finally
        {
            ModSettings.PoolShedFilm.Value = oShed;
            ModSettings.PoolRunoff.Value = oRun;
            cfg.SaveOnConfigSet = oldSave;
            if (v != null)
            {
                TarPoolDebug.DestroyForTest(v);
                Synth.Remove(v);
            }
        }
    }

    /// Spawns a pump pool of `liquid` at the crosshair (or 12 m ahead), makes it synthetic and waits until every height
    /// is the shape's.
    private static IEnumerator SpawnSynthetic(Tank tank, PumpLiquid liquid, string label, Result res)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.SpawnSynthetic(tank={tank}, liquid={liquid}, label={label}, res={res})");
        }

        _spawned = null;
        LiquidVolume v = TarPoolDebug.SpawnForTest(SpawnPoint(), liquid);
        if (v == null)
        {
            res.Summary = label + ": FAILED - no pool prefab for " + liquid + " (see the log)";
            yield break;
        }

        Synth[v] = tank;
        float t0 = Time.time;
        while (!PoolDebug.Ready(v) && Time.time < t0 + ReadyTimeout && !Cancel)
        {
            yield return null;
        }

        bool ok = false;
        t0 = Time.time;
        while (!ok && Time.time < t0 + SettleTimeout && !Cancel)
        {
            yield return new WaitForSeconds(0.5f);
            ok = PoolDebug.Ready(v) && SyntheticApplied(v, tank);
        }

        _spawned = FinishSpawn(v, ok, label, res);
    }

    /// The crosshair, or 12 m ahead of the player.
    private static Vector3 SpawnPoint()
    {
        Vector3 land;
        if (!Crosshair(out land))
        {
            land = Player.m_localPlayer.transform.position + Player.m_localPlayer.transform.forward * BuildDistance;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.SpawnPoint: returns {land}");
        }

        return land;
    }

    /// The pool when its synthetic heights were applied; else the FAILED summary, the pool destroyed, and null.
    private static LiquidVolume FinishSpawn(LiquidVolume v, bool ok, string label, Result res)
    {
        if (!ok)
        {
            res.Summary = label + ": FAILED - the synthetic heights were not applied; " +
                          TarPoolDiagnostics.DescribeVolume(v);
            Out("RESULT " + res.Summary);
            TarPoolDebug.DestroyForTest(v);
            Synth.Remove(v);
        }

        LiquidVolume spawned = ok ? v : null;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.FinishSpawn: returns {spawned} (ok={ok}, label={label})");
        }

        return spawned;
    }

    private static void TankNumbers(LiquidVolume v, Tank t, out float onObstacle, out float level)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.TankNumbers(v={v}, t={t})");
        }

        onObstacle = 0f;
        level = float.NaN;
        int w = v.m_width, stride = w + 1, c = w / 2;
        double sum = 0d;
        int wet = 0;
        using (PoolDebug.Lock(v))
        {
            List<float> d = PoolDebug.DepthList(v);
            List<float> h = PoolDebug.HeightList(v);
            for (int dy = -t.R; dy <= t.R; dy++)
            {
                for (int dx = -t.R; dx <= t.R; dx++)
                {
                    int i = (c + dy) * stride + c + dx;
                    if (PoolShapes.IsObstacle(t, dx, dy))
                    {
                        onObstacle += d[i];
                        continue;
                    }

                    if (d[i] > DepthTolerance)
                    {
                        sum += h[i] + d[i];
                        wet++;
                    }
                }
            }
        }

        onObstacle *= v.m_scale * v.m_scale;
        if (wet > 0)
        {
            level = v.transform.position.y + (float)(sum / wet);
        }
    }

    private static TarPitStats.Budget Copy(TarPitStats.Budget b)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolShapeTests.Copy", LogSeconds, $"PoolShapeTests.Copy(b={b})");
        }

        return b.Clone();
    }

    private static TarPitStats.Budget Diff(TarPitStats.Budget a, TarPitStats.Budget b0)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.Diff(a={a}, b0={b0})");
        }

        return new TarPitStats.Budget
        {
            Poured = a.Poured - b0.Poured,
            Stayed = a.Stayed - b0.Stayed,
            Inner = a.Inner - b0.Inner,
            OutsideRim = a.OutsideRim - b0.OutsideRim,
            Edge = a.Edge - b0.Edge,
            Thin = a.Thin - b0.Thin,
            RimRemoved = a.RimRemoved - b0.RimRemoved,
            Lost = a.Lost - b0.Lost,
            ShedEdge = a.ShedEdge - b0.ShedEdge,
            Evap = a.Evap - b0.Evap,
            WallPushed = a.WallPushed - b0.WallPushed,
            WallLost = a.WallLost - b0.WallLost,
            WallKept = a.WallKept,
            WallRepeat = a.WallRepeat - b0.WallRepeat,
            WallPasses = a.WallPasses - b0.WallPasses
        };
    }

    private static float TopFor(string kind, float floor, float tankTop)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.TopFor(kind={kind}, floor={floor}, tankTop={tankTop})");
        }

        if (kind == "submerged")
        {
            float topFor = floor + 0.3f;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolShapeTests.TopFor: returns {topFor}");
            }

            return topFor;
        }

        float topFor2 = kind == "full" ? tankTop + 1f : floor + 1.5f;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.TopFor: returns {topFor2}");
        }

        return topFor2;
    }
}
