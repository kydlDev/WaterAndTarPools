// TarPitDeposit.Part2.cs - more members of TarPitDeposit (class split: no class over 500 lines)

using System.Collections;
using System.Collections.Generic;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPitFlow;
using static DrainTarPit.Drain.TarPits;
using static WaterAndTarPools.Drain.TarPitFlood;
using static WaterAndTarPools.Drain.TarPitStats;

namespace WaterAndTarPools.Drain;

internal static partial class TarPitDeposit
{
    private static bool IsUsableVolume(float volume)
    {
        bool usable = !float.IsNaN(volume) && !float.IsInfinity(volume) && volume > 0f;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDeposit.IsUsableVolume: returns {usable} (volume={volume})");
        }

        return usable;
    }

    private static bool HasNaN(Vector3 at)
    {
        bool nan = float.IsNaN(at.x) || float.IsNaN(at.y) || float.IsNaN(at.z);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDeposit.HasNaN: returns {nan} (at={at})");
        }

        return nan;
    }

    private static bool CanFlush(LiquidVolume v, out List<Dep> q)
    {
        q = null;
        bool queued = PendingDeposits.Count > 0 && PendingDeposits.TryGetValue(v, out q) && HeightsReady(v);
        ZNetView nv = queued ? Nview(v) : null;
        bool owner = nv != null && nv.IsValid() && nv.IsOwner();
        if (RuleLog.IsOn())
        {
            ModLog.Every("Dep.CanFlush", Number2, $"Dep.CanFlush: returns {queued && owner} (v={v}, queued={queued})");
        }

        return queued && owner;
    }
}
