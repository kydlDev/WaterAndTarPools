// TarPoolDebug.cs - The test and live-editor helpers of the pools (split out of TarPool, release gate G04)

using System.Globalization;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>The test and live-editor helpers of the pools (split out of TarPool, release gate G04).</summary>
internal static class TarPoolDebug
{
    /// Test button of the live editor: pours `volume` m3 of `liquid` at a world point exactly like a stroke would (into
    /// the pool around it, or a new pool).
    internal static string DebugPour(Vector3 land, float volume, PumpLiquid liquid)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPoolDebug.DebugPour(land={land}, volume={volume}, liquid={liquid})");
        }

        LiquidVolume ignored;
        {
            string debugPour = DebugPour(land, volume, liquid, out ignored);
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPoolDebug.DebugPour: returns {debugPour} (line 26)");
            }

            return debugPour;
        }
    }

    /// Same as DebugPour, and returns the exact pool selected before RequestDeposit so the observer can sample that
    /// instance rather than re-selecting a nearby one.
    internal static string DebugPour(Vector3 land, float volume, PumpLiquid liquid, out LiquidVolume target)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPoolDebug.DebugPour(land={land}, volume={volume}, liquid={liquid})");
        }

        target = null;
        string result = PourRefusal(land, liquid);
        if (result == null)
        {
            target = TarPool.FindVolume(land, liquid);
            bool made = target == null;
            if (made)
            {
                target = TarPool.Spawn(land, liquid);
            }

            if (target == null)
            {
                result = "no pool prefab (see the log: TarPool ...)";
            }
            else
            {
                TarPitDeposit.RequestDeposit(target, land, volume);
                result = (made ? "new pool spawned, " : "existing pool, ") +
                         volume.ToString("0.0", CultureInfo.InvariantCulture) + " m3 requested; receiver " +
                         TarPoolDiagnostics.DescribeVolume(target);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPoolDebug.DebugPour: returns {result} (volume={volume}, liquid={liquid})");
        }

        return result;
    }

    /// Why nothing can be poured at `land` (no world, or water that just joins the sea / a lake); null when it can.
    private static string PourRefusal(Vector3 land, PumpLiquid liquid)
    {
        string refusal = null;
        float depth = 0f, surface = 0f;
        if (ZNetScene.instance == null)
        {
            refusal = "no world loaded";
        }
        else if (liquid == PumpLiquid.Water && Liquids.WaterDepthAt(land, out depth, out surface))
        {
            refusal = "that point is in the sea / a lake: water just joins it";
        }
        else
        {
            // a pool can take it
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPoolDebug.PourRefusal: returns {refusal ?? "none"} (depth={depth}, surface={surface})");
        }

        return refusal;
    }

    /// Test harness (Debug/PoolTests.cs): a fresh, flagged, empty water pool with its origin at the rim height of
    /// `land`.
    internal static LiquidVolume SpawnForTest(Vector3 land)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPoolDebug.SpawnForTest(land={land})");
        }

        return TarPool.Spawn(land, PumpLiquid.Water);
    }

    /// Test harness: the same for tar (water / tar parity tests, step 14).
    internal static LiquidVolume SpawnForTest(Vector3 land, PumpLiquid liquid)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPoolDebug.SpawnForTest(land={land}, liquid={liquid})");
        }

        return TarPool.Spawn(land, liquid);
    }

    /// Test harness: removes a pool made by SpawnForTest.
    internal static void DestroyForTest(LiquidVolume v)
    {
        ZNetView nv = v != null ? TarPits.Nview(v) : null;
        if (nv == null || !nv.IsValid() || ZNetScene.instance == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPoolDebug.DestroyForTest: returns (line 125) - inputs (v={v})");
            }

            return;
        }

        foreach (string l in TarPitTracking.ReleaseAll(v))
        {
            ModLog.Info("Test pool " + v.name + ": " + l);
        }

        nv.ClaimOwnership();
        ZNetScene.instance.Destroy(v.gameObject);
    }
}
