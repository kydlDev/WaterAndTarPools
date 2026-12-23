// PoolMesh.cs - Why a water pool next to a wall showed a "sheet" that hangs on the wall (read from the ...

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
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
internal static partial class PoolMesh
{
    private const float MinLift = 0.1f;

    private const float Epsilon0p001 = 0.001f;
    private const double LogSeconds = 2d;
    private const int MaxReach = 24;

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
            ModLog.Every("PoolMesh.MarkPumpPool", LogSeconds, $"PoolMesh.MarkPumpPool(v={v})");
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
            ModLog.Every("PoolMesh.Forget", LogSeconds, $"PoolMesh.Forget(v={v})");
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
            ModLog.Every("PoolMesh.Refresh", LogSeconds,
                $"PoolMesh.Refresh: fix setting present={ModSettings.PoolMeshFix != null}");
        }

        if (ModSettings.PoolMeshFix != null)
        {
            _enabled = ModSettings.PoolMeshFix.Value;
        }

        if (ModSettings.PoolMeshReach != null)
        {
            _reach = Mathf.Clamp(ModSettings.PoolMeshReach.Value, 1, MaxReach);
        }

        PoolDebug.MarkMeshDirty(LiquidType.Water); // the pools rebuild their mesh with the new setting
    }

    // min over a (2R+1) x (2R+1) window of the wet surface heights, done as two 1-D passes
    /// Debugger (dtp meshdump): runs the same Build on the calling (main) thread and returns a copy of the y every grid
    /// point gets (NaN = the game's own vertex). Expected outcome: one value per grid point; empty when the pool has no
    /// usable grid (an empty array).
    internal static float[] Explain(LiquidVolume v, List<float> d, List<float> h)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.Explain", LogSeconds, $"PoolMesh.Explain(v={v}, d={d}, h={h})");
        }

        Build(v, d, h);
        int n = (v.m_width + 1) * (v.m_width + 1);
        if (_fix == null || _fix.Length < n)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolMesh.Explain:74", LogSeconds,
                    $"PoolMesh.Explain: returns an empty array (line 122) - inputs (v={v}, d={d}, h={h})");
            }

            return new float[0];
        }

        float[] copy = new float[n];
        Array.Copy(_fix, copy, n);
        {
            float[] explain = copy;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolMesh.Explain:134", LogSeconds, $"PoolMesh.Explain: returns {explain} (line 134)");
            }

            return explain;
        }
    }

    private static void Build(LiquidVolume v, List<float> d, List<float> h)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.Build", LogSeconds, $"PoolMesh.Build(v={v}, d={d}, h={h})");
        }

        int w = v.m_width, stride = w + 1, n = stride * stride;
        bool ready = d != null && h != null && d.Count >= n && h.Count >= n;
        if (!ready)
        {
            _fixFor = null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolMesh.Build:84", LogSeconds,
                    $"PoolMesh.Build: returns (grid data not ready) - inputs (v={v}, d={d}, h={h})");
            }

            return;
        }

        if (_fix == null || _fix.Length < n)
        {
            _fix = new float[n];
            _bufA = new float[n];
            _bufB = new float[n];
        }

        float[] a = _bufA, b = _bufB;
        SeedSurface(n, d, h, a);
        MinAcross(w, stride, _reach, a, b, true); // rows: a -> b
        MinAcross(w, stride, _reach, b, a, false); // columns: b -> a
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
        float hidden = LowestGround(n, h) - 1f;
        ClassifyDry(n, d, h, a, b, hidden);
        SinkNextToOutside(w, stride, d, b);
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
        EdgeSurface(w, stride, d, h);
    }

    /// The wet surface height of every point that holds real liquid (the same height CalcVertex gives a wet point),
    /// infinity for the others.
    private static void SeedSurface(int n, List<float> d, List<float> h, float[] a)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.SeedSurface", LogSeconds, $"PoolMesh.SeedSurface(n={n})");
        }

        for (int i = 0; i < n; i++)
        {
            float lift = d[i] > MinLift ? d[i] : MinLift;
            a[i] = d[i] >= DrawDepth ? h[i] + lift : float.PositiveInfinity;
        }
    }

    /// One 1-D pass of the (2R+1) x (2R+1) minimum: along the rows (src -> dst), or along the columns.
    private static void MinAcross(int w, int stride, int r, float[] src, float[] dst, bool rows)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.MinAcross", LogSeconds, $"PoolMesh.MinAcross(w={w}, r={r}, rows={rows})");
        }

        for (int y = 0; y < stride; y++)
        {
            MinLine(new KeyValuePair<int, int>(w, r), src, dst, new KeyValuePair<int, int>(stride, y), rows);
        }
    }

    /// One row `at.Value` of dst: the minimum of src within r cells (`wr` = (w, r)) along the rows or the columns.
    private static void MinLine(KeyValuePair<int, int> wr, float[] src, float[] dst, KeyValuePair<int, int> at,
        bool rows)
    {
        int stride = at.Key, y = at.Value;
        for (int x = 0; x < stride; x++)
        {
            int centre = rows ? x : y;
            int from = Mathf.Max(0, centre - wr.Value), to = Mathf.Min(wr.Key, centre + wr.Value);
            dst[y * stride + x] = WindowMin(src, stride, new KeyValuePair<int, int>(from, to), rows ? y : x, rows);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.MinLine", LogSeconds, $"PoolMesh.MinLine: y={y}, w={wr.Key}, r={wr.Value}");
        }
    }

    /// The minimum of src over `range` (from, to) along the row (rows) or the column `line`.
    private static float WindowMin(float[] src, int stride, KeyValuePair<int, int> range, int line, bool rows)
    {
        float m = float.PositiveInfinity;
        for (int k = range.Key; k <= range.Value; k++)
        {
            float s = rows ? src[line * stride + k] : src[k * stride + line];
            if (s < m)
            {
                m = s;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.WindowMin", LogSeconds, $"PoolMesh.WindowMin: returns {m} (line={line}, " +
                $"rows={rows})");
        }

        return m;
    }

    private static float LowestGround(int n, List<float> h)
    {
        float lowest = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            if (h[i] < lowest)
            {
                lowest = h[i];
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.LowestGround", LogSeconds, $"PoolMesh.LowestGround: returns {lowest} (n={n})");
        }

        return lowest;
    }

    /// Water points keep the game's vertex (NaN); a dry point goes under the water plane or under the lowest ground.
    /// b[i] = 1 marks a dry point below the water plane (outside a barrier).
    private static void ClassifyDry(int n, List<float> d, List<float> h, float[] a, float[] b, float hidden)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.ClassifyDry", LogSeconds, $"PoolMesh.ClassifyDry(n={n}, hidden={hidden})");
        }

        for (int i = 0; i < n; i++)
        {
            if (d[i] >= DrawDepth)
            {
                _fix[i] = float.NaN; // water: the game's vertex is right
            }
            else
            {
                float win = a[i];
                bool outside = win < float.PositiveInfinity && h[i] < win;
                _fix[i] = win < float.PositiveInfinity && h[i] >= win ? Mathf.Min(win, h[i] - UnderTop) : hidden;
                b[i] = outside ? 1f : 0f; // 1 = dry point below the water plane (outside a barrier)
            }
        }
    }

    /// A dry wall / bank point that touches a sunk one is sunk with it, so the step down happens inside the wall body.
    private static void SinkNextToOutside(int w, int stride, List<float> d, float[] b)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.SinkNextToOutside", LogSeconds, $"PoolMesh.SinkNextToOutside(w={w})");
        }

        for (int y = 0; y < stride; y++)
        {
            for (int x = 0; x < stride; x++)
            {
                int i = y * stride + x;
                bool candidate = d[i] < DrawDepth && b[i] <= 0f && !float.IsNaN(_fix[i]);
                float low = candidate ? LowestSunkAround(x, y, w, stride, b) : float.PositiveInfinity;
                if (low < _fix[i])
                {
                    _fix[i] = low;
                }
            }
        }
    }

    private static float LowestSunkAround(int x, int y, int w, int stride, float[] b)
    {
        float low = float.PositiveInfinity;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int xx = x + dx, yy = y + dy;
                int j = yy * stride + xx;
                if (HeightField.InGrid(xx, yy, w) && b[j] > 0f && _fix[j] < low)
                {
                    low = _fix[j];
                }
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.LowestSunkAround", LogSeconds,
                $"PoolMesh.LowestSunkAround: returns {low} (x={x}, y={y})");
        }

        return low;
    }

    /// The flat liquid surface within EdgeReach points of deep liquid, ending exactly at the pieces.
    private static void EdgeSurface(int w, int stride, List<float> d, List<float> h)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.EdgeSurface", LogSeconds, $"PoolMesh.EdgeSurface(w={w})");
        }

        for (int y = 0; y < stride; y++)
        {
            for (int x = 0; x < stride; x++)
            {
                int i = y * stride + x;
                if (d[i] < DeepDraw) // deep liquid keeps the game's vertex (= its true surface)
                {
                    EdgeCell(i, x, y, w, stride, d, h);
                }
            }
        }
    }

    private static void EdgeCell(int i, int x, int y, int w, int stride, List<float> d, List<float> h)
    {
        float level = DeepLevelAround(x, y, w, stride, d, h);
        string outcome = "no deep liquid near";
        if (!float.IsNegativeInfinity(level))
        {
            if (h[i] < level - UnderTop)
            {
                outcome = "dry and lower: stays hidden";
                if (d[i] >= Epsilon0p001)
                {
                    _fix[i] = level; // thin liquid on submerged ground: part of the flat surface
                    outcome = "thin liquid on the level";
                }
            }
            else if (!TouchesLowerDry(x, y, w, stride, d, h, level))
            {
                _fix[i] = Mathf.Min(level, h[i] - UnderTop);
                outcome = "under its own top";
            }
            else
            {
                outcome = "outer face: left as it is";
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.EdgeCell", LogSeconds,
                $"PoolMesh.EdgeCell: {outcome} (x={x}, y={y}, level={level})");
        }
    }

    /// The highest true surface (h + d) of deep liquid within EdgeReach points, or negative infinity.
    private static float DeepLevelAround(int x, int y, int w, int stride, List<float> d, List<float> h)
    {
        float level = float.NegativeInfinity;
        for (int dy = -EdgeReach; dy <= EdgeReach; dy++)
        {
            for (int dx = -EdgeReach; dx <= EdgeReach; dx++)
            {
                int xx = x + dx, yy = y + dy;
                int j = yy * stride + xx;
                if (HeightField.InGrid(xx, yy, w) && d[j] >= DeepDraw && h[j] + d[j] > level)
                {
                    level = h[j] + d[j];
                }
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.DeepLevelAround", LogSeconds,
                $"PoolMesh.DeepLevelAround: returns {level} (x={x}, y={y})");
        }

        return level;
    }

    /// True when a neighbour is dry ground lower than the level (the point is on an outer face).
    private static bool TouchesLowerDry(int x, int y, int w, int stride, List<float> d, List<float> h, float level)
    {
        bool touches = false;
        for (int dy = -1; dy <= 1 && !touches; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int xx = x + dx, yy = y + dy;
                int j = yy * stride + xx;
                touches = touches || (HeightField.InGrid(xx, yy, w) && d[j] < Epsilon0p001 && h[j] < level - UnderTop);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMesh.TouchesLowerDry", LogSeconds,
                $"PoolMesh.TouchesLowerDry: returns {touches} (x={x}, y={y}, level={level})");
        }

        return touches;
    }

    // CalcVertex(x, y, physics): physics == true is the collider mesh, left alone
}
