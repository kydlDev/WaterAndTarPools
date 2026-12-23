// PoolTarget.cs - Which existing volume may receive a stroke (TarPool.FindVolume)

using System.Collections.Generic;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>Which existing volume may receive a stroke (TarPool.FindVolume).</summary>
internal static class PoolTarget
{
    private const double LogSeconds = 2d;
    private const float WetDepth = 0.05f;
    private const float EdgeMargin = 1.5f;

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
            ModLog.Every("PoolTarget.Find", LogSeconds, $"PoolTarget.Find(p={p}, liquid={liquid})");
        }

        LiquidVolume best = null;
        float bd = float.MaxValue;
        foreach (LiquidVolume v in TarPits.All)
        {
            if (!IsCandidate(v, p, liquid))
            {
                continue;
            }

            float d = (v.transform.position - p).sqrMagnitude;
            if (d < bd)
            {
                bd = d;
                best = v;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolTarget.Find:34", LogSeconds, $"PoolTarget.Find: returns {best} (p={p}, liquid={liquid})");
        }

        return best;
    }

    private static bool IsCandidate(LiquidVolume v, Vector3 p, PumpLiquid liquid)
    {
        bool ok = v != null && TarPits.LiquidOf(v) == liquid && TarPoolDiagnostics.HasUsableGridGeometry(v);
        ok = ok && TarPits.InGrid(v, TarPits.ToGrid(v, p)) && TarPits.Contains(v, p, EdgeMargin);
        ok = ok && (liquid != PumpLiquid.Water || TarPits.IsPumpPool(v));
        ok = ok && (TarPits.IsPumpPool(v) || VanillaTakes(v, p)); // a vanilla pit only when poured INTO its tar
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolTarget.IsCandidate", LogSeconds, $"PoolTarget.IsCandidate: returns {ok} (v={v}, p={p})");
        }

        return ok;
    }

    internal static bool VanillaTakes(LiquidVolume v, Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolTarget.VanillaTakes", LogSeconds, $"PoolTarget.VanillaTakes(v={v}, p={p})");
        }

        Vector3 c = v.transform.position;
        {
            bool vanillaTakes = new Vector2(p.x - c.x, p.z - c.z).magnitude <= VanillaReach && HasTarNear(v, p);
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolTarget.VanillaTakes:49", LogSeconds,
                    $"PoolTarget.VanillaTakes: returns {vanillaTakes} (line 49)");
            }

            return vanillaTakes;
        }
    }

    internal static bool HasTarNear(LiquidVolume v, Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolTarget.HasTarNear", LogSeconds, $"PoolTarget.HasTarNear(v={v}, p={p})");
        }

        Vector2 g = TarPits.ToGrid(v, p);
        int w = v.m_width, stride = w + 1, cx = Mathf.RoundToInt(g.x), cy = Mathf.RoundToInt(g.y);
        bool near = false;
        using (TarPits.Hold(v))
        {
            List<float> d = TarPits.Depths(v);
            near = d != null && d.Count >= stride * stride && AnyDeepAround(d, new Vector2Int(cx, cy), w);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolTarget.HasTarNear:65", LogSeconds, $"PoolTarget.HasTarNear: returns {near} (v={v}, " +
                                                                 $"p={p})");
        }

        return near;
    }

    private static bool AnyDeepAround(List<float> d, Vector2Int c, int w)
    {
        int stride = w + 1;
        bool found = false;
        for (int y = c.y - 1; y <= c.y + 1 && !found; y++)
        {
            for (int x = c.x - 1; x <= c.x + 1 && !found; x++)
            {
                found = HeightField.InGrid(x, y, w) && d[y * stride + x] >= WetDepth;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolTarget.AnyDeepAround", LogSeconds, $"PoolTarget.AnyDeepAround: returns {found} (c={c})");
        }

        return found;
    }
}
