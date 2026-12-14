// PoolDebug.cs - Debug and test doors of the pools (split from DrainTarPit's TarPitDebug, T-069): junk ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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
[SuppressMessage("Major Code Smell", "S138:Functions should not have too many lines of code",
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
internal static class PoolDebug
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
        int deadRefs = 0,
            waterCandidates = 0,
            requested = 0,
            retainedPump = 0,
            retainedPopulated = 0,
            retainedUnsafe = 0;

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

            waterCandidates++;
            string id = "poolId=" + v.GetInstanceID() + " name=\"" + v.name + "\" pos=" +
                        v.transform.position.ToString("0.0");
            try
            {
                if (IsPumpPool(v))
                {
                    retainedPump++;
                    report.Add("dtp cleanpools: KEEP " + id +
                               " reason=valid pump-pool flag; cleanup never removes pump pools");
                    continue;
                }

                ZNetView nv = Nview(v);
                if (nv == null || !nv.IsValid() || nv.GetZDO() == null)
                {
                    retainedUnsafe++;
                    report.Add("dtp cleanpools: KEEP " + id +
                               " reason=missing/invalid ZNetView or ZDO; cannot destroy safely");
                    continue;
                }

                if (!TarPoolDiagnostics.GridIsValid(v))
                {
                    retainedUnsafe++;
                    report.Add("dtp cleanpools: KEEP " + id +
                               " reason=grid is invalid/uninitialized; emptiness cannot be verified");
                    continue;
                }

                float volume = 0f;
                bool volumeValid = true;
                using (Hold(v))
                {
                    List<float> d = Depths(v);
                    long expected = (v.m_width + 1L) * (v.m_width + 1L);
                    if (d == null || expected <= 0 || expected > int.MaxValue || d.Count < expected)
                    {
                        volumeValid = false;
                    }
                    else
                    {
                        double sum = 0d;
                        for (int i = 0; i < expected; i++)
                        {
                            sum += d[i];
                        }

                        double total = sum * v.m_scale * v.m_scale;
                        if (double.IsNaN(total) || double.IsInfinity(total) || total < -Epsilon0p001 ||
                            total > float.MaxValue)
                        {
                            volumeValid = false;
                        }
                        else
                        {
                            volume = (float)total;
                        }
                    }
                }

                if (!volumeValid)
                {
                    retainedUnsafe++;
                    report.Add("dtp cleanpools: KEEP " + id + " reason=volume could not be safely measured");
                    continue;
                }

                if (volume > Number0p05)
                {
                    retainedPopulated++;
                    report.Add("dtp cleanpools: KEEP " + id + " reason=contains " +
                               volume.ToString("0.000", CultureInfo.InvariantCulture) + " m3 (threshold 0.050 m3)");
                    continue;
                }

                nv.ClaimOwnership();
                ZNetScene.instance.Destroy(v.gameObject);
                requested++;
                report.Add("dtp cleanpools: REMOVE_REQUESTED " + id +
                           " reason=unflagged water pool, valid grid, measured " +
                           volume.ToString("0.000", CultureInfo.InvariantCulture) + " m3");
            }
            catch (Exception e)
            {
                retainedUnsafe++;
                report.Add("dtp cleanpools: KEEP " + id + " reason=exception before safe removal: " + e.GetType().Name +
                           ": " + e.Message);
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("RemoveJunkPools: " + e);
                }
            }
        }

        report.Add("dtp cleanpools summary: waterCandidates=" + waterCandidates + " removeRequests=" + requested +
                   " retainedPumpPools=" + retainedPump +
                   " retainedPopulated=" + retainedPopulated + " retainedUnsafe=" + retainedUnsafe +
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

    /// Console `dtp cleanpools small [m3]` (user, 2026-10-20): removes PUMP pools (water or tar) that hold less than
    /// `maxM3` (default 1 m3), e.g. the leftover runoff pools the old hop chains spawned along a shore. A pool with a
    /// valid grid and more liquid is never touched; characters it tracks are released first
    /// (TarPitTracking.ReleaseAll), so nobody is left swimming in a removed pool.
    internal static List<string> RemoveSmallPumpPools(float maxM3)
    {
        var report = new List<string>();
        if (ZNetScene.instance == null)
        {
            report.Add("dtp cleanpools small: ABORTED - no ZNetScene");
            {
                List<string> removeSmallPumpPools = report;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolDebug.RemoveSmallPumpPools: returns {removeSmallPumpPools} (line 204)");
                }

                return removeSmallPumpPools;
            }
        }

        int removed = 0, kept = 0;
        CultureInfo inv = CultureInfo.InvariantCulture;
        foreach (LiquidVolume v in new List<LiquidVolume>(All))
        {
            if (v == null || !IsPumpPool(v))
            {
                continue;
            }

            string id = "poolId=" + v.GetInstanceID() + " name=\"" + v.name + "\" pos=" +
                        v.transform.position.ToString("0.0");
            try
            {
                ZNetView nv = Nview(v);
                if (nv == null || !nv.IsValid() || !TarPoolDiagnostics.GridIsValid(v))
                {
                    kept++;
                    report.Add("dtp cleanpools small: KEEP " + id +
                               " reason=no valid ZNetView / grid, volume not verifiable");
                    continue;
                }

                float volume = TotalVolume(v);
                if (float.IsNaN(volume) || volume >= maxM3)
                {
                    kept++;
                    report.Add("dtp cleanpools small: KEEP " + id + " holds " + volume.ToString("0.000", inv) + " m3");
                    continue;
                }

                foreach (string l in ReleaseAll(v))
                {
                    ModLog.Info("Pool " + v.name + ": " + l);
                }

                nv.ClaimOwnership();
                ZNetScene.instance.Destroy(v.gameObject);
                removed++;
                report.Add("dtp cleanpools small: REMOVE_REQUESTED " + id + " held " + volume.ToString("0.000", inv) +
                           " m3 (< " + maxM3.ToString("0.###", inv) + ")");
            }
            catch (Exception e)
            {
                kept++;
                report.Add("dtp cleanpools small: KEEP " + id + " reason=" + e.GetType().Name + ": " + e.Message);
                if (RuleLog.IsOn())
                {
                    ModLog.Warn(
                        $"PoolDebug.RemoveSmallPumpPools: keeping {id} after {e.GetType().FullName}: {e.Message}");
                }
            }
        }

        report.Add("dtp cleanpools small summary: removed " + removed + ", kept " + kept + " pump pool(s) (limit " +
                   maxM3.ToString("0.###", inv) + " m3). Confirm with dtp pits.");
        {
            List<string> removeSmallPumpPoolsResult = report;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolDebug.RemoveSmallPumpPools: returns {removeSmallPumpPoolsResult} (line 270)");
            }

            return removeSmallPumpPoolsResult;
        }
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

        if (best == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PoolDebug.EmptyPumpPoolAt: returns \"no pump pool (tar or water) covers the point the " +
                    $"crosshair hits\" (line 181) - inputs (p={p})");
            }

            return "no pump pool (tar or water) covers the point the crosshair hits";
        }

        ZNetView nv = Nview(best);
        if (nv == null || !nv.IsValid())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PoolDebug.EmptyPumpPoolAt: returns \"the pool is not ready\" (line 365) - inputs (p={p})");
            }

            return "the pool is not ready";
        }

        nv.ClaimOwnership();
        float before = TotalVolume(best);
        if (!DebugEmpty(best))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PoolDebug.EmptyPumpPoolAt: returns \"could not empty it (not the owner yet - try again)\" " +
                    $"(line 186) - inputs (p={p})");
            }

            return "could not empty it (not the owner yet - try again)";
        }

        {
            string emptyPumpPoolAt = "emptied '" + best.name + "' @ " + best.transform.position.ToString("0") + ": " +
                                     before.ToString("0.00") +
                                     " m3 removed (remove the empty pool with dtp cleanpools small)";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolDebug.EmptyPumpPoolAt: returns {emptyPumpPoolAt} (line 391)");
            }

            return emptyPumpPoolAt;
        }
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

    /// The numbers that show a save / reload cycle of the pool: the revision the volume believes it has loaded
    /// (m_lastDataRevision), the ZDO's own revision, and size + checksum of the depth data the game saved in the ZDO
    /// (-1 when it cannot be read).
    internal static void Revisions(LiquidVolume v, out long own, out long zdo, out int savedBytes, out int savedHash)
    {
        own = -1;
        zdo = -1;
        savedBytes = -1;
        savedHash = 0;
        try
        {
            if (FLastRev != null)
            {
                own = Convert.ToInt64(FLastRev.GetValue(v));
            }

            ZNetView nv = Nview(v);
            if (nv == null || !nv.IsValid())
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolDebug.Revisions: returns (line 476) - inputs (v={v})");
                }

                return;
            }

            ZDO z = nv.GetZDO();
            zdo = Convert.ToInt64(z.DataRevision);
            if (FLiquidDataHash == null || MGetBytes == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolDebug.Revisions: returns (line 488) - inputs (v={v})");
                }

                return;
            }

            byte[] bytes = MGetBytes.Invoke(z, new object[] { (int)FLiquidDataHash.GetValue(null), null }) as byte[];
            if (bytes == null)
            {
                savedBytes = 0;
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Verbose($"PoolDebug.Revisions: returns (line 501) - inputs (v={v})");
                    }

                    return;
                }
            }

            savedBytes = bytes.Length;
            int h = 17;
            for (int i = 0; i < bytes.Length; i++)
            {
                h = h * Number31 + bytes[i];
            }

            savedHash = h;
        }
        catch (Exception e)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn("Revisions: " + e.Message);
            }
        }
    }
}
