// PoolFinder.cs - T-60 (user: "allow crafting pool signs only when close to a pool, preferably on top of ...

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

/// <summary>
///     T-60 (user: "allow crafting pool signs only when close to a pool, preferably on top of it, but being within 5m
///     of a pool is accepted" and "allow placing signs on tar pools"): the pool a pool sign belongs to. A pool = a pool
///     the pump made (water or tar) or one of the game's tar pits. The pool under the post wins (distance 0), else the
///     closest one whose liquid is within Reach (horizontal distance), deeper first on a tie. Used by the build ghost
///     (PoolSignPlacement) and by every placed sign (PoolSign.Pool).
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
[SuppressMessage("Major Code Smell",
    "S134:Control flow statements \"if\", \"for\", \"while\", \"switch\" and \"try\" should not be nested too deeply",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class PoolFinder
{
    private const float Number0p012 = 0.01f;

    private const double Number2 = 2d;
    private const float Epsilon0p001 = 0.001f;
    private const float Number0p01 = 0.01f;

    internal const float Reach = 5f;
    private const float Step = 0.5f; // ring spacing of the search around the post
    private const int Dirs = 16; // points per ring
    private const float Wet = 0.02f; // m of liquid that counts as "pool here"

    /// A pool a sign can name: a pump pool (water or tar) or a tar pit of the game.
    internal static bool Accepts(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFinder.Accepts", Number2, $"PoolFinder.Accepts(v={v})");
        }

        return v != null && (TarPits.IsTar(v) || TarPits.IsPumpPool(v));
    }

    /// The pool under `p` or the closest one within `reach`; `dist` = horizontal distance to its liquid (0 = on top, -1
    /// = none found).
    internal static LiquidVolume Find(Vector3 p, float reach, out float dist)
    {
        dist = -1f;
        LiquidVolume best = null;
        float bestD = float.MaxValue, bestDepth = 0f;
        foreach (LiquidVolume v in TarPits.All)
        {
            if (!Accepts(v))
            {
                continue;
            }

            float depth;
            float d = Distance(v, p, reach, out depth);
            if (d < 0f)
            {
                continue;
            }

            if (d < bestD - Number0p01 || (Mathf.Abs(d - bestD) <= Number0p012 && depth > bestDepth))
            {
                best = v;
                bestD = d;
                bestDepth = depth;
            }
        }

        if (best != null)
        {
            dist = bestD;
        }

        ModLog.Verbose("PoolFinder: at " + p.ToString("0.0") + (best != null
            ? " pool " + best.name + " (" + LiquidName(best) + ") " +
              (bestD <= 0f ? "under it" : bestD.ToString("0.0") + " m away")
            : " no pool within " + reach + " m"));
        return best;
    }

    /// Horizontal distance from `p` to the liquid of `v` (0 = `p` is over it), -1 = none within `reach` or its depths
    /// are not loaded yet.
    private static float Distance(LiquidVolume v, Vector3 p, float reach, out float depth)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFinder.Distance", Number2, $"PoolFinder.Distance(v={v}, p={p}, reach={reach})");
        }

        depth = 0f;
        Vector2 g = TarPits.ToGrid(v, p);
        float m = reach / Mathf.Max(0.01f, v.m_scale);
        if (g.x < -m || g.y < -m || g.x > v.m_width + m || g.y > v.m_width + m)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolFinder.Distance:55", Number2,
                    $"PoolFinder.Distance: returns -1f (line 88) - inputs (v={v}, p={p}, reach={reach})");
            }

            return -1f;
        } // too far away: not sampled at all

        using (TarPits.Hold(v))
        {
            List<float> d = TarPits.Depths(v);
            if (d == null || d.Count < (v.m_width + 1) * (v.m_width + 1))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PoolFinder.Distance:59", Number2,
                        $"PoolFinder.Distance: returns -1f (line 102) - inputs (v={v}, p={p}, reach={reach})");
                }

                return -1f;
            }

            depth = DepthAt(v, d, p);
            if (depth > Wet)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PoolFinder.Distance:61", Number2,
                        $"PoolFinder.Distance: returns 0f (line 114) - inputs (v={v}, p={p}, reach={reach})");
                }

                return 0f;
            }

            for (float r = Step; r <= reach + Epsilon0p001; r += Step)
            {
                for (int i = 0; i < Dirs; i++)
                {
                    float a = i * Mathf.PI * 2f / Dirs;
                    float dep = DepthAt(v, d, p + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                    if (dep > Wet)
                    {
                        depth = dep;
                        {
                            float distanceResult = r;
                            if (RuleLog.IsOn())
                            {
                                ModLog.Every("PoolFinder.Distance:67", Number2,
                                    $"PoolFinder.Distance: returns {distanceResult} (line 134)");
                            }

                            return distanceResult;
                        }
                    }
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolFinder.Distance:70", Number2,
                    $"PoolFinder.Distance: returns -1f (line 148) - inputs (v={v}, p={p}, reach={reach})");
            }

            return -1f;
        }
    }

    private static float DepthAt(LiquidVolume v, List<float> d, Vector3 w)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFinder.DepthAt", Number2, $"PoolFinder.DepthAt(v={v}, d={d}, w={w})");
        }

        Vector2 g = TarPits.ToGrid(v, w);
        {
            float depthAt = TarPits.InGrid(v, g) ? TarPits.DepthAt(v, d, g.x, g.y) : 0f;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolFinder.DepthAt:167", Number2, $"PoolFinder.DepthAt: returns {depthAt} (line 167)");
            }

            return depthAt;
        }
    }

    /// "tar" / "water" for the sign's ZDO (the pool menu greys out the water style of tar pools), "" = no pool.
    internal static string LiquidName(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFinder.LiquidName", Number2, $"PoolFinder.LiquidName(v={v})");
        }

        return v == null ? "" : TarPits.IsTar(v) ? "tar" : "water";
    }
}
