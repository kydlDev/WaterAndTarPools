// TarPoolPatches.cs - Harmony patches of TarPool (MIGRATION_DECISIONS A5: every patch lives in ...

using HarmonyLib;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Harmony patches of <c>TarPool</c> (MIGRATION_DECISIONS A5: every patch lives in Integrations/Harmony; the parent
///     is partial so private members stay reachable).
/// </summary>
internal static partial class TarPool
{
    [HarmonyPatch(typeof(ZNetScene), "Awake")]
    internal static class Patch_ZNetSceneAwake
    {
        internal static void Postfix(ZNetScene __instance)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("Patch_ZNetSceneAwake.Postfix", LogSeconds,
                    $"Patch_ZNetSceneAwake.Postfix(__instance={__instance})");
            }

            RegisterIn(__instance);
        }
    }
}
