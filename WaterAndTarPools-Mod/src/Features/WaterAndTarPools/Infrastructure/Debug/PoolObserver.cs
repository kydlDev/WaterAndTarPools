// PoolObserver.cs - Pool Observer

using System.Diagnostics.CodeAnalysis;
using System.Text;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;
using static WaterAndTarPools.Debug.PoolSnapshot;
using static WaterAndTarPools.Debug.PoolTankTests;
using static WaterAndTarPools.Debug.PoolTestOut;

namespace WaterAndTarPools.Debug;

/// One observed pool: takes a sample, tracks revision / save events and drops, and writes the sample line to the report
/// (PoolTests).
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
internal static class PoolObserver
{
    private const float DropEvent = 0.3f; // m3 lost between two samples without a pour = an event worth a line

    internal static Snap Sample(Obs r)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Obs.Sample(r={r})");
        }

        Snap s = Take(r.V, r.Tank);
        if (s.Valid && r.HasLand && !TarPoolDiagnostics.GridCoversPoint(r.V, r.Land))
        {
            s.Valid = false;
            s.InvalidReason = "the landing point is outside the observed pool's grid";
        }

        float t = Time.time - r.T0;
        var sb = new StringBuilder();
        sb.Append(r.Label).Append(" t=").Append(F2(t)).Append(" poured=").Append(F2(r.Poured))
            .Append(" observer{").Append(TarPoolDiagnostics.DescribeVolume(r.V)).Append("}");
        if (!s.Valid)
        {
            r.InvalidSnapshots++;
            sb.Append(" SNAPSHOT_INVALID reason=\"").Append(s.InvalidReason).Append("\"");
            Out(sb.ToString());
            r.Last = s;
            r.PouredAtLast = r.Poured;
            {
                Snap sampleResult = s;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"Obs.Sample: returns {sampleResult} (line 52)");
                }

                return sampleResult;
            }
        }

        long own, zdo;
        int bytes, hash;
        PoolDebug.Revisions(r.V, out own, out zdo, out bytes, out hash);
        var ev = new StringBuilder();
        if (r.PrevOwn != long.MinValue)
        {
            if (own != r.PrevOwn)
            {
                ev.Append(" EVT game-rev ").Append(r.PrevOwn).Append("->").Append(own);
                r.Reloads++;
            }

            if (zdo != r.PrevZdo)
            {
                ev.Append(" EVT zdo-rev ").Append(r.PrevZdo).Append("->").Append(zdo);
            }

            if (bytes != r.PrevBytes || hash != r.PrevHash)
            {
                ev.Append(" EVT saved-data ").Append(r.PrevBytes).Append("B->").Append(bytes).Append("B");
                r.Saves++;
            }
        }

        r.PrevOwn = own;
        r.PrevZdo = zdo;
        r.PrevBytes = bytes;
        r.PrevHash = hash;
        if (r.Last != null && r.Last.Valid && r.Poured <= r.PouredAtLast && s.Total - r.Last.Total < -DropEvent)
        {
            r.Drops++;
            ev.Append(" EVT DROP ").Append(F2(s.Total - r.Last.Total)).Append(" m3 without a pour");
        }

        if (s.Level > r.MaxLevel)
        {
            r.MaxLevel = s.Level;
        }

        sb.Append(" snapshot=").Append(s.State).Append(" total=").Append(F2(s.Total)).Append(" level=")
            .Append(F(s.Level));
        if (!float.IsNaN(r.Expected))
        {
            sb.Append(" exp=").Append(F(r.Expected));
        }

        sb.Append(" basin=").Append(F2(s.Inside)).Append(" elsewhere=").Append(F2(s.Outside)).Append(" gridedge=")
            .Append(F2(s.Border));
        if (r.Tank != null)
        {
            sb.Append(" tankIn=").Append(F2(s.TankIn)).Append(" onWalls=").Append(F2(s.Ring));
        }

        sb.Append(" cells=").Append(s.Region).Append(" spread=").Append(F(s.Spread)).Append(" spill4=")
            .Append(F(s.Spill4)).Append(" spill8=").Append(F(s.Spill8))
            .Append(" wet=").Append(s.Wet).Append(" walls=").Append(s.Walls).Append(" grid=").Append(s.Width)
            .Append("x").Append(s.Width)
            .Append(" cell=").Append(F(s.CellScale)).Append(" depthCells=").Append(s.DepthCount).Append(" heightCells=")
            .Append(s.HeightCount);
        if (r.Tank == null)
        {
            sb.Append(" allWaterPools=")
                .Append(F2(AllWater())); // step 10: the observed pool against the sum over every loaded water pool
        }

        sb.Append(ev);
        Out(sb.ToString());
        r.Last = s;
        r.PouredAtLast = r.Poured;
        {
            Snap sampleValue = s;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Obs.Sample: returns {sampleValue} (line 80)");
            }

            return sampleValue;
        }
    }

    /// Sum of the volumes of every loaded water pool with a valid grid (m3): liquid that moved into another pool still
    /// shows up here.
    internal static float AllWater()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Obs.AllWater: local player present={Player.m_localPlayer != null}");
        }

        double sum = 0d;
        foreach (LiquidVolume v in TarPits.All)
        {
            if (v != null && v.m_liquidType == LiquidType.Water && TarPoolDiagnostics.GridIsValid(v))
            {
                sum += TarPits.TotalVolume(v);
            }
        }

        {
            float allWater = (float)sum;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Obs.AllWater: returns {allWater} (line 90)");
            }

            return allWater;
        }
    }

    // --- one run (a pool being observed)
    // -----------------------------------------------------------------------------------
    internal sealed class Obs
    {
        internal int Drops, Reloads, Saves, InvalidSnapshots;
        internal bool HasLand;
        internal string Label;
        internal Vector3 Land; // pour test: the landing point must stay inside the observed grid (step 4)
        internal Snap Last;
        internal float MaxLevel = float.MinValue;
        internal float PouredAtLast;
        internal int PrevBytes = int.MinValue, PrevHash;
        internal long PrevOwn = long.MinValue, PrevZdo = long.MinValue;
        internal float T0, Poured, Expected = float.NaN;
        internal Tank Tank;
        internal LiquidVolume V;
    }
}
