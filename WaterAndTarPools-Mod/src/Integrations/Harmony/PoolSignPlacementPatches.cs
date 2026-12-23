// PoolSignPlacementPatches.cs - Harmony patches of the pool sign placement (MIGRATION_DECISIONS A5: every patch lives
// ...

using HarmonyLib;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

/// <summary>
///     Harmony patches of the pool sign placement (MIGRATION_DECISIONS A5: every patch lives in Integrations/Harmony).
/// </summary>
[HarmonyPatch(typeof(Player), "UpdatePlacementGhost")]
internal static class Patch_PoolSignGhost
{
    private const double LogSeconds = 2d;

    internal static void Postfix(Player __instance)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("Patch_PoolSignGhost.Postfix", LogSeconds,
                $"Patch_PoolSignGhost.Postfix(__instance={__instance})");
        }

        PoolSignPlacement.Check(__instance);
    }
}

[HarmonyPatch(typeof(Player), "TryPlacePiece")]
internal static class Patch_PoolSignPlace
{
    private const double LogSeconds = 2d;


    internal static void Prefix(Player __instance, Piece __0)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("Patch_PoolSignPlace.Prefix", LogSeconds,
                $"Patch_PoolSignPlace.Prefix(__instance={__instance}, __0={__0})");
        }

        PoolSignPlacement.Tell(__instance, __0);
    } // __0: the parameter's name is not checked
}
