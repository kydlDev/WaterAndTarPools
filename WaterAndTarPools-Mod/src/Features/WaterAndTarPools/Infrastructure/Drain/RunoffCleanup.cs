// RunoffCleanup.cs - User, 2026-10-20 (D-030): small leftover pools must not exist for players. A pool the ...

using System.Collections.Generic;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPits;

namespace WaterAndTarPools.Drain;

/// <summary>
///     User, 2026-10-20 (D-030): small leftover pools must not exist for players. A pool the RUNOFF made (liquid that
///     ran on over the edge of another pool's grid, TarPool.Continue) is marked in its ZDO; when such a pool still
///     holds less than MinKeep a while after the last liquid reached it, it is removed (its characters released first)
///     - the liquid in it "vanished at the ground" (D-029). Pools a player poured into are never removed here. Pools
///     made before this mark existed are not marked: `dtp cleanpools small [m3]` removes those by hand.
/// </summary>
internal static class RunoffCleanup
{
    private const double LogSeconds = 2d;

    internal const string
        ZRunoff = "DTP_runoff",
        ZRunoffOld = "TPD_runoff"; // ZDO flag: made by runoff, may be removed when (almost) empty

    internal const float MinKeep = 1f; // m3: a runoff pool with less than this is removed
    internal const float Grace = 60f; // s after the last deposit into it (the game spreads / settles the liquid first)
    private const float CheckEvery = 5f;

    private static readonly Dictionary<LiquidVolume, float> LastTouched = new();
    private static readonly Dictionary<LiquidVolume, float> NextCheck = new();

    internal static void MarkRunoff(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RunoffCleanup.MarkRunoff", LogSeconds, $"RunoffCleanup.MarkRunoff(v={v})");
        }

        ZNetView nv = v != null ? Nview(v) : null;
        if (nv == null || !nv.IsValid() || nv.GetZDO() == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("RunoffCleanup.MarkRunoff:34", LogSeconds,
                    $"RunoffCleanup.MarkRunoff: returns (line 43) - inputs (v={v})");
            }

            return;
        }

        nv.GetZDO().Set(ZRunoff, true);
        LastTouched[v] = Time.time;
    }

    /// DepositLocal: liquid reached `v` (resets the grace time).
    internal static void Touched(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RunoffCleanup.Touched", LogSeconds, $"RunoffCleanup.Touched(v={v})");
        }

        if (v != null)
        {
            LastTouched[v] = Time.time;
        }
    }

    internal static void Forget(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RunoffCleanup.Forget", LogSeconds, $"RunoffCleanup.Forget(v={v})");
        }

        LastTouched.Remove(v);
        NextCheck.Remove(v);
    }

    /// LiquidVolume.Update postfix, owner only.
    internal static void Tick(LiquidVolume v)
    {
        float volume;
        if (!DueForRemoval(v, Time.time, out volume))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("RunoffCleanup.Tick:78", LogSeconds,
                    $"RunoffCleanup.Tick: returns, not due (v={v}, volume={volume})");
            }

            return;
        }

        foreach (string l in TarPitTracking.ReleaseAll(v))
        {
            ModLog.Info("Runoff pool " + v.name + ": " + l);
        }

        ModLog.Info("Runoff pool " + v.name + " @ " + v.transform.position.ToString("0") + " removed: it kept only " +
                    volume.ToString("0.00") +
                    " m3 (< " + MinKeep + " m3) - the runoff vanished at the ground");
        Forget(v);
        ZNetScene.instance.Destroy(v.gameObject);
    }

    /// True when this is an owned runoff pool, past its grace time, holding less than MinKeep.
    private static bool DueForRemoval(LiquidVolume v, float now, out float volume)
    {
        volume = float.NaN;
        bool due = false;
        float next;
        bool waiting = NextCheck.TryGetValue(v, out next) && now < next;
        if (!waiting)
        {
            NextCheck[v] = now + CheckEvery;
            due = IsOwnedRunoff(v) && GraceOver(v, now);
            if (due)
            {
                volume = TotalVolume(v);
                due = !float.IsNaN(volume) && volume < MinKeep;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("RunoffCleanup.DueForRemoval", LogSeconds,
                $"RunoffCleanup.DueForRemoval: returns {due} (v={v}, waiting={waiting}, volume={volume})");
        }

        return due;
    }

    private static bool IsOwnedRunoff(LiquidVolume v)
    {
        ZNetView nv = Nview(v);
        bool notMine = nv == null || !nv.IsValid() || !nv.IsOwner();
        bool owned = !notMine && nv.GetZDO() != null && ZdoKeys.Bool(nv.GetZDO(), ZRunoff, ZRunoffOld);
        if (RuleLog.IsOn())
        {
            ModLog.Every("RunoffCleanup.IsOwnedRunoff", LogSeconds,
                $"RunoffCleanup.IsOwnedRunoff: returns {owned} (v={v})");
        }

        return owned;
    }

    /// Loaded from the save: wait a full grace time (the first call only starts the clock).
    private static bool GraceOver(LiquidVolume v, float now)
    {
        float last;
        bool over = false;
        if (!LastTouched.TryGetValue(v, out last))
        {
            LastTouched[v] = now;
        }
        else
        {
            over = now - last >= Grace && HeightsReady(v) && TarPoolDiagnostics.GridIsValid(v);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("RunoffCleanup.GraceOver", LogSeconds,
                $"RunoffCleanup.GraceOver: returns {over} (v={v}, now={now})");
        }

        return over;
    }
}
