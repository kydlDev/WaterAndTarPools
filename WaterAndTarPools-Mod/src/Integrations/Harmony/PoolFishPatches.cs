// PoolFishPatches.cs - Harmony patches of PoolFish (MIGRATION_DECISIONS A5: every patch lives in ...

using System;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Harmony patches of <c>PoolFish</c> (MIGRATION_DECISIONS A5: every patch lives in Integrations/Harmony; the
///     parent is partial so private members stay reachable).
/// </summary>
internal static partial class PoolFish
{
    [HarmonyPatch(typeof(Fish), "RandomizeWaypoint")]
    internal static class Patch_RandomizeWaypoint
    {
        private const double Number25 = 2d;

        internal static bool Prefix(Fish __instance, float timeNow, ref bool __result)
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
    internal static class Patch_FixedUpdate
    {
        private const double Number24 = 2d;
        private const float Number100002 = 10000f;

        internal static void Prefix(Fish __instance)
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

                Drive(__instance);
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

        // T-46: NOT skipped when the fish has a WaterVolume: a pool on the coast lies inside the sea's water trigger,
        // which kept setting the fish's water level to the sea (~30 m, under the pool floor). A fish over pump-pool
        // water whose surface is higher belongs to the pool.
        private static void Drive(Fish fish)
        {
            State st = States.GetOrCreateValue(fish);
            if (--st.Countdown <= 0)
            {
                st.Countdown = RecheckEvery;
                Recheck(fish, st);
            }

            if (st.InPool && WaterVol(fish) != null)
            {
                WaterVol(fish) = null;
                st.SeaOverrides++;
            } // the pool, not the sea, decides

            if (st.InPool)
            {
                InWater(fish) = st.Surface;
                DriveTarget(fish, st);
            }

            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_FixedUpdate.Drive", Number24,
                    $"Patch_FixedUpdate.Drive: fish={fish.name}, inPool={st.InPool}, surface={st.Surface}");
            }
        }

        private static void Recheck(Fish fish, State st)
        {
            float surface;
            string pool;
            bool found = PoolSurface(fish.transform.position, out surface, out pool);
            // T-43: a fish touching a wall / the floor edge is briefly over a dry grid point; it only leaves after
            // LeaveAfter misses in a row
            bool grace = !found && st.InPool && ++st.Misses < LeaveAfter;
            if (found)
            {
                st.Misses = 0;
            }

            if (grace)
            {
                surface = st.Surface;
                pool = st.Pool;
            }

            bool inPool = found || grace;
            Announce(fish, st, inPool, surface, pool);
            ReleaseWater(fish, st, inPool);
            st.InPool = inPool;
            st.Surface = surface;
            st.Pool = pool;
            if (!inPool)
            {
                Rescue(fish, st);
            }

            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_FixedUpdate.Recheck", Number24,
                    $"Patch_FixedUpdate.Recheck: fish={fish.name}, inPool={inPool}, misses={st.Misses}");
            }
        }

        /// Hands the water level back to the game when the fish has just left our pool.
        private static void ReleaseWater(Fish fish, State st, bool inPool)
        {
            bool release = !inPool && st.InPool && Mathf.Approximately(InWater(fish), st.Surface);
            if (release)
            {
                InWater(fish) = -Number100002; // our level, not the game's: out of water again
            }

            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_FixedUpdate.ReleaseWater", Number24,
                    $"Patch_FixedUpdate.ReleaseWater: fish={fish.name}, release={release}, inPool={inPool}");
            }
        }

        /// Logs a fish that entered or left a pump pool.
        private static void Announce(Fish fish, State st, bool inPool, float surface, string pool)
        {
            if (inPool != st.InPool)
            {
                string what = inPool
                    ? " is in pump pool " + pool + ", water level " + surface.ToString("0.00")
                    : " left pump pool " + st.Pool + ", handed back to the game";
                ModLog.Verbose("Fish " + fish.name + what + " at " + fish.transform.position.ToString("0.0"));
            }

            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_FixedUpdate.Announce", Number24,
                    $"Patch_FixedUpdate.Announce: fish={fish.name}, inPool={inPool}, was={st.InPool}");
            }
        }

        // T-44: the state line is written AFTER the fish's own update (the T-43 line was written before it and always
        // showed gravity on: the game's ZSyncTransform turns gravity back on every frame and the fish turns it off
        // again in its update).
        internal static void Postfix(Fish __instance)
        {
            try
            {
                State st = null;
                bool track = __instance != null && States.TryGetValue(__instance, out st) && st.InPool;
                if (track)
                {
                    KeepIn(__instance, st);
                    if (Time.time >= st.NextReport)
                    {
                        ReportNow(__instance, st);
                    }
                }

                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_FixedUpdate.Postfix:76", Number24,
                        $"Patch_FixedUpdate.Postfix: track={track} (__instance={__instance})");
                }
            }
            catch (Exception e)
            {
                ModLog.Warn("PoolFish report: " + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void ReportNow(Fish fish, State st)
        {
            st.NextReport = Time.time + ReportEvery;
            if (st.Stops + st.Returns > 0)
            {
                ModLog.Verbose("Fish " + fish.name + " @" + fish.GetInstanceID() + " held in " +
                               st.Pool + ": stopped at the edge " + st.Stops + " steps, put back into the water " +
                               st.Returns + "x");
            }

            st.Stops = 0;
            st.Returns = 0;
            Report(fish, st);
        }
    }

    [HarmonyPatch(typeof(Fish), nameof(Fish.SetLiquidLevel))]
    internal static class Patch_SetLiquidLevel
    {
        private const double Number23Local = 2d;

        internal static void Prefix(Fish __instance, ref float level, LiquidType type, ref Component liquidObj)
        {
            try
            {
                State st = null;
                bool tracked = __instance != null && type == LiquidType.Water &&
                               States.TryGetValue(__instance, out st);
                bool ours = tracked && st.InPool && level < st.Surface;
                bool ownTrigger = !(liquidObj is WaterVolume) && liquidObj != null; // a LiquidSurface: game is right
                if (ours && !ownTrigger)
                {
                    level = st.Surface;
                    liquidObj = null;
                    st.SeaOverrides++;
                }

                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_SetLiquidLevel.Prefix:96", Number23Local,
                        $"Patch_SetLiquidLevel.Prefix: ours={ours}, ownTrigger={ownTrigger}, level={level}, " +
                        $"type={type}, liquidObj={liquidObj}");
                }
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("PoolFish liquid level: " + e.GetType().Name + ": " + e.Message);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Fish), "SwimDirection")]
    internal static class Patch_SwimDirection
    {
        private const double Number22Local = 2d;

        internal static void Prefix(Fish __instance, ref bool avoidLand)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_SwimDirection.Prefix", Number22Local,
                    $"Patch_SwimDirection.Prefix(__instance={__instance}, avoidLand={avoidLand})");
            }

            if (!avoidLand || __instance == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_SwimDirection.Prefix:110", Number22Local,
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
    internal static class Patch_GetWaterLevel
    {
        private const float Number10000Local = 10000f;
        private const double Number2Local = 2d;

        internal static void Postfix(Fish __instance, Vector3 point, ref float __result)
        {
            try
            {
                if (__instance == null || WaterVol(__instance) != null)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Patch_GetWaterLevel.Postfix:123", Number2Local,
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
                        ModLog.Every("Patch_GetWaterLevel.Postfix:125", Number2Local,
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
                    : -Number10000Local; // outside the pool's water = dry (the fish does not swim there)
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
