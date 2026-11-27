using System.Collections.Generic;
using DrainTarPit;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Signs;
using WaterAndTarPools.Ui;
using WaterAndTarPools.Visuals;
using static DrainTarPit.Drain.TarPits;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
/// User, 2026-10-20 (D-030): small leftover pools must not exist for players. A pool the RUNOFF made (liquid that ran on over the edge of another
/// pool's grid, TarPool.Continue) is marked in its ZDO; when such a pool still holds less than MinKeep a while after the last liquid reached it,
/// it is removed (its characters released first) - the liquid in it "vanished at the ground" (D-029). Pools a player poured into are never
/// removed here. Pools made before this mark existed are not marked: `dtp cleanpools small [m3]` removes those by hand.
/// </summary>
internal static class RunoffCleanup
{
    public const string ZRunoff = "DTP_runoff", ZRunoffOld = "TPD_runoff";       // ZDO flag: made by runoff, may be removed when (almost) empty
    public const float MinKeep = 1f;                  // m3: a runoff pool with less than this is removed
    public const float Grace = 60f;                   // s after the last deposit into it (the game spreads / settles the liquid first)
    const float CheckEvery = 5f;

    static readonly Dictionary<LiquidVolume, float> LastTouched = new Dictionary<LiquidVolume, float>();
    static readonly Dictionary<LiquidVolume, float> NextCheck = new Dictionary<LiquidVolume, float>();

    internal static void MarkRunoff(LiquidVolume v)
    {
        if (RuleLog.IsOn()) ModLog.Every("RunoffCleanup.MarkRunoff", 2d, $"RunoffCleanup.MarkRunoff(v={v})");
        var nv = v != null ? Nview(v) : null;
        if (nv == null || !nv.IsValid() || nv.GetZDO() == null) { if (RuleLog.IsOn()) ModLog.Every("RunoffCleanup.MarkRunoff:34", 2d, $"RunoffCleanup.MarkRunoff: returns (line 34) - inputs (v={v})"); return; }
        nv.GetZDO().Set(ZRunoff, true);
        LastTouched[v] = Time.time;
    }

    /// DepositLocal: liquid reached `v` (resets the grace time).
    internal static void Touched(LiquidVolume v) { if (v != null) LastTouched[v] = Time.time; }

    internal static void Forget(LiquidVolume v) { LastTouched.Remove(v); NextCheck.Remove(v); }

    /// LiquidVolume.Update postfix, owner only.
    internal static void Tick(LiquidVolume v)
    {
        float now = Time.time, next;
        if (NextCheck.TryGetValue(v, out next) && now < next) { if (RuleLog.IsOn()) ModLog.Every("RunoffCleanup.Tick:48", 2d, $"RunoffCleanup.Tick: returns (line 48) - inputs (v={v})"); return; }
        NextCheck[v] = now + CheckEvery;
        var nv = Nview(v);
        if (nv == null || !nv.IsValid() || !nv.IsOwner() || nv.GetZDO() == null || !ZdoKeys.Bool(nv.GetZDO(), ZRunoff, ZRunoffOld)) { if (RuleLog.IsOn()) ModLog.Every("RunoffCleanup.Tick:51", 2d, $"RunoffCleanup.Tick: returns (line 51) - inputs (v={v})"); return; }
        float last;
        if (!LastTouched.TryGetValue(v, out last)) { LastTouched[v] = now; { if (RuleLog.IsOn()) ModLog.Every("RunoffCleanup.Tick:53", 2d, $"RunoffCleanup.Tick: returns (line 53) - inputs (v={v})"); return; } }     // loaded from the save: wait a full grace time
        if (now - last < Grace || !HeightsReady(v) || !TarPoolDiagnostics.GridIsValid(v)) { if (RuleLog.IsOn()) ModLog.Every("RunoffCleanup.Tick:54", 2d, $"RunoffCleanup.Tick: returns (line 54) - inputs (v={v})"); return; }
        float volume = TotalVolume(v);
        if (float.IsNaN(volume) || volume >= MinKeep) { if (RuleLog.IsOn()) ModLog.Every("RunoffCleanup.Tick:56", 2d, $"RunoffCleanup.Tick: returns (line 56) - inputs (v={v})"); return; }
        foreach (var l in TarPitTracking.ReleaseAll(v)) ModLog.Info("Runoff pool " + v.name + ": " + l);
        ModLog.Info("Runoff pool " + v.name + " @ " + v.transform.position.ToString("0") + " removed: it kept only " + volume.ToString("0.00") +
            " m3 (< " + MinKeep + " m3) - the runoff vanished at the ground");
        Forget(v);
        ZNetScene.instance.Destroy(v.gameObject);
    }
}
