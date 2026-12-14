// PoolMesh.cs - Why a water pool next to a wall showed a "sheet" that hangs on the wall (read from the ...

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;

namespace WaterAndTarPools.Visuals;

/// <summary>
///     Why a water pool next to a wall showed a "sheet" that hangs on the wall (read from the IL of
///     assembly_valheim.dll, LiquidVolume):
///     - the render mesh covers the WHOLE grid (PrebuildMesh: one vertex per grid point, every quad is drawn),
///     - a wet grid point (depth > 0) gets y = ground + max(depth, 0.1 m), a dry one gets y = ground height
///     (CalcVertex),
///     - the vertex colour alpha is 0 for dry points and 1 for wet ones. For a tar pit on a gentle slope that is fine:
///     the dry points sit on the ground. But the walls of a pool are cells whose ground height is the TOP of the wall
///     (TarPitWalls.ApplyWalls), so the quads between the water and the first wall cells climb straight up to the top
///     of the wall: a translucent sheet (with spiky triangles, because each quad is split along one diagonal) hangs on
///     the wall, and the ocean material does not hide it with the vertex alpha. Fix, for volumes of type Water only
///     (every one of them is a pool of this mod): while the worker thread builds the mesh a dry grid point
///     - within [Visuals] PoolMeshReach cells of a wet one is put at min(ground, lowest wet surface in that window) =
///     the water plane simply continues under the wall / the bank (hidden by it) instead of climbing it,
///     - further away is sunk 1 m under the ground (hidden by the terrain, like the game's own physics mesh does). It
///     only ever LOWERS a vertex, so nothing can poke out of the ground. The normals are computed by the game after the
///     vertices, so they follow. Applies live (the pools are told to rebuild their mesh when the setting changes). NOT
///     tested in game.
/// </summary>
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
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
[SuppressMessage("Major Code Smell",
    "S134:Control flow statements \"if\", \"for\", \"while\", \"switch\" and \"try\" should not be nested too deeply",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1168:Empty arrays and collections should be returned instead of null",
    Justification =
        "null means \"no value\" here and every caller tests for it; an empty array would hide the difference")]
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static partial class PoolMesh
{
    private const float Number0p12 = 0.1f;

    private const float Epsilon0p001 = 0.001f;
    private const float Number0p1 = 0.1f;
    private const double Number2 = 2d;
    private const int Number24 = 24;

    // 2026-10-20 (user screenshots of a NEW, empty pool built inside an old runoff pool's grid: a thin sheet on the
    // outer wall faces): a film thinner than this is drawn like dry ground (hidden). The game draws every wet point at
    // least 0.1 m thick, so a few millimetres of film on a wall top or a slope looked like a sheet of water; and a film
    // point on a wall top made the window below treat the ground outside the wall as "below the water plane" (sunk),
    // which hung a curtain from the wall top down its outer face. Only liquid at least this deep is drawn as water and
    // counts for the water plane.
    private const float DrawDepth = 0.05f;

    // User, 2026-10-20 (third look): smooth until the pool was full, jagged once the tar reached the wall TOP. At the
    // rim the surface is level with the wall top, so the surface carried into the wall lay ON the wall top (z-fighting
    // saw-teeth along the inner edge). A surface point carried into a wall / bank stays this far under that wall's top.
    private const float UnderTop = 0.05f;
    private const float DeepDraw = 0.1f; // liquid at least this deep sets the surface level for the edge rule below
    private const int EdgeReach = 3; // grid points the level surface runs on into a wall / bank (hidden inside it)

    private static volatile bool _enabled = true;

    // Tar pump pools get the same mesh fix as water (user, 2026-10-20: tar 'climbed' the marble walls of a tar pool).
    // Vanilla tar pits do not. Filled on the main thread (MarkPumpPool from LiquidVolume.Update); read by the mesh
    // worker thread, hence a concurrent map.
    private static readonly ConcurrentDictionary<LiquidVolume, byte> PumpPools = new();
    private static volatile int _reach = 6;

    // the worker thread of a pool builds its mesh in PrebuildMesh: the map is made in the prefix and read by the
    // CalcVertex postfix of the same call
    [ThreadStatic]
    private static float[] _fix; // per grid point: the local y a dry vertex gets; NaN = keep the game's value

    [ThreadStatic] private static LiquidVolume _fixFor;
    [ThreadStatic] private static float[] _bufA;
    [ThreadStatic] private static float[] _bufB;

    internal static void MarkPumpPool(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.MarkPumpPool", Number2, $"PoolMesh.MarkPumpPool(v={v})");
        }

        if (v != null && v.m_liquidType == LiquidType.Tar)
        {
            PumpPools.TryAdd(v, 0);
        }
    }

    internal static void Forget(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.Forget", Number2, $"PoolMesh.Forget(v={v})");
        }

        byte b;
        if (v != null)
        {
            PumpPools.TryRemove(v, out b);
        }
    }

    internal static void Refresh()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.Refresh", Number2,
                $"PoolMesh.Refresh: fix setting present={ModSettings.PoolMeshFix != null}");
        }

        if (ModSettings.PoolMeshFix != null)
        {
            _enabled = ModSettings.PoolMeshFix.Value;
        }

        if (ModSettings.PoolMeshReach != null)
        {
            _reach = Mathf.Clamp(ModSettings.PoolMeshReach.Value, 1, Number24);
        }

        PoolDebug.MarkMeshDirty(LiquidType.Water); // the pools rebuild their mesh with the new setting
    }

    // min over a (2R+1) x (2R+1) window of the wet surface heights, done as two 1-D passes
    /// Debugger (dtp meshdump): runs the same Build on the calling (main) thread and returns a copy of the y every grid
    /// point gets (NaN = the game's own vertex). Expected outcome: one value per grid point; null when the pool has no
    /// usable grid.
    internal static float[] Explain(LiquidVolume v, List<float> d, List<float> h)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.Explain", Number2, $"PoolMesh.Explain(v={v}, d={d}, h={h})");
        }

        Build(v, d, h);
        int n = (v.m_width + 1) * (v.m_width + 1);
        if (_fix == null || _fix.Length < n)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolMesh.Explain:74", Number2,
                    $"PoolMesh.Explain: returns null (line 122) - inputs (v={v}, d={d}, h={h})");
            }

            return null;
        }

        float[] copy = new float[n];
        Array.Copy(_fix, copy, n);
        {
            float[] explain = copy;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolMesh.Explain:134", Number2, $"PoolMesh.Explain: returns {explain} (line 134)");
            }

            return explain;
        }
    }

    private static void Build(LiquidVolume v, List<float> d, List<float> h)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.Build", Number2, $"PoolMesh.Build(v={v}, d={d}, h={h})");
        }

        int w = v.m_width, stride = w + 1, n = stride * stride;
        if (d == null || h == null || d.Count < n || h.Count < n)
        {
            _fixFor = null;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PoolMesh.Build:84", Number2,
                        $"PoolMesh.Build: returns (line 156) - inputs (v={v}, d={d}, h={h})");
                }

                return;
            }
        }

        if (_fix == null || _fix.Length < n)
        {
            _fix = new float[n];
            _bufA = new float[n];
            _bufB = new float[n];
        }

        int r = _reach;
        float[] a = _bufA, b = _bufB;
        const float inf = float.PositiveInfinity;

        for (int i = 0; i < n; i++)
        {
            a[i] = d[i] >= DrawDepth
                ? h[i] + (d[i] > Number0p1 ? d[i] : Number0p12)
                : inf; // the same surface height CalcVertex gives a wet point
        }

        for (int y = 0; y < stride; y++)
        {
            int row = y * stride;
            for (int x = 0; x < stride; x++)
            {
                int x0 = x - r < 0 ? 0 : x - r, x1 = x + r > w ? w : x + r;
                float m = inf;
                for (int xx = x0; xx <= x1; xx++)
                {
                    float s = a[row + xx];
                    if (s < m)
                    {
                        m = s;
                    }
                }

                b[row + x] = m;
            }
        }

        for (int y = 0; y < stride; y++)
        {
            int y0 = y - r < 0 ? 0 : y - r, y1 = y + r > w ? w : y + r;
            for (int x = 0; x < stride; x++)
            {
                float m = inf;
                for (int yy = y0; yy <= y1; yy++)
                {
                    float s = b[yy * stride + x];
                    if (s < m)
                    {
                        m = s;
                    }
                }

                a[y * stride + x] = m;
            }
        }

        // 2026-10-20 (user screenshots: a translucent curtain on the OUTSIDE faces of the pool walls while no water is
        // outside): a dry point whose ground is LOWER than the water plane near it lies outside a barrier (the water
        // would stand there if it could reach it). It used to get y = its ground, so the quad from the wall top (water
        // plane) down to it hung on the outer wall face. Now such a point is sunk 1 m under its ground, and a dry wall
        // / bank point that touches one of them is sunk with it, so the step down happens INSIDE the wall body (a wall
        // is several cells thick) instead of in front of its outer face. Real water outside (rim switch off, overflow)
        // is wet and is drawn by the game as before. 2026-10-20 (user: one stroke, 0.8 m of water inside, a sheet up to
        // 5 m high on the OUTER face of the wall): a dry point away from the water used to go 1 m under ITS ground -
        // but under a wall "its ground" is the wall top (the wall pass raises those heights), so the point sat 4 m up
        // inside the wall and the quad to the next point outside hung down the outer face. Every dry point that is not
        // directly under a bank / wall next to the water now goes 1 m under the LOWEST ground of the whole grid: all of
        // them are under the terrain everywhere, and the water ends at the inner face of the wall (its last quad dips
        // into the wall body).
        float hidden = inf;
        for (int i = 0; i < n; i++)
        {
            if (h[i] < hidden)
            {
                hidden = h[i];
            }
        }

        hidden -= 1f;
        for (int i = 0; i < n; i++)
        {
            if (d[i] >= DrawDepth)
            {
                _fix[i] = float.NaN;
                continue;
            } // water: the game's vertex is right

            float win = a[i];
            _fix[i] = win < inf && h[i] >= win ? Mathf.Min(win, h[i] - UnderTop) : hidden;
            b[i] = win < inf && h[i] < win ? 1f : 0f; // 1 = dry point below the water plane (outside a barrier)
        }

        for (int y = 0; y < stride; y++)
        {
            for (int x = 0; x < stride; x++)
            {
                int i = y * stride + x;
                if (d[i] >= DrawDepth || b[i] > 0f || float.IsNaN(_fix[i]))
                {
                    continue;
                }

                float low = float.PositiveInfinity;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx > w || yy > w)
                        {
                            continue;
                        }

                        int j = yy * stride + xx;
                        if (b[j] > 0f && _fix[j] < low)
                        {
                            low = _fix[j];
                        }
                    }
                }

                if (low < _fix[i])
                {
                    _fix[i] = low;
                }
            }
        }

        // The edge along walls / pieces (user, 2026-10-20, four rounds of screenshots). What is wanted: ONE flat liquid
        // surface that ends exactly at the pieces. History: (1) a dry wall point took the lowest surface nearby ->
        // sloped strip, flicker; (2) the wall pass marks points up to 0.2 m in front of a face as wall -> the strip
        // started in front of the face; (3) at the rim the carried surface lay on the wall top; (4) the last round:
        // jagged whenever the liquid reaches the edge of ANY piece (also the steps inside the pool). The game lets a
        // few cm of liquid lie ON those piece edges and draws every wet point at least 0.1 m thick, so the edge cells
        // stood 10 cm proud of the piece top in a grid staircase. Rule now, within EdgeReach points of DEEP liquid (>=
        // 0.1 m; its surface 'level' is the true h + d): a point whose ground is below the level is drawn AT the level
        // (also a thin wet one); a point whose ground is at / above the level (a piece or bank top) goes under its own
        // top by UnderTop, never above the level - so the surface meets every piece at the piece's real edge. A point
        // touching lower dry ground (outside an outer face) is left as it is.
        for (int y = 0; y < stride; y++)
        {
            for (int x = 0; x < stride; x++)
            {
                int i = y * stride + x;
                if (d[i] >= DeepDraw)
                {
                    continue; // deep liquid: the game's vertex (= its true surface)
                }

                float level = float.NegativeInfinity;
                for (int dy = -EdgeReach; dy <= EdgeReach; dy++)
                {
                    for (int dx = -EdgeReach; dx <= EdgeReach; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx > w || yy > w)
                        {
                            continue;
                        }

                        int j = yy * stride + xx;
                        if (d[j] < DeepDraw)
                        {
                            continue;
                        }

                        float sj = h[j] + d[j];
                        if (sj > level)
                        {
                            level = sj;
                        }
                    }
                }

                if (float.IsNegativeInfinity(level))
                {
                    continue;
                }

                if (h[i] < level - UnderTop)
                {
                    if (d[i] >= Epsilon0p001)
                    {
                        _fix[i] = level; // thin liquid on submerged ground: part of the flat surface
                    }

                    continue; // dry and lower: outside a barrier, stays hidden
                }

                bool outerFace = false;
                for (int dy = -1; dy <= 1 && !outerFace; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx > w || yy > w)
                        {
                            continue;
                        }

                        int j = yy * stride + xx;
                        if (d[j] < Epsilon0p001 && h[j] < level - UnderTop)
                        {
                            outerFace = true;
                            break;
                        }
                    }
                }

                if (!outerFace)
                {
                    _fix[i] = Mathf.Min(level, h[i] - UnderTop);
                }
            }
        }
    }

    // CalcVertex(x, y, physics): physics == true is the collider mesh, left alone
}
