// PoolTankTests.Part2.cs - more members of PoolTankTests (class split: no class over 500 lines)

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

internal static partial class PoolTankTests
{
    /// One synthetic tank under test: its shape, the pool, and where it stands.
    private sealed class TankCtx
    {
        internal Tank T;
        internal LiquidVolume V;
        internal Vector3 Land;
        internal int Radius;
        internal string Label, Failure;
        internal Snap EndPour;
    }

    /// Waits until the pool has its ground heights and the tank's heights; `Failure` says why not.
    private static IEnumerator TankSettle(TankCtx c)
    {
        LiquidVolume v = c.V;
        float t0 = Time.time;
        while (!PoolDebug.Ready(v) && Time.time < t0 + Number15 && !Cancel)
        {
            yield return null;
        }

        if (PoolDebug.Ready(v))
        {
            t0 = Time.time;
            Snap st = null;
            while (Time.time < t0 + Number6 && !Cancel)
            {
                yield return new WaitForSeconds(0.5f);
                st = Take(v, c.T);
                if (HeightsWithin(st, c.T, new KeyValuePair<float, float>(Number0p01, Number0p012)))
                {
                    break;
                }
            }

            c.Failure = HeightsFailure(c.Label, st, c);
        }
        else
        {
            c.Failure = c.Label + ": FAILED - the pool never got its ground heights";
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.TankSettle: failure={c.Failure ?? "none"} (pool={v})");
        }
    }

    /// Pours the strokes (`run` = strokes, inject), then holds: `c.EndPour` = the snapshot right after the last one.
    private static IEnumerator TankPour(TankCtx c, Obs r, KeyValuePair<int, bool> run)
    {
        float next = Time.time;
        int done = 0;
        while (done < run.Key && !Cancel)
        {
            if (Time.time >= next)
            {
                TankStroke(c, r, run.Value);
                done++;
                next = Time.time + DefaultPourInterval;
            }

            Sample(r);
            yield return new WaitForSeconds(SampleSeconds);
        }

        c.EndPour = Sample(r);
        float tEnd = Time.time;
        while (Time.time < tEnd + HoldAfterPour && !Cancel)
        {
            Sample(r);
            yield return new WaitForSeconds(SampleSeconds);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.TankPour: poured={r.Poured}, strokes={run.Key}");
        }
    }

    /// Spawns the pool for a synthetic tank and writes the test header; `V` is null when there is no pool prefab.
    private static TankCtx SpawnTank(string label, int radius, float wallH, int strokes, bool inject)
    {
        Vector3 land;
        if (!Crosshair(out land))
        {
            land = Player.m_localPlayer.transform.position + Player.m_localPlayer.transform.forward * Number12;
        }

        radius = Mathf.Clamp(radius, Number3, Number30);
        var tank = new Tank { R = radius, Floor = -1f };
        tank.Top = tank.Floor + Mathf.Clamp(wallH, 1f, Number10);
        var c = new TankCtx { T = tank, Land = land, Radius = radius, V = TarPoolDebug.SpawnForTest(land) };
        if (c.V != null)
        {
            LiquidVolume v = c.V;
            Synth[v] = tank;
            Out("=== TANK " + label + ": R " + radius + " cells (" + F2((Number2 * radius + 1) * v.m_scale) +
                " m square), walls " + F2(tank.Top - tank.Floor) + " m high, " + strokes + " strokes of " +
                F2(DrainTarPit.ModSettings.VolumePerStroke.Value) +
                " m3, mode " + (inject ? "inject (even spread, no FloodPass)" : "flood (the real FloodPass)") +
                "; synthetic tank observer=" + TarPoolDiagnostics.DescribeVolume(v));
            Out(EnvLine(land));
            Out(ConfigLine());
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.SpawnTank: label={label}, radius={radius}, pool={c.V}");
        }

        return c;
    }

    private static void DiscardTank(LiquidVolume v)
    {
        TarPoolDebug.DestroyForTest(v);
        Synth.Remove(v);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.DiscardTank: pool={v}");
        }
    }

    /// True when the snapshot shows the tank's floor (centre) and wall (ring) heights within the tolerances
    /// (`tol` = floor, wall).
    private static bool HeightsWithin(Snap st, Tank tank, KeyValuePair<float, float> tol)
    {
        bool within = st != null && st.Valid && Mathf.Abs(st.CentreH - tank.Floor) < tol.Key &&
                      Mathf.Abs(st.RingH - tank.Top) < tol.Value;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.HeightsWithin: returns {within} (valid={st != null && st.Valid})");
        }

        return within;
    }

    /// Writes the tank heights line; returns the FAILED summary when the synthetic grid was not applied, else null.
    private static string HeightsFailure(string label, Snap st, TankCtx c)
    {
        Tank tank = c.T;
        bool valid = st != null && st.Valid;
        Out("tank heights in the pool: centre " + F(valid ? st.CentreH : float.NaN) + " (want " +
            F(tank.Floor) + "), wall " + F(valid ? st.RingH : float.NaN) + " (want " + F(tank.Top) +
            "); snapshot " + SnapshotText(st) + "; observer=" + TarPoolDiagnostics.DescribeVolume(c.V));
        string failure = null;
        if (!HeightsWithin(st, tank, new KeyValuePair<float, float>(Number0p01, Number0p01)))
        {
            failure = label + ": FAILED - synthetic tank grid/heights were not valid and applied; " +
                      TarPoolDiagnostics.DescribeVolume(c.V);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.HeightsFailure: returns {failure ?? "none"} (valid={valid})");
        }

        return failure;
    }

    private static void TankStroke(TankCtx c, Obs r, bool inject)
    {
        LiquidVolume v = c.V;
        Vector3 o = v.transform.position;
        float vol = DrainTarPit.ModSettings.VolumePerStroke.Value;
        int cells = (2 * c.Radius + 1) * (2 * c.Radius + 1);
        float areaIn = cells * v.m_scale * v.m_scale;
        if (inject)
        {
            Inject(v, c.T, vol);
        }
        else
        {
            TarPitDeposit.DepositLocal(v, new Vector3(o.x, o.y + c.T.Floor, o.z), vol);
        }

        r.Poured += vol;
        r.Expected = o.y + c.T.Floor + r.Poured / areaIn;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.TankStroke: poured={r.Poured}, expected={r.Expected}, inject={inject}");
        }
    }

    /// The one-line result of a tank run (the FAILED text when a snapshot was invalid).
    private static string TankSummary(string label, TankCtx c, Obs r, Snap endPour)
    {
        Snap fin = r.Last;
        LiquidVolume v = c.V;
        string summary;
        if (!endPour.Valid || fin == null || !fin.Valid)
        {
            summary = label + ": FAILED - invalid grid snapshot (after-pour=" +
                      (endPour.Valid ? "valid" : endPour.InvalidReason) + ", final=" + FinalText(fin) +
                      "); observer=" + TarPoolDiagnostics.DescribeVolume(v);
        }
        else
        {
            summary = TankLevels(label, c, r, endPour, fin) + TankBudgetText(v, fin, r);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.TankSummary: returns {summary}");
        }

        return summary;
    }

    private static string TankLevels(string label, TankCtx c, Obs r, Snap endPour, Snap fin)
    {
        LiquidVolume v = c.V;
        float floorY = v.transform.position.y + c.T.Floor;
        float areaIn = (2 * c.Radius + 1) * (2 * c.Radius + 1) * v.m_scale * v.m_scale;
        float kept = endPour.Total / Mathf.Max(0.01f, r.Poured), levelRise = endPour.Level - floorY;
        string text = label + ": poured " + F2(r.Poured) + " m3 -> after the last stroke " + F2(endPour.Total) +
                      " in the pool (" + F2(kept * Number100) + " %), final " + F2(fin.Total) + " (" +
                      F2(fin.Total / Mathf.Max(Number0p01, r.Poured) * Number1002) + " %); " +
                      "level rise " + F2(levelRise) + " m (expected " + F2(r.Poured / areaIn) + ", " +
                      F2(levelRise / Mathf.Max(Epsilon0p001, r.Poured / areaIn) * Number1002) +
                      " %), final level rise " + F2(fin.Level - floorY) + ", max level rise " +
                      F2(r.MaxLevel - floorY) + "; ";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.TankLevels: returns {text}");
        }

        return text;
    }

    private static string TankBudgetText(LiquidVolume v, Snap fin, Obs r)
    {
        TarPitStats.Budget b = PoolDebug.BudgetFor(v);
        string text = "final: in tank " + F2(fin.TankIn) + ", on wall cells " + F2(fin.Ring) + ", elsewhere " +
                      F2(fin.Total - fin.TankIn - fin.Ring) + ", grid edge " + F2(fin.Border) + "; reloads " +
                      r.Reloads + ", saves " + r.Saves + ", drops " + r.Drops +
                      "; mod budget: stayed " + F2(b.Stayed) + " edge " + F2(b.Edge) + " thin " + F2(b.Thin) +
                      " lost " + F2(b.Lost) + " shedEdge " + F2(b.ShedEdge) + " evap " + F2(b.Evap) + " wallPushed " +
                      F2(b.WallPushed) + " wallDestroyed " + F2(b.WallLost) + " wallPasses " + b.WallPasses;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.TankBudgetText: returns {text}");
        }

        return text;
    }

    private static Variant[] MatrixVariants()
    {
        Variant[] variants =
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
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.MatrixVariants: returns {variants.Length} variants");
        }

        return variants;
    }

    /// The settings the matrix test changes, to put them back afterwards.
    private sealed class SavedSettings
    {
        internal float Shed, Boost, Flow;
        internal bool Overflow, Runoff;
    }

    private static SavedSettings SaveSettings()
    {
        var saved = new SavedSettings
        {
            Shed = ModSettings.PoolShedFilm.Value ? 1f : 0f,
            Boost = DrainTarPit.ModSettings.PitFlowBoost.Value,
            Flow = ModSettings.WaterFlow.Value,
            Overflow = ModSettings.PoolOverflow.Value,
            Runoff = ModSettings.PoolRunoff.Value
        };
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.SaveSettings: shed={saved.Shed}, boost={saved.Boost}, flow={saved.Flow}");
        }

        return saved;
    }

    private static void RestoreSettings(SavedSettings saved)
    {
        ModSettings.PoolShedFilm.Value = saved.Shed > Number0p5;
        DrainTarPit.ModSettings.PitFlowBoost.Value = saved.Boost;
        ModSettings.WaterFlow.Value = saved.Flow;
        ModSettings.PoolOverflow.Value = saved.Overflow;
        ModSettings.PoolRunoff.Value = saved.Runoff;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.RestoreSettings: shed={saved.Shed}, boost={saved.Boost}, flow={saved.Flow}");
        }
    }

    private static void ApplyVariant(Variant vr)
    {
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

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.ApplyVariant: {vr.Name}");
        }
    }

    /// Writes the synthetic tank heights into the pool (`size` = width, cell count).
    private static void WriteSynthetic(LiquidVolume v, Tank t, List<float> h, KeyValuePair<int, int> size)
    {
        int stride = size.Key + 1, c = size.Key / 2;
        using (PoolDebug.Lock(v))
        {
            for (int i = 0; i < size.Value; i++)
            {
                h[i] = PoolShapes.Height(t, i % stride - c, i / stride - c);
            }

            PoolDebug.MarkChanged(v);
            if (t.Block != null && t.Block.Count > 0)
            {
                TarPitWalls.ApplyWallCells(v, t.Block);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTankTests.WriteSynthetic: pool={v}, cells={size.Value}");
        }
    }
}
