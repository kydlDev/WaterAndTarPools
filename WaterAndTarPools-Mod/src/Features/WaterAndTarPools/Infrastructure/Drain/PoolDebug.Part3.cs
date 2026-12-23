// PoolDebug.Part3.cs - more members of PoolDebug (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using KydlCore.Common;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPits;
using static WaterAndTarPools.Drain.TarPitStats;

namespace WaterAndTarPools.Drain;

internal static partial class PoolDebug
{
    // --- test support (Debug/PoolTests.cs) --------------------------------------------------------------------------
    // Narrow doors for the in-game test harness (console `dtp ptest`); nothing in the normal game path uses them.
    internal static IDisposable Lock(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolDebug.Lock", LogSeconds, $"PoolDebug.Lock(v={v})");
        }

        return Hold(v);
    }

    internal static List<float> DepthList(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolDebug.DepthList", LogSeconds, $"PoolDebug.DepthList(v={v})");
        }

        return Depths(v);
    }

    internal static List<float> HeightList(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolDebug.HeightList", LogSeconds, $"PoolDebug.HeightList(v={v})");
        }

        return Heights(v);
    }

    internal static bool Ready(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolDebug.Ready", LogSeconds, $"PoolDebug.Ready(v={v})");
        }

        return HeightsReady(v);
    }

    internal static void MarkChanged(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolDebug.MarkChanged", LogSeconds, $"PoolDebug.MarkChanged(v={v})");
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
