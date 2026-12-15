// PoolDebug.cs - Debug and test doors of the pools (split from DrainTarPit's TarPitDebug, T-069): junk ...

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPits;
using static DrainTarPit.Drain.TarPitTracking;
using static WaterAndTarPools.Drain.TarPitStats;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Debug and test doors of the pools (split from DrainTarPit's TarPitDebug, T-069): junk pool removal, empty /
///     mesh-dirty buttons, the narrow doors for `dtp ptest` and the save / reload numbers.
/// </summary>
internal static partial class PoolDebug
{
    private const int Number31 = 31;
    private const double Number2 = 2d;
    private const float Number0p05 = 0.05f;
    private const double Epsilon0p001 = 0.001d;

    private static readonly Type TZdoVars = AccessTools.TypeByName("ZDOVars");

    private static readonly FieldInfo FLiquidDataHash =
        TZdoVars != null ? AccessTools.Field(TZdoVars, "s_liquidData") : null;

    private static readonly MethodInfo MGetBytes =
        AccessTools.Method(typeof(ZDO), "GetByteArray", new[] { typeof(int), typeof(byte[]) });

    /// Console `dtp cleanpools`: remove only empty, valid, unflagged water pools. Pump pools are always retained;
    /// populated or unverifiable non-pump water volumes are retained as a safety measure. Each water candidate gets an
    /// explicit KEEP / REMOVE_REQUESTED decision in the console and log.
    internal static List<string> RemoveJunkPools()
    {
        var report = new List<string>();
        int deadRefs = 0;
        var tally = new CleanTally();

        // An OnDestroy hook normally removes these; prune any destroyed Unity objects that remain in the registry.
        for (int i = All.Count - 1; i >= 0; i--)
        {
            if (All[i] == null)
            {
                All.RemoveAt(i);
                deadRefs++;
            }
        }

        if (deadRefs > 0)
        {
            report.Add("dtp cleanpools: pruned " + deadRefs + " destroyed/null registry reference(s)");
        }

        if (ZNetScene.instance == null)
        {
            report.Add("dtp cleanpools: ABORTED — no ZNetScene; no pool instances were destroyed");
            {
                List<string> removeJunkPools = report;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolDebug.RemoveJunkPools: returns {removeJunkPools} (line 64)");
                }

                return removeJunkPools;
            }
        }

        foreach (LiquidVolume v in new List<LiquidVolume>(All))
        {
            if (v == null || v.m_liquidType != LiquidType.Water)
            {
                continue;
            }

            tally.WaterCandidates++;
            CleanOne(v, report, tally);
        }

        report.Add("dtp cleanpools summary: waterCandidates=" + tally.WaterCandidates +
                   " removeRequests=" + tally.Requested +
                   " retainedPumpPools=" + tally.RetainedPump +
                   " retainedPopulated=" + tally.RetainedPopulated + " retainedUnsafe=" + tally.RetainedUnsafe +
                   " prunedDeadRegistryRefs=" + deadRefs +
                   ". REMOVE_REQUESTED means destruction was submitted to ZNetScene; confirm disappearance with dtp " +
                   "pits.");
        {
            List<string> removeJunkPoolsResult = report;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolDebug.RemoveJunkPools: returns {removeJunkPoolsResult} (line 183)");
            }

            return removeJunkPoolsResult;
        }
    }

    private sealed class CleanTally
    {
        internal int WaterCandidates, Requested, RetainedPump, RetainedPopulated, RetainedUnsafe;

        internal CleanTally()
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("CleanTally.CleanTally", Number31,
                    $"CleanTally.CleanTally: waterCandidates={WaterCandidates}, requested={Requested}");
            }
        }
    }

    /// One water pool of `dtp cleanpools`: decides KEEP or REMOVE_REQUESTED and writes the report line.
    private static void CleanOne(LiquidVolume v, List<string> report, CleanTally tally)
    {
        string id = "poolId=" + v.GetInstanceID() + " name=\"" + v.name + "\" pos=" +
                    v.transform.position.ToString("0.0");
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.CleanOne: pool {id}");
        }

        try
        {
            string keep = KeepReason(v, tally, out float volume);
            if (keep != null)
            {
                report.Add("dtp cleanpools: KEEP " + id + " reason=" + keep);
                ModLog.Verbose($"PoolDebug.CleanOne: returns after KEEP reason={keep} (pool {id})");
                return;
            }

            ZNetView nv = Nview(v);
            nv.ClaimOwnership();
            ZNetScene.instance.Destroy(v.gameObject);
            tally.Requested++;
            report.Add("dtp cleanpools: REMOVE_REQUESTED " + id +
                       " reason=unflagged water pool, valid grid, measured " +
                       volume.ToString("0.000", CultureInfo.InvariantCulture) + " m3");
        }
        catch (Exception e)
        {
            tally.RetainedUnsafe++;
            report.Add("dtp cleanpools: KEEP " + id + " reason=exception before safe removal: " + e.GetType().Name +
                       ": " + e.Message);
            if (RuleLog.IsOn())
            {
                ModLog.Warn("RemoveJunkPools: " + e);
            }
        }
    }

    /// Why a pool must be kept (null = safe to remove); counts the reason in the tally.
    private static string KeepReason(LiquidVolume v, CleanTally tally, out float volume)
    {
        volume = 0f;
        string reason = null;
        ZNetView nv = Nview(v);
        if (IsPumpPool(v))
        {
            tally.RetainedPump++;
            reason = "valid pump-pool flag; cleanup never removes pump pools";
        }
        else if (nv == null || !nv.IsValid() || nv.GetZDO() == null)
        {
            tally.RetainedUnsafe++;
            reason = "missing/invalid ZNetView or ZDO; cannot destroy safely";
        }
        else if (!TarPoolDiagnostics.GridIsValid(v))
        {
            tally.RetainedUnsafe++;
            reason = "grid is invalid/uninitialized; emptiness cannot be verified";
        }
        else
        {
            reason = VolumeReason(v, tally, out volume);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.KeepReason: returns {reason ?? "none"} (volume={volume})");
        }

        return reason;
    }

    private static string VolumeReason(LiquidVolume v, CleanTally tally, out float volume)
    {
        float? measured = MeasureVolume(v);
        volume = measured ?? 0f;
        string reason = null;
        if (measured == null)
        {
            tally.RetainedUnsafe++;
            reason = "volume could not be safely measured";
        }
        else if (volume > Number0p05)
        {
            tally.RetainedPopulated++;
            reason = "contains " + volume.ToString("0.000", CultureInfo.InvariantCulture) +
                     " m3 (threshold 0.050 m3)";
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.VolumeReason: returns {reason ?? "none"} (measured={measured})");
        }

        return reason;
    }

    /// The liquid volume in m3, or null when the grid cannot be read safely.
    private static float? MeasureVolume(LiquidVolume v)
    {
        float? result = null;
        using (Hold(v))
        {
            List<float> d = Depths(v);
            long expected = (v.m_width + 1L) * (v.m_width + 1L);
            if (d != null && expected > 0 && expected <= int.MaxValue && d.Count >= expected)
            {
                result = SafeTotal(d, (int)expected, v.m_scale);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.MeasureVolume: returns {result} (pool {v.GetInstanceID()})");
        }

        return result;
    }

    /// The liquid volume of the first `count` depths (m3); null when it is not a usable number.
    private static float? SafeTotal(List<float> d, int count, float scale)
    {
        double sum = 0d;
        for (int i = 0; i < count; i++)
        {
            sum += d[i];
        }

        double total = sum * scale * scale;
        bool usable = !double.IsNaN(total) && !double.IsInfinity(total) && total >= -Epsilon0p001;
        float? result = usable && total <= float.MaxValue ? (float)total : (float?)null;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.SafeTotal: returns {result} (count={count}, total={total})");
        }

        return result;
    }

    /// Console `dtp cleanpools small [m3]` (user, 2026-10-20): removes PUMP pools (water or tar) that hold less than
    /// `maxM3` (default 1 m3), e.g. the leftover runoff pools the old hop chains spawned along a shore. A pool with a
    /// valid grid and more liquid is never touched; characters it tracks are released first
    /// (TarPitTracking.ReleaseAll), so nobody is left swimming in a removed pool.
    internal static List<string> RemoveSmallPumpPools(float maxM3)
    {
        var report = new List<string>();
        int removed = 0, kept = 0;
        if (ZNetScene.instance == null)
        {
            report.Add("dtp cleanpools small: ABORTED - no ZNetScene");
        }
        else
        {
            foreach (LiquidVolume v in new List<LiquidVolume>(All))
            {
                if (v == null || !IsPumpPool(v))
                {
                    continue;
                }

                if (RemoveSmall(v, maxM3, report))
                {
                    removed++;
                }
                else
                {
                    kept++;
                }
            }

            report.Add("dtp cleanpools small summary: removed " + removed + ", kept " + kept +
                       " pump pool(s) (limit " + maxM3.ToString("0.###", CultureInfo.InvariantCulture) +
                       " m3). Confirm with dtp pits.");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.RemoveSmallPumpPools: returns {report.Count} line(s) " +
                           $"(removed={removed}, kept={kept})");
        }

        return report;
    }

    /// Removes one small pump pool and says why in `report`; true = the removal was requested.
    private static bool RemoveSmall(LiquidVolume v, float maxM3, List<string> report)
    {
        CultureInfo inv = CultureInfo.InvariantCulture;
        bool removed = false;
        string id = "poolId=" + v.GetInstanceID() + " name=\"" + v.name + "\" pos=" +
                    v.transform.position.ToString("0.0");
        try
        {
            ZNetView nv = Nview(v);
            bool ready = nv != null && nv.IsValid() && TarPoolDiagnostics.GridIsValid(v);
            float volume = ready ? TotalVolume(v) : float.NaN;
            if (!ready)
            {
                report.Add("dtp cleanpools small: KEEP " + id +
                           " reason=no valid ZNetView / grid, volume not verifiable");
            }
            else if (float.IsNaN(volume) || volume >= maxM3)
            {
                report.Add("dtp cleanpools small: KEEP " + id + " holds " + volume.ToString("0.000", inv) + " m3");
            }
            else
            {
                foreach (string l in ReleaseAll(v))
                {
                    ModLog.Info("Pool " + v.name + ": " + l);
                }

                nv.ClaimOwnership();
                ZNetScene.instance.Destroy(v.gameObject);
                removed = true;
                report.Add("dtp cleanpools small: REMOVE_REQUESTED " + id + " held " + volume.ToString("0.000", inv) +
                           " m3 (< " + maxM3.ToString("0.###", inv) + ")");
            }
        }
        catch (Exception e)
        {
            report.Add("dtp cleanpools small: KEEP " + id + " reason=" + e.GetType().Name + ": " + e.Message);
            ModLog.Warn($"PoolDebug.RemoveSmall: keeping {id} after {e.GetType().FullName}: {e.Message}");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.RemoveSmall: returns {removed} ({id})");
        }

        return removed;
    }

    /// Test button: removes all the liquid from a pool (owner only).
    internal static bool DebugEmpty(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.DebugEmpty(v={v})");
        }

        ZNetView nv = Nview(v);
        if (v == null || nv == null || !nv.IsValid() || !nv.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolDebug.DebugEmpty: returns false (line 290) - inputs (v={v})");
            }

            return false;
        }

        List<float> d = Depths(v);
        using (Hold(v))
        {
            for (int i = 0; i < d.Count; i++)
            {
                d[i] = 0f;
            }

            FDirty.SetValue(v, true);
            FNeedsSaving.SetValue(v, true);
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolDebug.DebugEmpty: returns true (line 311) - inputs (v={v})");
            }

            return true;
        }
    }

    /// Editor button "Empty pool at crosshair" (user, 2026-10-20): empties the PUMP pool (tar or water) whose grid
    /// holds the
    /// point the crosshair hits;
    /// the closest centre wins where grids overlap. Vanilla tar pits are never emptied here. Takes the ownership first,
    /// so it works in multiplayer.
    internal static string EmptyPumpPoolAt(Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.EmptyPumpPoolAt(p={p})");
        }

        LiquidVolume best = ClosestPumpPool(p);
        string result;
        ZNetView nv = best == null ? null : Nview(best);
        if (best == null)
        {
            result = "no pump pool (tar or water) covers the point the crosshair hits";
        }
        else if (nv == null || !nv.IsValid())
        {
            result = "the pool is not ready";
        }
        else
        {
            result = EmptyOwned(best, nv);
        }

        ModLog.Verbose($"PoolDebug.EmptyPumpPoolAt: returns {result} (p={p})");
        return result;
    }

    /// The pump pool whose grid holds p (the closest centre wins where grids overlap); null when none does.
    private static LiquidVolume ClosestPumpPool(Vector3 p)
    {
        LiquidVolume best = null;
        float bd = float.MaxValue;
        foreach (LiquidVolume v in All)
        {
            if (v == null || !IsPumpPool(v) || !InGrid(v, ToGrid(v, p)))
            {
                continue;
            }

            float dd = (v.transform.position - p).sqrMagnitude;
            if (dd < bd)
            {
                bd = dd;
                best = v;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.ClosestPumpPool: returns {best} (p={p}, distance2={bd})");
        }

        return best;
    }

    private static string EmptyOwned(LiquidVolume best, ZNetView nv)
    {
        nv.ClaimOwnership();
        float before = TotalVolume(best);
        string result = DebugEmpty(best)
            ? "emptied '" + best.name + "' @ " + best.transform.position.ToString("0") + ": " +
              before.ToString("0.00") + " m3 removed (remove the empty pool with dtp cleanpools small)"
            : "could not empty it (not the owner yet - try again)";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.EmptyOwned: returns {result} (before={before})");
        }

        return result;
    }

    /// Makes every loaded volume of this liquid rebuild its mesh (PoolMesh settings changed). Same flag the drain /
    /// deposit code sets after a depth change.
    internal static void MarkMeshDirty(LiquidType type)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolDebug.MarkMeshDirty", Number2, $"PoolDebug.MarkMeshDirty(type={type})");
        }

        foreach (LiquidVolume v in All)
        {
            if (v != null && v.m_liquidType == type)
            {
                FDirty.SetValue(v, true);
            }
        }
    }

    // --- test support (Debug/PoolTests.cs) --------------------------------------------------------------------------
    // Narrow doors for the in-game test harness (console `dtp ptest`); nothing in the normal game path uses them.
    internal static IDisposable Lock(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolDebug.Lock", Number2, $"PoolDebug.Lock(v={v})");
        }

        return Hold(v);
    }

    internal static List<float> DepthList(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolDebug.DepthList", Number2, $"PoolDebug.DepthList(v={v})");
        }

        return Depths(v);
    }

    internal static List<float> HeightList(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolDebug.HeightList", Number2, $"PoolDebug.HeightList(v={v})");
        }

        return Heights(v);
    }

    internal static bool Ready(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolDebug.Ready", Number2, $"PoolDebug.Ready(v={v})");
        }

        return HeightsReady(v);
    }

    internal static void MarkChanged(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolDebug.MarkChanged", Number2, $"PoolDebug.MarkChanged(v={v})");
        }

        FDirty.SetValue(v, true);
        FNeedsSaving.SetValue(v, true);
    }

    internal static Budget BudgetFor(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.BudgetFor(v={v})");
        }

        return BudgetOf(v);
    }
}
