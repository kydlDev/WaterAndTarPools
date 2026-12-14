// PoolVolumeHooksPatches.cs - Harmony patches of PoolVolumeHooks (MIGRATION_DECISIONS A5: every patch lives in ...

using System;
using System.Diagnostics.CodeAnalysis;
using HarmonyLib;
using KydlCore.Common;
using WaterAndTarPools.Core;
using WaterAndTarPools.Debug;
using static DrainTarPit.Drain.TarPits;
using static WaterAndTarPools.Drain.TarPitWalls;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Harmony patches of <c>PoolVolumeHooks</c> (MIGRATION_DECISIONS A5: every patch lives in Integrations/Harmony;
///     the parent is partial so private members stay reachable).
/// </summary>
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
internal static partial class PoolVolumeHooks
{
    [HarmonyPatch(typeof(LiquidVolume), "UpdateHeights")]
    private static class Patch_UpdateHeights
    {
        // The game rewrites every ground height here (walls drop back to terrain) while the pool's worker thread keeps
        // stepping the simulation. Between that write and our wall pass one step could run over the rim and carry a lot
        // of liquid out through every wall cell (a step moves up to half the height difference). The pool's lock is
        // held from before the game's write until the wall pass is done (Monitor, same thread: prefix and finalizer).
        private static void Prefix(LiquidVolume __instance, out object __state)
        {
            __state = null;
            try
            {
                if (ModSettings.PoolWalls.Value && IsLiquid(__instance) && IsPumpPool(__instance))
                {
                    __state = Hold(__instance);
                }
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("UpdateHeights lock: " + e.Message);
                }
            }
        }

        private static void Finalizer(object __state)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Patch_UpdateHeights.Finalizer(__state={__state})");
            }

            var held = __state as IDisposable;
            if (held != null)
            {
                held.Dispose();
            }
        }

        private static void Postfix(LiquidVolume __instance)
        {
            try
            {
                FixMissedHeights(__instance);
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("FixMissedHeights: " + e.Message);
                }
            }

            // A synthetic test tank (dtp ptest tank / shape / walls) owns its heights: real colliders under it are not
            // walls unless the test asks for them.
            bool synthetic = PoolTankTests.IsSynthetic(__instance, out bool realWalls);
            if (!synthetic || realWalls)
            {
                try
                {
                    ApplyWalls(__instance);
                }
                catch (Exception e)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Warn("ApplyWalls: " + e.Message);
                    }
                }
            }

            try
            {
                PoolTankTests.ApplySynthetic(__instance);
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("PoolTankTests.ApplySynthetic: " + e.Message);
                }
            }
        }
    }
}
