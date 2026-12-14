// PoolTarget.cs - Which existing volume may receive a stroke (TarPool.FindVolume)

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>Which existing volume may receive a stroke (TarPool.FindVolume).</summary>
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
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class PoolTarget
{
    private const double Number2 = 2d;
    private const float Number0p05 = 0.05f;
    private const float Number1p5 = 1.5f;

    // User, 2026-10-20: tar poured into a hole dug ~28 m from a vanilla tar pit, walls built up from the hole's edge,
    // stopped at the edge of the ground. The vanilla pit's grid is 64 m wide, so it covered the hole and received the
    // tar - and walls only count for this mod's own pools, so the tar could not rise against them (it then ran off the
    // pit's grid). A vanilla pit now receives tar only where the landing point (or a cell next to it) already holds tar
    // = pouring back into the pit itself; anywhere else a pump tar pool takes it (made if needed), with walls. Second
    // user test (2026-10-20): the first strokes had already put tar into the hole as the PIT's tar, so 'has tar here'
    // kept choosing the pit. A vanilla pit also has to be close: its natural tar lies within about VanillaReach of its
    // centre.
    private const float VanillaReach = 16f;

    // An existing volume of this liquid with the point well inside its grid; the closest centre wins. Water is special:
    // only pools marked with this mod's ZDO flag may receive pumped water. Older test runs left many empty, unflagged
    // DTP_WaterPool2 instances overlapping the real pool; picking one silently made a pour disappear from the pool the
    // user expected to measure. Tar may still be deposited into vanilla tar pits.
    internal static LiquidVolume Find(Vector3 p, PumpLiquid liquid)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolTarget.Find", Number2, $"PoolTarget.Find(p={p}, liquid={liquid})");
        }

        LiquidVolume best = null;
        float bd = float.MaxValue;
        foreach (LiquidVolume v in TarPits.All)
        {
            if (v == null || TarPits.LiquidOf(v) != liquid)
            {
                continue;
            }

            if (!TarPoolDiagnostics.HasUsableGridGeometry(v))
            {
                continue;
            }

            Vector2 g = TarPits.ToGrid(v, p);
            if (!TarPits.InGrid(v, g) || !TarPits.Contains(v, p, Number1p5))
            {
                continue;
            }

            if (liquid == PumpLiquid.Water && !TarPits.IsPumpPool(v))
            {
                continue;
            }

            if (!TarPits.IsPumpPool(v) && !VanillaTakes(v, p))
            {
                continue; // a vanilla pit only when poured INTO its tar (see HasTarNear)
            }

            float d = (v.transform.position - p).sqrMagnitude;
            if (d < bd)
            {
                bd = d;
                best = v;
            }
        }

        {
            LiquidVolume find = best;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolTarget.Find:34", Number2, $"PoolTarget.Find: returns {find} (line 34)");
            }

            return find;
        }
    }

    internal static bool VanillaTakes(LiquidVolume v, Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolTarget.VanillaTakes", Number2, $"PoolTarget.VanillaTakes(v={v}, p={p})");
        }

        Vector3 c = v.transform.position;
        {
            bool vanillaTakes = new Vector2(p.x - c.x, p.z - c.z).magnitude <= VanillaReach && HasTarNear(v, p);
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolTarget.VanillaTakes:49", Number2,
                    $"PoolTarget.VanillaTakes: returns {vanillaTakes} (line 49)");
            }

            return vanillaTakes;
        }
    }

    internal static bool HasTarNear(LiquidVolume v, Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolTarget.HasTarNear", Number2, $"PoolTarget.HasTarNear(v={v}, p={p})");
        }

        Vector2 g = TarPits.ToGrid(v, p);
        int w = v.m_width, stride = w + 1, cx = Mathf.RoundToInt(g.x), cy = Mathf.RoundToInt(g.y);
        using (TarPits.Hold(v))
        {
            List<float> d = TarPits.Depths(v);
            if (d == null || d.Count < stride * stride)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PoolTarget.HasTarNear:60", Number2,
                        $"PoolTarget.HasTarNear: returns false (line 60) - inputs (v={v}, p={p})");
                }

                return false;
            }

            for (int y = cy - 1; y <= cy + 1; y++)
            {
                for (int x = cx - 1; x <= cx + 1; x++)
                {
                    if (x >= 0 && y >= 0 && x <= w && y <= w && d[y * stride + x] >= Number0p05)
                    {
                        if (RuleLog.IsOn())
                        {
                            ModLog.Every("PoolTarget.HasTarNear:63", Number2,
                                $"PoolTarget.HasTarNear: returns true (line 63) - inputs (v={v}, p={p})");
                        }

                        return true;
                    }
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolTarget.HasTarNear:65", Number2,
                    $"PoolTarget.HasTarNear: returns false (line 65) - inputs (v={v}, p={p})");
            }

            return false;
        }
    }
}
