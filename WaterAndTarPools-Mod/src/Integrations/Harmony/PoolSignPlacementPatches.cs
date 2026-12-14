using HarmonyLib;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

/// <summary>
///     Harmony patches of the pool sign placement (MIGRATION_DECISIONS A5: every patch lives in Integrations/Harmony).
/// </summary>
[HarmonyPatch(typeof(Player), "UpdatePlacementGhost")]
internal static class Patch_PoolSignGhost
{
    private static void Postfix(Player __instance)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("Patch_PoolSignGhost.Postfix", 2d, $"Patch_PoolSignGhost.Postfix(__instance={__instance})");
        }

        PoolSignPlacement.Check(__instance);
    }
}

[HarmonyPatch(typeof(Player), "TryPlacePiece")]
internal static class Patch_PoolSignPlace
{
    private static void Prefix(Player __instance, Piece __0)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("Patch_PoolSignPlace.Prefix", 2d,
                $"Patch_PoolSignPlace.Prefix(__instance={__instance}, __0={__0})");
        }

        PoolSignPlacement.Tell(__instance, __0);
    } // __0: the parameter's name is not checked
}
