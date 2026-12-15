// PoolProbe.cs - Pool Probe

using System;
using System.Collections;
using System.Collections.Generic;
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
internal static class PoolProbe
{
    private const int QuarterTurnDegrees = 90;
    private const double Number2 = 2d;
    private const int HalfDivisor = 2;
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

        LiquidVolume v = RimPool(at);
        if (v == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolProbe.Rim: returns, no usable pool at {at}: v={v}");
            }

            return;
        }

        LoadHeights(v);
        int seed = DownhillSeed(v, at);
        SayRim(v, seed);
        SayDepositRule(v, seed);
    }

    /// The valid pump water pool under the crosshair with a readable height grid, else null (after telling why).
    private static LiquidVolume RimPool(Vector3 at)
    {
        LiquidVolume v = TarPool.FindVolume(at, PumpLiquid.Water);
        LiquidVolume result = null;
        if (v == null)
        {
            Say(
                "ptest rim: the crosshair is not inside a valid pump water pool; aim inside the intended pool and " +
                "try again.");
        }
        else if (!TarPoolDiagnostics.GridIsValid(v))
        {
            Say("ptest rim: invalid or not-yet-initialized pool grid: " + TarPoolDiagnostics.DescribeVolume(v));
        }
        else
        {
            int n = (v.m_width + 1) * (v.m_width + 1);
            List<float> hl = PoolDebug.HeightList(v);
            if (hl == null || hl.Count < n)
            {
                Say("ptest rim: invalid height grid for " + TarPoolDiagnostics.DescribeVolume(v));
            }
            else
            {
                result = v;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolProbe.RimPool: returns {result} (found={v}, at={at})");
        }

        return result;
    }

    private static void LoadHeights(LiquidVolume v)
    {
        int n = (v.m_width + 1) * (v.m_width + 1);
        if (_d.Length < n)
        {
            _d = new float[n];
            _h = new float[n];
            _seen = new bool[n];
            _q = new int[n];
        }

        using (PoolDebug.Lock(v))
        {
            PoolDebug.HeightList(v).CopyTo(0, _h, 0, n);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolProbe.LoadHeights: copied {n} height(s) of {v.name}");
        }
    }

    /// The cell under the crosshair, walked downhill (ground only) to the lowest cell near it, like the first step of
    /// FloodPass.
    private static int DownhillSeed(LiquidVolume v, Vector3 at)
    {
        int w = v.m_width, stride = w + 1;
        Vector3 o = v.transform.position;
        int gx = Mathf.Clamp(Mathf.RoundToInt((at.x - (o.x - w * v.m_scale * 0.5f)) / v.m_scale), 1, w - 1);
        int gy = Mathf.Clamp(Mathf.RoundToInt((at.z - (o.z - w * v.m_scale * 0.5f)) / v.m_scale), 1, w - 1);
        int seed = gy * stride + gx;
        for (int step = 0; step < Number80; step++)
        {
            int best = LowerGround(seed, w);
            if (best == seed)
            {
                break;
            }

            seed = best;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolProbe.DownhillSeed: returns {seed} (start={gy * stride + gx}, w={w})");
        }

        return seed;
    }

    private static int LowerGround(int seed, int w)
    {
        int stride = w + 1, cx = seed % stride, cy = seed / stride, best = seed;
        for (int k = 0; k < Number8; k++)
        {
            int nx = cx + Ox[k], ny = cy + Oy[k];
            bool inside = nx >= 1 && ny >= 1 && nx <= w - 1 && ny <= w - 1;
            int j = ny * stride + nx;
            if (inside && _h[j] < _h[best] - Epsilon0p0005)
            {
                best = j;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolProbe.LowerGround", Number2, $"PoolProbe.LowerGround: returns {best} (seed={seed})");
        }

        return best;
    }

    private static string RimPoint(LiquidVolume v, int c)
    {
        int w = v.m_width, stride = w + 1;
        Vector3 o = v.transform.position;
        string rimResult = "none";
        if (c >= 0)
        {
            rimResult = "(" + F2(o.x + (c % stride - w / HalfDivisor) * v.m_scale) + ", " + F2(o.y + _h[c]) + ", " +
                        F2(o.z + (c / stride - w / HalfDivisor) * v.m_scale) + ")";
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolProbe.RimPoint: returns {rimResult} (cell={c})");
        }

        return rimResult;
    }

    private static void SayRim(LiquidVolume v, int seed)
    {
        int w = v.m_width, stride = w + 1, pass4, pass8;
        float oy = v.transform.position.y;
        float s4 = SpillLevel(seed, w, stride, false, out pass4), s8 = SpillLevel(seed, w, stride, true, out pass8);
        string closed = s4 >= MaxLevelProbe - Number0p01
            ? ". The basin is closed up to the top of the grid's height range."
            : "";
        Say("RIM: basin around the crosshair has its floor at y " + F2(oy + _h[seed]) + ". Water overflows at y " +
            F2(oy + s4) + " (4-neighbour) / y " + F2(oy + s8) + " (8-neighbour, diagonal) - that is " +
            F2(s4 - _h[seed]) + " m / " + F2(s8 - _h[seed]) + " m of water. Lowest wall cell near " +
            RimPoint(v, pass4) + " (diagonal: " + RimPoint(v, pass8) + "). Pool: " +
            TarPoolDiagnostics.DescribeVolume(v) + ", wall cells remembered: " + TarPitWalls.WallCellCount(v) + closed);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolProbe.SayRim: spill4={s4}, spill8={s8}, seed={seed}");
        }
    }

    /// Step 12: the rule the deposit uses now (HeightField.FindBasin: heights + the liquid already standing there, no
    /// object types).
    private static void SayDepositRule(LiquidVolume v, int seed)
    {
        float oy = v.transform.position.y;
        HeightField.Basin hb;
        using (PoolDebug.Lock(v))
        {
            hb = HeightField.FindBasin(PoolDebug.DepthList(v), PoolDebug.HeightList(v), v.m_width, seed,
                float.NegativeInfinity);
        }

        bool closed = float.IsInfinity(hb.Rim);
        Say("RIM (deposit rule): " +
            (hb.Enclosed ? "ENCLOSED pool" : "NOT a pool (a dent / slope: liquid just runs downhill)") + ", floor y " +
            F2(oy + hb.Floor) + ", rim y " + (closed ? "closed" : F2(oy + hb.Rim)) + " (" +
            (closed ? "-" : F2(hb.Depth)) + " m), " + hb.Cells + " cells inside = " +
            F2(hb.Cells * v.m_scale * v.m_scale) +
            " m2; lowest rim point " + RimPoint(v, hb.RimCell) + "; [Drain] PoolRimDisappear=" +
            ModSettings.PoolRimDisappear.Value);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolProbe.SayDepositRule: enclosed={hb.Enclosed}, cells={hb.Cells}, rim={hb.Rim}");
        }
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
            Out(t.Name + " field " + (f.IsStatic ? "static " : "") + f.FieldType.Name + " " + f.Name + " = " +
                FieldText(t, f, inst));
        }

        var names = new List<string>();
        foreach (MethodInfo m in t.GetMethods(All))
        {
            names.Add(m.Name + "(" + m.GetParameters().Length + ")");
        }

        Out(t.Name + " methods: " + string.Join(", ", names.ToArray()));
    }

    private static string FieldText(Type t, FieldInfo f, object inst)
    {
        string val;
        try
        {
            object o = FieldValue(f, inst);
            if (inst == null && !f.IsStatic)
            {
                val = "(no instance)";
            }
            else if (o == null)
            {
                val = "null";
            }
            else if (o is Array arr)
            {
                val = "Array[" + arr.Length + "]";
            }
            else if (o is ICollection coll)
            {
                val = "Count=" + coll.Count;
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolProbe.FieldText", Number2, $"PoolProbe.FieldText: returns {val} (field {f.Name})");
        }

        return val;
    }

    private static object FieldValue(FieldInfo f, object inst)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolProbe.FieldValue(f={f.Name}, instance present={inst != null})");
        }

        if (f.IsStatic)
        {
            var fieldValue = f.GetValue(null);
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolProbe.FieldValue: returns {fieldValue}");
            }

            return fieldValue;
        }

        var fieldValue2 = inst != null ? f.GetValue(inst) : null;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolProbe.FieldValue: returns {fieldValue2}");
        }

        return fieldValue2;
    }
}
