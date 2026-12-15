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
        if (kind != "open" && kind != "thick" && kind != "submerged" && kind != "full" && kind != "real")
        {
            res.Summary = label + ": FAILED - use open | thick | submerged | full | real";
            yield break;
        }

        ConfigFile
            cfg = Plugin.Instance
                .Config; // shedding / runoff off: the wall pass alone must keep the total (T-16 'walls full' lost
        bool oldSave = cfg.SaveOnConfigSet,
            oShed = ModSettings.PoolShedFilm.Value,
            oRun = ModSettings.PoolRunoff.Value; // 0.30 m3 to border films)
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

            int w = v.m_width, stride = w + 1, n = stride * stride, c = w / 2;
            Out("=== " + label.ToUpperInvariant() + ": closed tank R " + tank.R +
                ", walls 2 m, 4 strokes injected evenly (about 0.87 m deep), then a synthetic piece is put into the " +
                "water; " +
                TarPoolDiagnostics.DescribeVolume(v));
            Out(EnvLine(v.transform.position));
            Out(ConfigLine());
            TarPitLedger.Of(v).LastDeposit = Time.time; // book the wall passes of this pool
            for (int k = 0; k < Number42; k++)
            {
                Inject(v, tank, DrainTarPit.ModSettings.VolumePerStroke.Value);
            }

            yield return new WaitForSeconds(3f);
            float before = TarPits.TotalVolume(v);
            TarPitStats.Budget b0 = Copy(PoolDebug.BudgetFor(v));
            double wall0 = TarPitLedger.StageDelta(v, "wall");
            var block = new Dictionary<int, float>();
            int half = kind == "open" ? 1 : 4;
            float top = TopFor(kind, tank.Floor, tank.Top);
            if (kind == "full")
            {
                for (int i = 0; i < n; i++)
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

            tank.Block = block;
            Out("piece: " +
                (kind == "real"
                    ? "none (real colliders around the tank are walls)"
                    : block.Count + " cells, top " + F2(v.transform.position.y + top)) + "; total before " + F(before) +
                " m3");
            float t0 = Time.time;
            while (PoolDebug.BudgetFor(v).WallPasses == b0.WallPasses && Time.time < t0 + Number4 && !Cancel)
            {
                yield return null;
            }

            float firstPushed = PoolDebug.BudgetFor(v).WallPushed - b0.WallPushed;
            yield return new WaitForSeconds(WallsWatch);
            float after = TarPits.TotalVolume(v);
            TarPitStats.Budget b = Diff(PoolDebug.BudgetFor(v), b0);
            float later = b.WallPushed - firstPushed, onBlock = 0f;
            using (PoolDebug.Lock(v))
            {
                List<float> d = PoolDebug.DepthList(v);
                foreach (KeyValuePair<int, float> kv in block)
                {
                    if (kv.Key < n)
                    {
                        onBlock += d[kv.Key];
                    }
                }
            }

            onBlock *= v.m_scale * v.m_scale;
            foreach (string l in TarPitLedger.LinesSince(v, t0))
            {
                Out("LEDGER " + l);
            }

            float wallDelta = (float)(TarPitLedger.StageDelta(v, "wall") - wall0);
            var why = new List<string>();
            if (Mathf.Abs(wallDelta) > Number0p02)
            {
                why.Add("the wall pass changed the total by " + F(wallDelta) + " m3");
            }

            // full: the whole grid is a piece and a 4 cm film lies on it - no basin anywhere. The game's own simulation
            // of that film drifts after the pass (T-17R: -0.21 m3 in 6 s, the only DRIFT in a log with a 60 s real-pool
            // hold and 20 enclosed runs), so only the wall pass is judged (user, D-026).
            if (kind != "full" && Mathf.Abs(after - before) > Number0p02)
            {
                why.Add("total changed " + F(after - before) + " m3");
            }

            if (later > Number0p02)
            {
                why.Add(F2(later) + " m3 moved again after the first pass (should settle)");
            }

            if (b.WallRepeat > Number0p02)
            {
                why.Add(F2(b.WallRepeat) + " m3 moved again from the same cells");
            }

            if (kind == "full" && b.WallLost <= 0f)
            {
                why.Add("no open cell anywhere, yet nothing was reported as staying");
            }

            if (kind == "submerged" && onBlock <= Number0p01)
            {
                why.Add("the water above the submerged piece was pushed away");
            }

            if ((kind == "open" || kind == "thick") && firstPushed <= Number0p01)
            {
                why.Add("the piece displaced nothing");
            }

            res.Summary = label + ": " + (why.Count == 0 ? "PASS" : "FAIL (" + string.Join("; ", why.ToArray()) + ")") +
                          " - total " + F(before) + " -> " + F(after) + " m3 (wall pass " + F(wallDelta) +
                          (kind == "full" ? "; the rest is the game's drift of a film with no basin, info only" : "") +
                          "), displaced at the first pass " + F2(firstPushed) +
                          ", later " + F2(later) + ", repeat " + F2(b.WallRepeat) + ", no open cell (stayed) " +
                          F2(b.WallLost) + ", standing on the piece " + F2(onBlock) + ", wall passes " + b.WallPasses;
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
        Vector3 land;
        if (!Crosshair(out land))
        {
            land = Player.m_localPlayer.transform.position + Player.m_localPlayer.transform.forward * Number12;
        }

        LiquidVolume v = TarPoolDebug.SpawnForTest(land, liquid);
        if (v == null)
        {
            res.Summary = label + ": FAILED - no pool prefab for " + liquid + " (see the log)";
            yield break;
        }

        Synth[v] = tank;
        float t0 = Time.time;
        while (!PoolDebug.Ready(v) && Time.time < t0 + Number15 && !Cancel)
        {
            yield return null;
        }

        int w = v.m_width, stride = w + 1, n = stride * stride, c = w / 2;
        bool ok = false;
        t0 = Time.time;
        while (!ok && Time.time < t0 + Number6 && !Cancel)
        {
            yield return new WaitForSeconds(0.5f);
            if (!PoolDebug.Ready(v))
            {
                continue;
            }

            ok = true;
            using (PoolDebug.Lock(v))
            {
                List<float> h = PoolDebug.HeightList(v);
                if (h == null || h.Count < n)
                {
                    ok = false;
                    continue;
                }

                for (int i = 0; i < n && ok; i++)
                {
                    if (Mathf.Abs(h[i] - PoolShapes.Height(tank, i % stride - c, i / stride - c)) > Number0p01)
                    {
                        ok = false;
                    }
                }
            }
        }

        if (!ok)
        {
            res.Summary = label + ": FAILED - the synthetic heights were not applied; " +
                          TarPoolDiagnostics.DescribeVolume(v);
            Out("RESULT " + res.Summary);
            TarPoolDebug.DestroyForTest(v);
            Synth.Remove(v);
            yield break;
        }

        _spawned = v;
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

                    if (d[i] > Number0p02)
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
            ModLog.Every("PoolShapeTests.Copy", Number2, $"PoolShapeTests.Copy(b={b})");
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
            var topFor = floor + 0.3f;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolShapeTests.TopFor: returns {topFor}");
            }

            return topFor;
        }

        var topFor2 = kind == "full" ? tankTop + 1f : floor + 1.5f;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.TopFor: returns {topFor2}");
        }

        return topFor2;
    }
}
