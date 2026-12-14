// TarPoolPatches.cs - Harmony patches of TarPool (MIGRATION_DECISIONS A5: every patch lives in ...

using System.Diagnostics.CodeAnalysis;
using HarmonyLib;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Harmony patches of <c>TarPool</c> (MIGRATION_DECISIONS A5: every patch lives in Integrations/Harmony; the parent
///     is partial so private members stay reachable).
/// </summary>
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
[SuppressMessage("Major Code Smell",
    "S3218:Inner class members should not shadow outer class \"static\" or type members",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static partial class TarPool
{
    [HarmonyPatch(typeof(ZNetScene), "Awake")]
    private static class Patch_ZNetSceneAwake
    {
        private const double Number2 = 2d;

        private static void Postfix(ZNetScene __instance)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("Patch_ZNetSceneAwake.Postfix", Number2,
                    $"Patch_ZNetSceneAwake.Postfix(__instance={__instance})");
            }

            RegisterIn(__instance);
        }
    }
}
