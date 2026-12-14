// PoolSignPlacementPatches.cs - Harmony patches of the pool sign placement (MIGRATION_DECISIONS A5: every patch lives
// ...

using System.Diagnostics.CodeAnalysis;
using HarmonyLib;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

/// <summary>
///     Harmony patches of the pool sign placement (MIGRATION_DECISIONS A5: every patch lives in Integrations/Harmony).
/// </summary>
[HarmonyPatch(typeof(Player), "UpdatePlacementGhost")]
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
internal static class Patch_PoolSignGhost
{
    private const double Number22 = 2d;

    private static void Postfix(Player __instance)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("Patch_PoolSignGhost.Postfix", Number22,
                $"Patch_PoolSignGhost.Postfix(__instance={__instance})");
        }

        PoolSignPlacement.Check(__instance);
    }
}

[HarmonyPatch(typeof(Player), "TryPlacePiece")]
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
internal static class Patch_PoolSignPlace
{
    private const double Number2 = 2d;

    private static void Prefix(Player __instance, Piece __0)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("Patch_PoolSignPlace.Prefix", Number2,
                $"Patch_PoolSignPlace.Prefix(__instance={__instance}, __0={__0})");
        }

        PoolSignPlacement.Tell(__instance, __0);
    } // __0: the parameter's name is not checked
}
