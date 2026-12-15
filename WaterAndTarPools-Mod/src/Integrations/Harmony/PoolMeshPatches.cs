// PoolMeshPatches.cs - Harmony patches of PoolMesh (MIGRATION_DECISIONS A5: every patch lives in ...

using System;
using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Visuals;

/// <summary>
///     Harmony patches of <c>PoolMesh</c> (MIGRATION_DECISIONS A5: every patch lives in Integrations/Harmony; the
///     parent is partial so private members stay reachable).
/// </summary>
internal static partial class PoolMesh
{
    [HarmonyPatch(typeof(LiquidVolume), "PrebuildMesh")]
    internal static class Patch_PrebuildMesh
    {
        private const int Number255 = 255;
        private const double Number22 = 2d;

        internal static void Prefix(LiquidVolume __instance, List<float> ___m_depths, List<float> ___m_heights)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_PrebuildMesh.Prefix", Number22,
                    $"Patch_PrebuildMesh.Prefix(__instance={__instance}, ___m_depths={___m_depths}, " +
                    $"___m_heights={___m_heights})");
            }

            _fixFor = null;
            if (!_enabled || (__instance.m_liquidType != LiquidType.Water && !PumpPools.ContainsKey(__instance)))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_PrebuildMesh.Prefix:24", Number22,
                        $"Patch_PrebuildMesh.Prefix: returns (line 34) - inputs (__instance={__instance}, " +
                        $"___m_depths={___m_depths}, ___m_heights={___m_heights})");
                }

                return;
            }

            try
            {
                _fixFor = __instance;
                Build(__instance, ___m_depths, ___m_heights);
            }
            catch (Exception e)
            {
                _fixFor = null;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose(
                        $"PoolMesh worker: mesh fix failed, the game's own mesh is " +
                        $"used: {e.GetType().FullName}: {e.Message}");
                }
            } // worker thread: RuleLog queues the line for the game thread (Plugin.LogFromAnyThread)
        }

        /// A dry point next to drawn liquid gets alpha 1 as well.
        private static void SolidifyEdge(List<float> d, List<Color32> c, int w)
        {
            int stride = w + 1;
            for (int y = 0; y < stride; y++)
            {
                for (int x = 0; x < stride; x++)
                {
                    int i = y * stride + x;
                    if (d[i] < DrawDepth && c[i].a != Number255 && NextToLiquid(d, x, y, w))
                    {
                        Color32 col = c[i];
                        col.a = Number255;
                        c[i] = col;
                    }
                }
            }

            if (RuleLog.IsOn())
            {
                RuleLog.Every("Patch_PrebuildMesh.SolidifyEdge", Number22, $"Patch_PrebuildMesh.SolidifyEdge: w={w}");
            }
        }

        private static bool NextToLiquid(List<float> d, int x, int y, int w)
        {
            int stride = w + 1;
            bool near = false;
            for (int dy = -1; dy <= 1 && !near; dy++)
            {
                for (int dx = -1; dx <= 1 && !near; dx++)
                {
                    int xx = x + dx, yy = y + dy;
                    bool inside = xx >= 0 && yy >= 0 && xx <= w && yy <= w;
                    near = inside && d[yy * stride + xx] >= DrawDepth;
                }
            }

            if (RuleLog.IsOn())
            {
                RuleLog.Every("Patch_PrebuildMesh.NextToLiquid", Number22,
                    $"Patch_PrebuildMesh.NextToLiquid: returns {near} (x={x}, y={y})");
            }

            return near;
        }

        // User, 2026-10-20 (tar pool seen from above: a see-through zig-zag band along the walls): the game gives a dry
        // grid point vertex alpha 0 and a wet one alpha 1, and the tar shader fades the quads between them - one cell
        // of half-transparent tar along every edge. A dry point next to drawn liquid (it is the one hidden in / under
        // the wall by the fix above) now gets alpha 1 too: the liquid is opaque up to the wall.
        internal static void Postfix(LiquidVolume __instance, List<float> ___m_depths, List<Color32> ___m_tempColors)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_PrebuildMesh.Postfix", Number22,
                    $"Patch_PrebuildMesh.Postfix(__instance={__instance}, ___m_depths={___m_depths}, " +
                    $"___m_tempColors={___m_tempColors})");
            }

            if (!ReferenceEquals(_fixFor, __instance) || ___m_depths == null || ___m_tempColors == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_PrebuildMesh.Postfix:35", Number22,
                        $"Patch_PrebuildMesh.Postfix: returns (line 76) - inputs (__instance={__instance}, " +
                        $"___m_depths={___m_depths}, ___m_tempColors={___m_tempColors})");
                }

                return;
            }

            try
            {
                int w = __instance.m_width, stride = w + 1, n = stride * stride;
                List<float> d = ___m_depths;
                List<Color32> c = ___m_tempColors;
                if (d.Count < n || c.Count < n)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Patch_PrebuildMesh.Postfix:40", Number22,
                            $"Patch_PrebuildMesh.Postfix: returns (line 93) - inputs (__instance={__instance}, " +
                            $"___m_depths={___m_depths}, ___m_tempColors={___m_tempColors})");
                    }

                    return;
                }

                SolidifyEdge(d, c, w);
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose(
                        $"PoolMesh worker: colour fix failed, the game's colours " +
                        $"stay: {e.GetType().FullName}: {e.Message}");
                }
            } // worker thread: RuleLog queues the line for the game thread (Plugin.LogFromAnyThread)
        }

        internal static void Finalizer()
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Patch_PrebuildMesh.Finalizer(): tick={Environment.TickCount}");
            }

            _fixFor = null;
        }
    }

    [HarmonyPatch(typeof(LiquidVolume), "CalcVertex")]
    internal static class Patch_CalcVertex
    {
        private const double Number2Local = 2d;

        internal static void Postfix(LiquidVolume __instance, int __0, int __1, bool __2, ref Vector3 __result)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_CalcVertex.Postfix", Number2Local,
                    $"Patch_CalcVertex.Postfix(__instance={__instance}, __0={__0}, __1={__1}, __2={__2}, " +
                    $"__result={__result})");
            }

            if (__2 || !ReferenceEquals(_fixFor, __instance))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_CalcVertex.Postfix:69", Number2Local,
                        $"Patch_CalcVertex.Postfix: returns (line 173) - inputs (__instance={__instance}, __0={__0}, " +
                        $"__1={__1}, __2={__2}, __result={__result})");
                }

                return;
            }

            float[] f = _fix;
            int i = __1 * (__instance.m_width + 1) + __0;
            if (f == null || i < 0 || i >= f.Length)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_CalcVertex.Postfix:72", Number2Local,
                        $"Patch_CalcVertex.Postfix: returns (line 187) - inputs (__instance={__instance}, __0={__0}, " +
                        $"__1={__1}, __2={__2}, __result={__result})");
                }

                return;
            }

            float y = f[i];
            if (!float.IsNaN(y))
            {
                __result.y = y;
            }
        }
    }
}
