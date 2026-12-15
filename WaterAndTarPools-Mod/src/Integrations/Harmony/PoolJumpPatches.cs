// PoolJumpPatches.cs - Harmony patches of PoolJump (MIGRATION_DECISIONS A5: every patch lives in ...

using System;
using HarmonyLib;
using KydlCore.Common;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Harmony patches of <c>PoolJump</c> (MIGRATION_DECISIONS A5: every patch lives in Integrations/Harmony; the
///     parent is partial so private members stay reachable).
/// </summary>
internal static partial class PoolJump
{
    [HarmonyPatch(typeof(Player), nameof(Player.SetControls))]
    internal static class Patch_SetControls
    {
        private const double Number22 = 2d;

        internal static void Prefix(Player __instance, bool jump)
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
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("PoolJump: pool lookup failed (" + e.GetType().Name + ": " + e.Message +
                                "), jump not counted");
                }
            }
        }
    }

    [HarmonyPatch(typeof(Character), "UpdateMotion")]
    internal static class Patch_UpdateMotion
    {
        private const double Number2Local = 2d;

        internal static void Postfix(Character __instance)
        {
            if (_liftEnd < 0f)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_UpdateMotion.Postfix:33", Number2Local,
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
