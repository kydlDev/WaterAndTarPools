// TarPitFlood.cs - The basin fill behind a deposit. The rules live in HeightField (pure, unit tested); ...

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPits;

namespace WaterAndTarPools.Drain;

/// <summary>
///     The basin fill behind a deposit. The rules live in HeightField (pure, unit tested); this class connects them to
///     a LiquidVolume: grid, landing cell, config switches ([Drain] PoolOverflow, PoolRimDisappear) and the diagnostic
///     text for the editor / log.
/// </summary>
[SuppressMessage("Major Code Smell", "S2223:Non-constant static fields should not be visible",
    Justification = "Config entries are assigned when the settings load (BepInEx Bind); they cannot be readonly")]
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class TarPitFlood
{
    private const double Number2 = 2d;
    private const int Number3 = 3;

    internal static string Diag = "";

    /// Called with the pool's lock held. Pours `volume` m3 at world point `at` into the basin around it and returns
    /// where every part of it went (HeightField.FillResult, cell units), or null when the grid is not usable (then
    /// nothing was changed).
    internal static HeightField.FillResult FillBasin(LiquidVolume v, Vector3 at, float volume)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitFlood.FillBasin", Number2, $"TarPitFlood.FillBasin(v={v}, at={at}, volume={volume})");
        }

        List<float> d = Depths(v);
        List<float> h = Heights(v);
        int w = v.m_width, stride = w + 1, n = stride * stride;
        if (d == null || h == null || d.Count < n || h.Count < n || w < Number3)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitFlood.FillBasin:28", Number2,
                    $"TarPitFlood.FillBasin: returns null (line 28) - inputs (v={v}, at={at}, volume={volume})");
            }

            return null;
        }

        float cell2 = v.m_scale * v.m_scale;
        float maxDepth = FMaxDepth != null ? (float)FMaxDepth.GetValue(v) : 4f;
        // pump pool: a cell at the floor value (-m_maxDepth) is ground DEEPER than the grid's rays reach
        // (FixMissedHeights set it), not a solid column. vanilla pit: -m_maxDepth means a ray that started inside the
        // ground / hit nothing, treated as solid.
        var opt = new HeightField.FillOptions
        {
            Overflow = ModSettings.PoolOverflow.Value,
            RimDisappear = ModSettings.PoolRimDisappear != null && ModSettings.PoolRimDisappear.Value,
            Buried = IsPumpPool(v) ? float.NegativeInfinity : -maxDepth + 0.03f,
            MaxDepth = maxDepth
        };
        Vector2 g = ToGrid(v, at);
        int cur = Mathf.Clamp(Mathf.RoundToInt(g.y), 1, w - 1) * stride + Mathf.Clamp(Mathf.RoundToInt(g.x), 1, w - 1);
        float landDepth = d[cur], landGround = h[cur];
        HeightField.FillResult r = HeightField.Fill(d, h, w, cur, volume / cell2, opt);
        Diag = "landing cell: ground y " + (v.transform.position.y + landGround).ToString("0.00") + ", liquid " +
               landDepth.ToString("0.00") + " m deep; heights below are relative to the pool origin y " +
               v.transform.position.y.ToString("0.00") + "; rim switch " +
               (opt.RimDisappear ? "ON (excess disappears at the rim)" : "OFF (fill, then over the rim)") + " | " +
               r.Path;
        {
            HeightField.FillResult fillBasin = r;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitFlood.FillBasin:46", Number2,
                    $"TarPitFlood.FillBasin: returns {fillBasin} (line 46)");
            }

            return fillBasin;
        }
    }

    /// World position of a grid cell (ground height).
    internal static Vector3 CellWorld(LiquidVolume v, int cell)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitFlood.CellWorld", Number2, $"TarPitFlood.CellWorld(v={v}, cell={cell})");
        }

        int stride = v.m_width + 1;
        Vector3 o = v.transform.position;
        float half = v.m_width * v.m_scale * -0.5f;
        List<float> h = Heights(v);
        float y = h != null && cell >= 0 && cell < h.Count ? h[cell] : 0f;
        {
            var cellWorld = new Vector3(o.x + half + cell % stride * v.m_scale, o.y + y,
                o.z + half + cell / stride * v.m_scale);
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitFlood.CellWorld:57", Number2,
                    $"TarPitFlood.CellWorld: returns {cellWorld} (line 57)");
            }

            return cellWorld;
        }
    }
}
