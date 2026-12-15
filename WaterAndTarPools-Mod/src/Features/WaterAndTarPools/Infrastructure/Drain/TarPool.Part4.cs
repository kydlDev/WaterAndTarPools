// TarPool.Part4.cs - more members of TarPool (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using System.Reflection;
using DrainTarPit.Drain;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Visuals;
using Object = UnityEngine.Object;

namespace WaterAndTarPools.Drain;

internal static partial class TarPool
{
    private static int GridWidthFor(int legacyWidth, bool legacy, bool water, float cell)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"TarPool.GridWidthFor(legacyWidth={legacyWidth}, legacy={legacy}, water={water}, cell={cell})");
        }

        if (legacyWidth > 0)
        {
            var gridWidthFor = legacyWidth;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPool.GridWidthFor: returns {gridWidthFor}");
            }

            return gridWidthFor;
        }

        if (legacy)
        {
            var gridWidthFor2 = water ? 48 : LegacyTarGridWidth;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPool.GridWidthFor: returns {gridWidthFor2}");
            }

            return gridWidthFor2;
        }

        var gridWidthFor3 = Mathf.Clamp(Mathf.RoundToInt(ModSettings.WaterPoolSize.Value / cell), 16, 128);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.GridWidthFor: returns {gridWidthFor3}");
        }

        return gridWidthFor3;
    }
}
