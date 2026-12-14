// PoolFishPatches.cs - Harmony patches of PoolFish (MIGRATION_DECISIONS A5: every patch lives in ...

using System;
using System.Diagnostics.CodeAnalysis;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Harmony patches of <c>PoolFish</c> (MIGRATION_DECISIONS A5: every patch lives in Integrations/Harmony; the
///     parent is partial so private members stay reachable).
/// </summary>
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
[SuppressMessage("Major Code Smell",
    "S3218:Inner class members should not shadow outer class \"static\" or type members",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static partial class PoolFish
{
    [HarmonyPatch(typeof(Fish), "RandomizeWaypoint")]
    private static class Patch_RandomizeWaypoint
    {
        private const double Number25 = 2d;

        private static bool Prefix(Fish __instance, float timeNow, ref bool __result)
        {
            try
            {
                State st;
                if (__instance == null || WaterVol(__instance) != null || !States.TryGetValue(__instance, out st) ||
                    !st.InPool)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Patch_RandomizeWaypoint.Prefix:25", Number25,
                            $"Patch_RandomizeWaypoint.Prefix: returns true (line 25) - inputs " +
                            $"(__instance={__instance}, timeNow={timeNow}, __result={__result})");
                    }

                    return true;
                } // the game's code

                st.GameCalls++;
                __result = PickTarget(__instance, st, timeNow);
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Patch_RandomizeWaypoint.Prefix:28", Number25,
                            $"Patch_RandomizeWaypoint.Prefix: returns false (line 28) - inputs " +
                            $"(__instance={__instance}, timeNow={timeNow}, __result={__result})");
                    }

                    return false;
                }
            }
            catch (MissingFieldException e)
            {
                ModLog.Warn("PoolFish: a Fish field is missing in this game version (" + e.Message +
                            "), the game's own swim targets are used");
                return true;
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("PoolFish waypoint: " + e.Message + " (the game's own code runs)");
                }

                return true;
            }
        }
    }

    [HarmonyPatch(typeof(Fish), nameof(Fish.CustomFixedUpdate))]
    private static class Patch_FixedUpdate
    {
        private const double Number24 = 2d;
        private const float Number100002 = 10000f;

        private static void Prefix(Fish __instance)
        {
            try
            {
                if (__instance == null)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Patch_FixedUpdate.Prefix:42", Number24,
                            $"Patch_FixedUpdate.Prefix: returns (line 42) - inputs (__instance={__instance})");
                    }

                    return;
                }

                // T-46: NOT skipped when the fish has a WaterVolume: a pool on the coast lies inside the sea's water
                // trigger, which kept setting the fish's water level to the sea (~30 m, under the pool floor). A fish
                // over pump-pool water whose surface is higher belongs to the pool.
                State st = States.GetOrCreateValue(__instance);
                if (--st.Countdown <= 0)
                {
                    st.Countdown = RecheckEvery;
                    float surface;
                    string pool;
                    bool inPool = PoolSurface(__instance.transform.position, out surface, out pool);
                    // T-43: a fish touching a wall / the floor edge is briefly over a dry grid point; it only leaves
                    // after LeaveAfter misses in a row
                    if (!inPool && st.InPool && ++st.Misses < LeaveAfter)
                    {
                        inPool = true;
                        surface = st.Surface;
                        pool = st.Pool;
                    }
                    else if (inPool)
                    {
                        st.Misses = 0;
                    }
                    else
                    {
                        // nothing else to do for this case
                    }

                    if (inPool != st.InPool)
                    {
                        ModLog.Verbose("Fish " + __instance.name +
                                       (inPool
                                           ? " is in pump pool " + pool + ", water level " + surface.ToString("0.00")
                                           : " left pump pool " + st.Pool + ", handed back to the game") +
                                       " at " + __instance.transform.position.ToString("0.0"));
                    }

                    if (!inPool && st.InPool && Mathf.Approximately(InWater(__instance), st.Surface))
                    {
                        InWater(__instance) = -Number100002; // our level, not the game's: out of water again
                    }

                    st.InPool = inPool;
                    st.Surface = surface;
                    st.Pool = pool;
                    if (!inPool)
                    {
                        Rescue(__instance, st);
                    }
                }

                if (st.InPool && WaterVol(__instance) != null)
                {
                    WaterVol(__instance) = null;
                    st.SeaOverrides++;
                } // the pool, not the sea, decides

                if (st.InPool)
                {
                    InWater(__instance) = st.Surface;
                }

                if (st.InPool)
                {
                    DriveTarget(__instance, st);
                }
            }
            catch (MissingFieldException e)
            {
                ModLog.Warn("PoolFish: a Fish field is missing in this game version (" + e.Message +
                            "), fish in pools are not helped");
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("PoolFish: " + e.Message);
                }
            }
        }

        // T-44: the state line is written AFTER the fish's own update (the T-43 line was written before it and always
        // showed gravity on: the game's ZSyncTransform turns gravity back on every frame and the fish turns it off
        // again in its update).
        private static void Postfix(Fish __instance)
        {
            try
            {
                State st;
                if (__instance == null || !States.TryGetValue(__instance, out st) || !st.InPool)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Patch_FixedUpdate.Postfix:76", Number24,
                            $"Patch_FixedUpdate.Postfix: returns (line 76) - inputs (__instance={__instance})");
                    }

                    return;
                }

                KeepIn(__instance, st);
                if (Time.time < st.NextReport)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Patch_FixedUpdate.Postfix:78", Number24,
                            $"Patch_FixedUpdate.Postfix: returns (line 78) - inputs (__instance={__instance})");
                    }

                    return;
                }

                st.NextReport = Time.time + ReportEvery;
                if (st.Stops + st.Returns > 0)
                {
                    ModLog.Verbose("Fish " + __instance.name + " @" + __instance.GetInstanceID() + " held in " +
                                   st.Pool + ": stopped at the edge " + st.Stops + " steps, put back into the water " +
                                   st.Returns + "x");
                }

                st.Stops = 0;
                st.Returns = 0;
                Report(__instance, st);
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("PoolFish report: " + e.Message);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Fish), nameof(Fish.SetLiquidLevel))]
    private static class Patch_SetLiquidLevel
    {
        private const double Number23 = 2d;

        private static void Prefix(Fish __instance, ref float level, LiquidType type, ref Component liquidObj)
        {
            try
            {
                State st;
                if (__instance == null || type != LiquidType.Water || !States.TryGetValue(__instance, out st) ||
                    !st.InPool || level >= st.Surface)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Patch_SetLiquidLevel.Prefix:96", Number23,
                            $"Patch_SetLiquidLevel.Prefix: returns (line 96) - inputs (__instance={__instance}, " +
                            $"level={level}, type={type}, liquidObj={liquidObj})");
                    }

                    return;
                }

                if (!(liquidObj is WaterVolume) && liquidObj != null)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Patch_SetLiquidLevel.Prefix:97", Number23,
                            $"Patch_SetLiquidLevel.Prefix: returns (line 97) - inputs (__instance={__instance}, " +
                            $"level={level}, type={type}, liquidObj={liquidObj})");
                    }

                    return;
                } // a LiquidSurface (our pool's own trigger): the game's value is right

                level = st.Surface;
                liquidObj = null;
                st.SeaOverrides++;
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("PoolFish liquid level: " + e.Message);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Fish), "SwimDirection")]
    private static class Patch_SwimDirection
    {
        private const double Number22 = 2d;

        private static void Prefix(Fish __instance, ref bool avoidLand)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_SwimDirection.Prefix", Number22,
                    $"Patch_SwimDirection.Prefix(__instance={__instance}, avoidLand={avoidLand})");
            }

            if (!avoidLand || __instance == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_SwimDirection.Prefix:110", Number22,
                        $"Patch_SwimDirection.Prefix: returns (line 110) - inputs (__instance={__instance}, " +
                        $"avoidLand={avoidLand})");
                }

                return;
            }

            State st;
            if (States.TryGetValue(__instance, out st) && st.InPool && WaterVol(__instance) == null)
            {
                avoidLand = false;
                st.Flees++;
            }
        }
    }

    [HarmonyPatch(typeof(Fish), "GetWaterLevel")]
    private static class Patch_GetWaterLevel
    {
        private const float Number10000 = 10000f;
        private const double Number2 = 2d;

        private static void Postfix(Fish __instance, Vector3 point, ref float __result)
        {
            try
            {
                if (__instance == null || WaterVol(__instance) != null)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Patch_GetWaterLevel.Postfix:123", Number2,
                            $"Patch_GetWaterLevel.Postfix: returns (line 123) - inputs (__instance={__instance}, " +
                            $"point={point}, __result={__result})");
                    }

                    return;
                }

                State st;
                if (!States.TryGetValue(__instance, out st) || !st.InPool)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Patch_GetWaterLevel.Postfix:125", Number2,
                            $"Patch_GetWaterLevel.Postfix: returns (line 125) - inputs (__instance={__instance}, " +
                            $"point={point}, __result={__result})");
                    }

                    return;
                } // only fish we know are in a pool ask the pools

                st.LevelAsks++;
                float surface;
                string pool;
                var probe = new Vector3(point.x, st.Surface,
                    point.z); // waypoints carry a made-up y: test at the surface height
                bool wet = PoolSurface(probe, out surface, out pool);
                if (!wet)
                {
                    st.DryAsks++;
                }

                __result = wet
                    ? surface
                    : -Number10000; // outside the pool's water = dry (the fish does not swim there)
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("PoolFish water level: " + e.Message);
                }
            }
        }
    }
}
