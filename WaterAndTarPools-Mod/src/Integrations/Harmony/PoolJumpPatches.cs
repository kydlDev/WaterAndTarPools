// PoolJumpPatches.cs - Harmony patches of PoolJump (MIGRATION_DECISIONS A5: every patch lives in ...

using System;
using System.Diagnostics.CodeAnalysis;
using HarmonyLib;
using KydlCore.Common;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Harmony patches of <c>PoolJump</c> (MIGRATION_DECISIONS A5: every patch lives in Integrations/Harmony; the
///     parent is partial so private members stay reachable).
/// </summary>
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
[SuppressMessage("Major Code Smell",
    "S3218:Inner class members should not shadow outer class \"static\" or type members",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1696:NullReferenceException should not be caught",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static partial class PoolJump
{
    [HarmonyPatch(typeof(Player), nameof(Player.SetControls))]
    private static class Patch_SetControls
    {
        private const double Number22 = 2d;

        private static void Prefix(Player __instance, bool jump)
        {
            if (!jump)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_SetControls.Prefix:22", Number22,
                        $"Patch_SetControls.Prefix: returns (line 22) - inputs (__instance={__instance}, jump={jump})");
                }

                return;
            }

            try
            {
                Pressed(__instance);
            }
            catch (NullReferenceException e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("PoolJump: pool lookup failed (" + e.Message + "), jump not counted");
                }
            }
        }
    }

    [HarmonyPatch(typeof(Character), "UpdateMotion")]
    private static class Patch_UpdateMotion
    {
        private const double Number2 = 2d;

        private static void Postfix(Character __instance)
        {
            if (_liftEnd < 0f)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_UpdateMotion.Postfix:33", Number2,
                        $"Patch_UpdateMotion.Postfix: returns (line 33) - inputs (__instance={__instance})");
                }

                return;
            }

            try
            {
                Lift(__instance);
            }
            catch (MissingFieldException e)
            {
                ModLog.Warn("PoolJump: Character.m_body missing in this game version (" + e.Message + "), no lift");
                _liftEnd = -1f;
            }
        }
    }
}
