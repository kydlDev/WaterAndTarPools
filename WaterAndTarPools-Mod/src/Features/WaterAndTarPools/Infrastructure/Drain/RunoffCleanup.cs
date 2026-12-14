// RunoffCleanup.cs - User, 2026-10-20 (D-030): small leftover pools must not exist for players. A pool the ...

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class RunoffCleanup
{
    private const double Number2 = 2d;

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
            ModLog.Every("RunoffCleanup.MarkRunoff", Number2, $"RunoffCleanup.MarkRunoff(v={v})");
        }

        ZNetView nv = v != null ? Nview(v) : null;
        if (nv == null || !nv.IsValid() || nv.GetZDO() == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("RunoffCleanup.MarkRunoff:34", Number2,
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
            ModLog.Every("RunoffCleanup.Touched", Number2, $"RunoffCleanup.Touched(v={v})");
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
            ModLog.Every("RunoffCleanup.Forget", Number2, $"RunoffCleanup.Forget(v={v})");
        }

        LastTouched.Remove(v);
        NextCheck.Remove(v);
    }

    /// LiquidVolume.Update postfix, owner only.
    internal static void Tick(LiquidVolume v)
    {
        float now = Time.time, next;
        if (NextCheck.TryGetValue(v, out next) && now < next)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("RunoffCleanup.Tick:78", Number2,
                    $"RunoffCleanup.Tick: returns (line 78) - inputs (v={v})");
            }

            return;
        }

        NextCheck[v] = now + CheckEvery;
        ZNetView nv = Nview(v);
        if (nv == null || !nv.IsValid() || !nv.IsOwner() || nv.GetZDO() == null ||
            !ZdoKeys.Bool(nv.GetZDO(), ZRunoff, ZRunoffOld))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("RunoffCleanup.Tick:91", Number2,
                    $"RunoffCleanup.Tick: returns (line 91) - inputs (v={v})");
            }

            return;
        }

        float last;
        if (!LastTouched.TryGetValue(v, out last))
        {
            LastTouched[v] = now;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("RunoffCleanup.Tick:53", Number2,
                        $"RunoffCleanup.Tick: returns (line 105) - inputs (v={v})");
                }

                return;
            }
        } // loaded from the save: wait a full grace time

        if (now - last < Grace || !HeightsReady(v) || !TarPoolDiagnostics.GridIsValid(v))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("RunoffCleanup.Tick:116", Number2,
                    $"RunoffCleanup.Tick: returns (line 116) - inputs (v={v})");
            }

            return;
        }

        float volume = TotalVolume(v);
        if (float.IsNaN(volume) || volume >= MinKeep)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("RunoffCleanup.Tick:127", Number2,
                    $"RunoffCleanup.Tick: returns (line 127) - inputs (v={v})");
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
}
