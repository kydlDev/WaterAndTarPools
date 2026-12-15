// PoolDebug.Part3.cs - more members of PoolDebug (class split: no class over 500 lines)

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

internal static partial class PoolDebug
{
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
