// PoolSnapshot.Part3.cs - more members of PoolSnapshot (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;
using static WaterAndTarPools.Debug.PoolTankTests;
using static WaterAndTarPools.Debug.PoolTestOut;

namespace WaterAndTarPools.Debug;

internal static partial class PoolSnapshot
{
    private static int NextToSeen(int i, int w, int stride, int kk, float lo, float hi)
    {
        int x = i % stride, y = i / stride, found = -1;
        for (int k = 0; k < kk && found < 0; k++)
        {
            int nx = x + Ox[k], ny = y + Oy[k];
            bool inside = nx >= 0 && ny >= 0 && nx <= w && ny <= w;
            int j = ny * stride + nx;
            if (inside && !_seen[j] && InBand(_h[j], lo, hi))
            {
                found = j;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Snap.NextToSeen", Number24, $"Snap.NextToSeen: returns {found} (cell={i}, lo={lo}, hi={hi})");
        }

        return found;
    }

    private static bool InBand(float height, float lo, float hi)
    {
        bool inBand = height >= lo && height <= hi + Number0p03;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Snap.InBand", Number24, $"Snap.InBand: returns {inBand} (height={height}, lo={lo}, hi={hi})");
        }

        return inBand;
    }

    // --- snapshot of a pool ------------------------------------------------------------------------------------------
    internal sealed class Snap
    {
        internal float Inside, Outside, TankIn, Ring, CentreH, RingH, CellScale;

        internal string InvalidReason = "not sampled", Pass = "-";
        internal float Total, Level, Border, Spread, Spill4 = float.NaN, Spill8 = float.NaN;
        internal bool Valid;
        internal int Wet, Region, Walls, Width, DepthCount = -1, HeightCount = -1;

        /// Step 4: the measurement state - VALID-WET, VALID-EMPTY (a real zero), or INVALID (never a volume result).
        internal string State
        {
            get
            {
                if (!Valid)
                {
                    return "INVALID";
                }

                return Wet > 0 ? "VALID-WET" : "VALID-EMPTY";
            }
        }
    }
}
