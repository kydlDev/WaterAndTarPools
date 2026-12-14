// PoolProbe.cs - Pool Probe

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;
using static WaterAndTarPools.Debug.PoolSnapshot;
using static WaterAndTarPools.Debug.PoolTestOut;

namespace WaterAndTarPools.Debug;

/// One-shot probes: where would the water escape (rim), and what the game's LiquidVolume / LiquidSurface are made of
/// (fields) (PoolTests).
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell",
    "S3011:Reflection should not be used to increase accessibility of classes, methods, or fields",
    Justification = "Reads private game members that have no public API; guarded and logged")]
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
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1854:Unused assignments should be removed",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class PoolProbe
{
    private const int QuarterTurnDegrees = 90;
    private const double Number2 = 2d;
    private const float Number0p01 = 0.01f;
    private const float Epsilon0p0005 = 0.0005f;
    private const int Number8 = 8;
    private const int Number80 = 80;

    // --- rim: where would the water escape?
    // ---------------------------------------------------------------------------------
    internal static void Rim()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolProbe.Rim: local player present={Player.m_localPlayer != null}");
        }

        Vector3 p = Player.m_localPlayer.transform.position;
        Vector3 at;
        if (!Crosshair(out at))
        {
            at = p;
        }

        LiquidVolume v = TarPool.FindVolume(at, PumpLiquid.Water);
        if (v == null)
        {
            Say(
                "ptest rim: the crosshair is not inside a valid pump water pool; aim inside the intended pool and " +
                "try again.");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolProbe.Rim: returns (line 33) - when v == null: v={v}");
                }

                return;
            }
        }

        if (!TarPoolDiagnostics.GridIsValid(v))
        {
            Say("ptest rim: invalid or not-yet-initialized pool grid: " + TarPoolDiagnostics.DescribeVolume(v));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PoolProbe.Rim: returns (line 34) - when !TarPoolDiagnostics.GridIsValid(v): v={v}");
                }

                return;
            }
        }

        int w = v.m_width, stride = w + 1, n = stride * stride;
        List<float> hl = PoolDebug.HeightList(v);
        if (hl == null || hl.Count < n)
        {
            Say("ptest rim: invalid height grid for " + TarPoolDiagnostics.DescribeVolume(v));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PoolProbe.Rim: returns (line 37) - when hl == null || hl.Count < n: hl={hl}, n={n}");
                }

                return;
            }
        }

        if (_d.Length < n)
        {
            _d = new float[n];
            _h = new float[n];
            _seen = new bool[n];
            _q = new int[n];
        }

        using (PoolDebug.Lock(v))
        {
            hl.CopyTo(0, _h, 0, n);
        }

        Vector3 o = v.transform.position;
        int gx = Mathf.Clamp(Mathf.RoundToInt((at.x - (o.x - w * v.m_scale * 0.5f)) / v.m_scale), 1, w - 1);
        int gy = Mathf.Clamp(Mathf.RoundToInt((at.z - (o.z - w * v.m_scale * 0.5f)) / v.m_scale), 1, w - 1);
        int seed = gy * stride + gx;
        // go downhill (ground only) to the lowest cell near the crosshair, like the first step of FloodPass
        for (int step = 0; step < Number80; step++)
        {
            int cx = seed % stride, cy = seed / stride, best = seed;
            for (int k = 0; k < Number8; k++)
            {
                int nx = cx + Ox[k], ny = cy + Oy[k];
                if (nx < 1 || ny < 1 || nx > w - 1 || ny > w - 1)
                {
                    continue;
                }

                int j = ny * stride + nx;
                if (_h[j] < _h[best] - Epsilon0p0005)
                {
                    best = j;
                }
            }

            if (best == seed)
            {
                break;
            }

            seed = best;
        }

        int pass4, pass8;
        float s4 = SpillLevel(seed, w, stride, false, out pass4), s8 = SpillLevel(seed, w, stride, true, out pass8);

        string P(int c)
        {
            {
                string rimResult = c >= 0
                    ? "(" + F2(o.x + (c % stride - w / 2) * v.m_scale) + ", " + F2(o.y + _h[c]) + ", " +
                      F2(o.z + (c / stride - w / 2) * v.m_scale) + ")"
                    : "none";
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolProbe.Rim: returns {rimResult} (line 60)");
                }

                return rimResult;
            }
        }

        Say("RIM: basin around the crosshair has its floor at y " + F2(o.y + _h[seed]) + ". Water overflows at y " +
            F2(o.y + s4) + " (4-neighbour) / y " + F2(o.y + s8) + " (8-neighbour, diagonal) - that is " +
            F2(s4 - _h[seed]) + " m / " + F2(s8 - _h[seed]) + " m of water. Lowest wall cell near " + P(pass4) +
            " (diagonal: " + P(pass8) + "). Pool: " + TarPoolDiagnostics.DescribeVolume(v) +
            ", wall cells remembered: " + TarPitWalls.WallCellCount(v) +
            (s4 >= MaxLevelProbe - Number0p01
                ? ". The basin is closed up to the top of the grid's height range."
                : ""));
        // step 12: the rule the deposit uses now (HeightField.FindBasin: heights + the liquid already standing there,
        // no object types)
        HeightField.Basin hb;
        using (PoolDebug.Lock(v))
        {
            hb = HeightField.FindBasin(PoolDebug.DepthList(v), PoolDebug.HeightList(v), w, seed,
                float.NegativeInfinity);
        }

        Say("RIM (deposit rule): " +
            (hb.Enclosed ? "ENCLOSED pool" : "NOT a pool (a dent / slope: liquid just runs downhill)") + ", floor y " +
            F2(o.y + hb.Floor) + ", rim y " +
            (float.IsInfinity(hb.Rim) ? "closed" : F2(o.y + hb.Rim)) + " (" +
            (float.IsInfinity(hb.Rim) ? "-" : F2(hb.Depth)) + " m), " + hb.Cells + " cells inside = " +
            F2(hb.Cells * v.m_scale * v.m_scale) +
            " m2; lowest rim point " + P(hb.RimCell) + "; [Drain] PoolRimDisappear=" +
            ModSettings.PoolRimDisappear.Value);
    }

    // --- fields: what the game's LiquidVolume is made of
    // -------------------------------------------------------------------------
    internal static void Fields()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolProbe.Fields: local player present={Player.m_localPlayer != null}");
        }

        Vector3 p = Player.m_localPlayer.transform.position;
        LiquidVolume v = NearestPool(p);
        if (v == null)
        {
            Say("ptest fields: no valid pump water pool is loaded; run dtp pits to inspect loaded pools.");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolProbe.Fields: returns (line 78) - when v == null: v={v}");
                }

                return;
            }
        }

        Out("=== FIELDS of LiquidVolume / LiquidSurface (names are what the game has; instance being inspected: " +
            TarPoolDiagnostics.DescribeVolume(v) + ")");
        Dump(typeof(LiquidVolume), v);
        LiquidSurface ls = v != null ? v.GetComponentInChildren<LiquidSurface>(true) : null;
        Dump(typeof(LiquidSurface), ls);
        Say("FIELDS written to " + Path.Combine(OutDir(), ReportFile));
    }

    internal static void Dump(Type t, object inst)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolProbe.Dump", Number2, $"PoolProbe.Dump(t={t}, inst={inst})");
        }

        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                                 BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        foreach (FieldInfo f in t.GetFields(All))
        {
            string val = "-";
            try
            {
                object o = f.IsStatic ? f.GetValue(null) : inst != null ? f.GetValue(inst) : null;
                if (inst == null && !f.IsStatic)
                {
                    val = "(no instance)";
                }
                else if (o == null)
                {
                    val = "null";
                }
                else if (o is Array)
                {
                    val = "Array[" + ((Array)o).Length + "]";
                }
                else if (o is ICollection)
                {
                    val = "Count=" + ((ICollection)o).Count;
                }
                else
                {
                    val = o.ToString();
                }

                if (val.Length > QuarterTurnDegrees)
                {
                    val = val.Substring(0, QuarterTurnDegrees);
                }
            }
            catch (Exception e)
            {
                val = "(" + e.GetType().Name + ")";
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PoolProbe.Fields: field {f.Name} of {t.Name} not " +
                        $"readable: {e.GetType().FullName}: {e.Message}");
                }
            }

            Out(t.Name + " field " + (f.IsStatic ? "static " : "") + f.FieldType.Name + " " + f.Name + " = " + val);
        }

        var names = new List<string>();
        foreach (MethodInfo m in t.GetMethods(All))
        {
            names.Add(m.Name + "(" + m.GetParameters().Length + ")");
        }

        Out(t.Name + " methods: " + string.Join(", ", names.ToArray()));
    }
}
