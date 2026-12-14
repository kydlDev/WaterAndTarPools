// PoolVolumeHooks.cs - T-069: what the pools do on every liquid volume, hooked into DrainTarPit's ...

using System.Diagnostics.CodeAnalysis;
using DrainTarPit;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Visuals;
using static DrainTarPit.Drain.TarPits;
using static WaterAndTarPools.Drain.PoolFilms;
using static WaterAndTarPools.Drain.TarPitDeposit;
using static WaterAndTarPools.Drain.TarPitStats;
using static WaterAndTarPools.Drain.TarPitWalls;

namespace WaterAndTarPools.Drain;

/// <summary>
///     T-069: what the pools do on every liquid volume, hooked into DrainTarPit's LiquidVolume patches (PoolHooks): the
///     deposit RPC, deposits waiting for the grid, the ledger, runoff cleanup, the pump pool mesh, thin films; and the
///     walls pass after the game rewrote the ground heights.
/// </summary>
[SuppressMessage("Major Code Smell", "S3353:Unchanged local variables should be \"const\"",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static partial class PoolVolumeHooks
{
    private const double Number2 = 2d;

    /// Subscribes to DrainTarPit's volume events. Returns the number of handlers added.
    internal static int Install()
    {
        PoolHooks.VolumeRegister += Register;
        PoolHooks.VolumeUpdate += Update;
        PoolHooks.VolumeDestroyed += Destroyed;
        int hooks = 3;
        ModLog.Verbose(
            $"PoolVolumeHooks.Install: deposit RPC, per-frame pool work and clean-up hooked into DrainTarPit, " +
            $"returns {hooks}");
        return hooks;
    }

    private static void Register(LiquidVolume vol, ZNetView nv)
    {
        nv.Register<ZPackage>(RpcDeposit, (sender, pkg) => OnDepositRequest(vol, sender, pkg));
        ModLog.Verbose("PoolVolumeHooks: deposit RPC registered on '" + vol.name + "' @ " +
                       vol.transform.position.ToString("0"));
    }

    private static void Update(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolVolumeHooks.Update", Number2, $"PoolVolumeHooks.Update(v={v})");
        }

        if (PendingDeposits.Count > 0)
        {
            FlushDeposits(v);
        }

        if (TarPitLedger.Books.Count > 0)
        {
            TarPitLedger.Tick(v);
        }

        if (ZNetScene.instance != null)
        {
            RunoffCleanup.Tick(v);
        }

        if (v.m_liquidType == LiquidType.Tar && IsPumpPool(v))
        {
            PoolMesh.MarkPumpPool(v);
        }

        float shedAt;
        ShedTimers.TryGetValue(v, out shedAt);
        if (Time.time >= shedAt)
        {
            float dt = shedAt > 0f ? Mathf.Min(ShedInterval * 4f, Time.time - (shedAt - ShedInterval)) : ShedInterval;
            ShedTimers[v] = Time.time + ShedInterval;
            ShedFilms(v, dt);
        }
    }

    private static void Destroyed(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolVolumeHooks.Destroyed(v={v})");
        }

        Memos.Remove(v);
        PendingDeposits.Remove(v);
        ShedTimers.Remove(v);
        Budgets.Remove(v);
        TarPitLedger.Destroyed(v);
        RunoffCleanup.Forget(v);
        PoolMesh.Forget(v);
    }
}
