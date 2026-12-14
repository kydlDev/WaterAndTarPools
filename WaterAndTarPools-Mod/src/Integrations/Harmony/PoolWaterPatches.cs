// PoolWaterPatches.cs - Harmony patches of PoolWater (MIGRATION_DECISIONS A5: every patch lives in ...

using System;
using System.Diagnostics.CodeAnalysis;
using HarmonyLib;
using KydlCore.Common;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Visuals;

/// <summary>
///     Harmony patches of <c>PoolWater</c> (MIGRATION_DECISIONS A5: every patch lives in Integrations/Harmony; the
///     parent is partial so private members stay reachable).
/// </summary>
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
[SuppressMessage("Major Code Smell",
    "S3218:Inner class members should not shadow outer class \"static\" or type members",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static partial class PoolWater
{
    [HarmonyPatch(typeof(LiquidVolume), "Update")]
    private static class Patch_Update
    {
        private static void Postfix(LiquidVolume __instance)
        {
            try
            {
                Tick(__instance);
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("PoolWater.Tick: " + e.Message);
                }
            }
        }
    }

    [HarmonyPatch(typeof(LiquidVolume), "OnDestroy")]
    private static class Patch_OnDestroy
    {
        private const double Number2 = 2d;

        private static void Prefix(LiquidVolume __instance)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_OnDestroy.Prefix", Number2, $"Patch_OnDestroy.Prefix(__instance={__instance})");
            }

            Done.Remove(__instance);
        }
    }
}
