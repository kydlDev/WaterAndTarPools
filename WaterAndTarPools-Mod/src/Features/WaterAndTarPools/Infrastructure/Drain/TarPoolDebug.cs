using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using DrainTarPit;
using DrainTarPit.Building;
using DrainTarPit.Drain;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Signs;
using WaterAndTarPools.Ui;
using WaterAndTarPools.Visuals;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>The test and live-editor helpers of the pools (split out of TarPool, release gate G04).</summary>
internal static class TarPoolDebug
{
    /// Test button of the live editor: pours `volume` m3 of `liquid` at a world point exactly like a stroke would (into the pool around it, or a new pool).
    internal static string DebugPour(Vector3 land, float volume, PumpLiquid liquid)
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"TarPoolDebug.DebugPour(land={land}, volume={volume}, liquid={liquid})");
        LiquidVolume ignored;
        { var returnedAt343 = DebugPour(land, volume, liquid, out ignored); if (RuleLog.IsOn()) ModLog.Verbose($"TarPoolDebug.DebugPour: returns {returnedAt343} (line 343)"); return returnedAt343; }
    }

    /// Same as DebugPour, and returns the exact pool selected before RequestDeposit so the observer can sample that instance rather than re-selecting a nearby one.
    internal static string DebugPour(Vector3 land, float volume, PumpLiquid liquid, out LiquidVolume target)
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"TarPoolDebug.DebugPour(land={land}, volume={volume}, liquid={liquid})");
        target = null;
        if (ZNetScene.instance == null) { if (RuleLog.IsOn()) ModLog.Verbose($"TarPoolDebug.DebugPour: returns \"no world loaded\" (line 351) - inputs (land={land}, volume={volume}, liquid={liquid})"); return "no world loaded"; }
        if (liquid == PumpLiquid.Water)
        {
            float depth, surface;
            if (Liquids.WaterDepthAt(land, out depth, out surface)) { if (RuleLog.IsOn()) ModLog.Verbose($"TarPoolDebug.DebugPour: returns \"that point is in the sea / a lake: water just joins it\" (line 355) - inputs (land={land}, volume={volume}, liquid={liquid})"); return "that point is in the sea / a lake: water just joins it"; }
        }
        target = TarPool.FindVolume(land, liquid);
        bool made = target == null;
        if (made) target = TarPool.Spawn(land, liquid);
        if (target == null) { if (RuleLog.IsOn()) ModLog.Verbose($"TarPoolDebug.DebugPour: returns \"no pool prefab (see the log: TarPool ...)\" (line 360) - inputs (land={land}, volume={volume}, liquid={liquid})"); return "no pool prefab (see the log: TarPool ...)"; }
        TarPitDeposit.RequestDeposit(target, land, volume, 0);
        if (RuleLog.IsOn()) ModLog.Verbose($"TarPoolDebug.DebugPour: returns the pour report (made={made}, volume={volume}, liquid={liquid})");
        return (made ? "new pool spawned, " : "existing pool, ") + volume.ToString("0.0", CultureInfo.InvariantCulture) + " m3 requested; receiver " + TarPoolDiagnostics.DescribeVolume(target);
    }

    /// Test harness (Debug/PoolTests.cs): a fresh, flagged, empty water pool with its origin at the rim height of `land`.
    internal static LiquidVolume SpawnForTest(Vector3 land) { return TarPool.Spawn(land, PumpLiquid.Water); }

    /// Test harness: the same for tar (water / tar parity tests, step 14).
    internal static LiquidVolume SpawnForTest(Vector3 land, PumpLiquid liquid) { return TarPool.Spawn(land, liquid); }

    /// Test harness: removes a pool made by SpawnForTest.
    internal static void DestroyForTest(LiquidVolume v)
    {
        var nv = v != null ? TarPits.Nview(v) : null;
        if (nv == null || !nv.IsValid() || ZNetScene.instance == null) { if (RuleLog.IsOn()) ModLog.Verbose($"TarPoolDebug.DestroyForTest: returns (line 388) - inputs (v={v})"); return; }
        foreach (var l in TarPitTracking.ReleaseAll(v)) ModLog.Info("Test pool " + v.name + ": " + l);
        nv.ClaimOwnership();
        ZNetScene.instance.Destroy(v.gameObject);
    }
}
