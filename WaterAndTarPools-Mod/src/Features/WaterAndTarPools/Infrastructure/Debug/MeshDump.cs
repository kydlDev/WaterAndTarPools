// MeshDump.cs - Console `dtp meshdump [radius]` (user, 2026-10-20: "add a debugger", after five rounds ...

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using DrainTarPit.Drain;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;
using WaterAndTarPools.Visuals;

namespace WaterAndTarPools.Debug;

/// <summary>
///     Console `dtp meshdump [radius]` (user, 2026-10-20: "add a debugger", after five rounds of jagged pool edges).
///     Aim at the edge of a pump pool and run it: for every grid point within `radius` points (default 6) of the
///     crosshair it writes the ground height, the liquid depth, the wall top the wall pass raised it to (if any), the y
///     the GAME would draw, the y the mod draws (PoolMesh) and the vertex alpha. A CSV goes to DrainTarPit.MeshDump.txt
///     in [General] TestOutDir (or the BepInEx config folder), a character map and a summary to the log: map: '#' wall
///     cell, '~' deep liquid (>= 0.1 m), '.' thin liquid, ' ' dry; second map: drawn y minus the liquid level in cm
///     (clamped). Read-only: nothing in the pool is changed.
/// </summary>
internal static class MeshDump
{
    private const int MaxShownDelta = 999;
    private const float WetDepth = 0.1f;

    private const double LogSeconds = 2d;
    private const int DeltaWidth = 5;
    private const float Epsilon0p001 = 0.001f;
    private const float LookDistance = 80f;
    private const int MaxRadius = 24;

    private const string FileName = "WaterAndTarPools.MeshDump.txt";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly MethodInfo MCalcVertex = AccessTools.Method(typeof(LiquidVolume), "CalcVertex");

    /// Expected outcome: as many rows written as grid points in the window (the returned text says both numbers).
    internal static string Run(int radius)
    {
        radius = Mathf.Clamp(radius, 1, MaxRadius);
        RaycastHit hit;
        string refusal = CrosshairHit(out hit);
        string result = refusal;
        if (refusal == null)
        {
            LiquidVolume pool = NearestPumpPool(hit.point);
            result = pool == null
                ? "meshdump: no pump pool covers " + hit.point.ToString("0.00")
                : DumpSafely(pool, hit.point, radius);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"MeshDump.Run: returns {result} (radius={radius})");
        }

        return result;
    }

    /// Null when the crosshair hits something; else the refusal text.
    private static string CrosshairHit(out RaycastHit hit)
    {
        string refusal = null;
        hit = default;
        Camera cam = Camera.main;
        if (cam == null)
        {
            refusal = "meshdump: no camera";
        }
        else if (!Physics.Raycast(cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), out hit, LookDistance, ~0,
                     QueryTriggerInteraction.Ignore))
        {
            refusal = "meshdump: the crosshair points at nothing within 80 m";
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"MeshDump.CrosshairHit: returns {refusal ?? "hit"} (camera present={cam != null})");
        }

        return refusal;
    }

    private static LiquidVolume NearestPumpPool(Vector3 point)
    {
        LiquidVolume pool = null;
        float best = float.MaxValue;
        foreach (LiquidVolume v in TarPits.All)
        {
            if (v == null || !TarPits.IsPumpPool(v) || !TarPits.InGrid(v, TarPits.ToGrid(v, point)))
            {
                continue;
            }

            float dd = (v.transform.position - point).sqrMagnitude;
            if (dd < best)
            {
                best = dd;
                pool = v;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"MeshDump.NearestPumpPool: returns {pool} (point={point}, distance2={best})");
        }

        return pool;
    }

    private static string DumpSafely(LiquidVolume pool, Vector3 at, int radius)
    {
        string result;
        try
        {
            result = Dump(pool, at, radius);
        }
        catch (IOException e)
        {
            result = "meshdump: could not write " + FileName + " (" + e.Message +
                     ") - is the file open in another program?";
            ModLog.Warn("meshdump: " + e.GetType().Name + ": " + e.Message);
        }
        catch (ArgumentOutOfRangeException e)
        {
            result = "meshdump: grid changed while reading (" + e.Message + ") - run it again";
            ModLog.Warn("meshdump: " + e.GetType().Name + ": " + e.Message);
        }
        catch (Exception e)
        {
            ModLog.Warn("meshdump failed: " + e);
            result = "meshdump failed: " + e.GetType().Name + ": " + e.Message;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"MeshDump.DumpSafely: returns {result} (pool {pool.name}, radius={radius})");
        }

        return result;
    }

    private static string Dump(LiquidVolume v, Vector3 at, int radius)
    {
        var c = new DumpCtx
        {
            V = v,
            W = v.m_width,
            Stride = v.m_width + 1,
            Scale = v.m_scale,
            Half = v.m_width * v.m_scale * 0.5f,
            Origin = v.transform.position
        };
        int n = c.Stride * c.Stride;
        Vector2 g = TarPits.ToGrid(v, at);
        int cx = Mathf.RoundToInt(g.x), cy = Mathf.RoundToInt(g.y);
        string summary = LoadGrid(c, n)
            ? WriteWindow(c, new KeyValuePair<int, int>(cx, cy), radius)
            : "meshdump: the pool's grid is not ready";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"MeshDump.Dump: returns {summary} (pool {v.name})");
        }

        return summary;
    }

    /// Copies the pool's heights and depths into the dump (n cells); false when the grid is not ready.
    private static bool LoadGrid(DumpCtx c, int n)
    {
        bool ready;
        using (TarPits.Hold(c.V))
        {
            List<float> hl = TarPits.Heights(c.V);
            List<float> dl = TarPits.Depths(c.V);
            ready = hl != null && dl != null && hl.Count >= n && dl.Count >= n;
            if (ready)
            {
                c.H = hl.GetRange(0, n).ToArray();
                c.D = dl.GetRange(0, n).ToArray();
                c.Fix = PoolMesh.Explain(c.V, dl, hl);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("MeshDump.Dump:67", LogSeconds, $"MeshDump.LoadGrid: returns {ready} (pool {c.V.name}, " +
                                                         $"n={n})");
        }

        return ready;
    }

    /// Writes the csv and the two maps of the window around cell `centre` (x, y); returns the summary line.
    private static string WriteWindow(DumpCtx c, KeyValuePair<int, int> centre, int radius)
    {
        int cx = centre.Key, cy = centre.Value;
        TarPitWalls.WallMemo memo;
        c.Walls = TarPitWalls.Memos.TryGetValue(c.V, out memo) ? memo.Cells : new Dictionary<int, float>();
        c.Level = LocalLevel(c, cx, cy, radius);
        c.Csv.AppendLine(CsvHeader(c, cx, cy));
        c.Csv.AppendLine("gx,gy,worldX,worldZ,groundRel,depth,wallTopRel,gameY,drawnY,drawnMinusLevelCm");
        int expected = 0, written = 0;
        for (int y = cy + radius; y >= cy - radius; y--)
        {
            c.Map.Append("  ");
            c.Delta.Append("  ");
            for (int x = cx - radius; x <= cx + radius; x++)
            {
                bool inGrid = x >= 0 && y >= 0 && x <= c.W && y <= c.W;
                expected += inGrid ? 1 : 0;
                written += WriteCell(c, x, y, inGrid);
            }

            c.Map.AppendLine();
            c.Delta.AppendLine();
        }

        string path = Path.Combine(PoolTestOut.OutDir(), FileName);
        File.AppendAllText(path, c.Csv + "\n");
        ModLog.Info("meshdump " + c.V.name + " around (" + cx + "," + cy +
                    "), north = top, '#' wall, '~' deep, '.' thin, ' ' dry:\n" + c.Map);
        ModLog.Info("meshdump drawn y minus level (cm):\n" + c.Delta);
        string summary = "meshdump: " + written + " of " + expected + " points written (expected " + expected +
                         ") to " + path + (written == expected ? "" : " - ROWS MISSING");
        if (RuleLog.IsOn())
        {
            ModLog.Every("MeshDump.WriteWindow", LogSeconds, $"MeshDump.WriteWindow: returns {summary}");
        }

        return summary;
    }

    /// The deepest local liquid surface in the window, or -infinity.
    private static float LocalLevel(DumpCtx c, int cx, int cy, int radius)
    {
        float level = float.NegativeInfinity;
        for (int y = cy - radius; y <= cy + radius; y++)
        {
            for (int x = cx - radius; x <= cx + radius; x++)
            {
                bool inGrid = x >= 0 && y >= 0 && x <= c.W && y <= c.W;
                int i = y * c.Stride + x;
                if (inGrid && c.D[i] >= WetDepth && c.H[i] + c.D[i] > level)
                {
                    level = c.H[i] + c.D[i];
                }
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"MeshDump.LocalLevel: returns {level} (centre=({cx},{cy}), radius={radius})");
        }

        return level;
    }

    private static string CsvHeader(DumpCtx c, int cx, int cy)
    {
        string level = float.IsNegativeInfinity(c.Level) ? "none" : c.Level.ToString("0.000", Inv);
        string header = "# DrainTarPit meshdump " + KyClock.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv) + " pool " +
                        c.V.name + " id " + c.V.GetInstanceID() + " origin " + c.Origin.ToString("0.00") + " grid " +
                        c.W + "x" + c.W + " @ " + c.Scale.ToString("0.###", Inv) + " m, centre point (" + cx + "," +
                        cy + "), level (deepest local surface, relative to origin) " + level;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"MeshDump.CsvHeader: returns {header}");
        }

        return header;
    }

    /// One grid point: a CSV row, a map character and a delta; 1 when a row was written, 0 outside the grid.
    private static int WriteCell(DumpCtx c, int x, int y, bool inGrid)
    {
        int written = 0;
        if (!inGrid)
        {
            c.Map.Append('?');
            c.Delta.Append("  ?? ");
        }
        else
        {
            int i = y * c.Stride + x;
            float wallTop;
            bool isWall = c.Walls.TryGetValue(i, out wallTop);
            float gameY = GameY(c.V, x, y);
            float drawn = c.Fix != null && i < c.Fix.Length && !float.IsNaN(c.Fix[i]) ? c.Fix[i] : gameY;
            float dc = float.IsNegativeInfinity(c.Level) ? 0f : (drawn - c.Level) * 100f;
            c.Csv.Append(x).Append(',').Append(y).Append(',')
                .Append((c.Origin.x - c.Half + x * c.Scale).ToString("0.00", Inv))
                .Append(',').Append((c.Origin.z - c.Half + y * c.Scale).ToString("0.00", Inv))
                .Append(',').Append(c.H[i].ToString("0.000", Inv)).Append(',').Append(c.D[i].ToString("0.000", Inv))
                .Append(',').Append(isWall ? wallTop.ToString("0.000", Inv) : "")
                .Append(',').Append(gameY.ToString("0.000", Inv)).Append(',').Append(drawn.ToString("0.000", Inv))
                .Append(',').Append(dc.ToString("0", Inv)).AppendLine();
            written = 1;
            c.Map.Append(MapChar(isWall, c.D[i]));
            c.Delta.Append(
                Mathf.Clamp(Mathf.RoundToInt(dc), -MaxShownDelta, MaxShownDelta).ToString(Inv).PadLeft(DeltaWidth));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("MeshDump.WriteCell", LogSeconds, $"MeshDump.WriteCell: returns {written} (x={x}, y={y})");
        }

        return written;
    }

    // the game's own vertex (on the main thread the PoolMesh postfix does not touch it: its map belongs to the mesh
    // worker thread)
    private static float GameY(LiquidVolume v, int x, int y)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MeshDump.GameY", LogSeconds, $"MeshDump.GameY(v={v}, x={x}, y={y})");
        }

        if (MCalcVertex == null)
        {
            const float gameYResult = float.NaN;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MeshDump.GameY:122", LogSeconds, $"MeshDump.GameY: returns {gameYResult} (line 122)");
            }

            return gameYResult;
        }

        object r = MCalcVertex.Invoke(v, new object[] { x, y, false });
        {
            float gameYValue = r is Vector3 p ? p.y : float.NaN;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MeshDump.GameY:124", LogSeconds, $"MeshDump.GameY: returns {gameYValue} (line 124)");
            }

            return gameYValue;
        }
    }

    private static char MapChar(bool isWall, float depth)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"MeshDump.MapChar(isWall={isWall}, depth={depth})");
        }

        if (isWall)
        {
            const char mapChar = '#';
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"MeshDump.MapChar: returns {mapChar}");
            }

            return mapChar;
        }

        if (depth >= WetDepth)
        {
            const char mapChar2 = '~';
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"MeshDump.MapChar: returns {mapChar2}");
            }

            return mapChar2;
        }

        char mapChar3 = depth >= Epsilon0p001 ? '.' : ' ';
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"MeshDump.MapChar: returns {mapChar3}");
        }

        return mapChar3;
    }

    /// Everything the rows of one dump need.
    private sealed class DumpCtx
    {
        internal readonly StringBuilder Csv = new(), Map = new(), Delta = new();
        internal float[] H, D, Fix;
        internal Vector3 Origin;
        internal float Scale, Half, Level;
        internal LiquidVolume V;
        internal int W, Stride;
        internal Dictionary<int, float> Walls;

        internal DumpCtx()
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("DumpCtx.DumpCtx", LogSeconds, $"DumpCtx.DumpCtx: level={Level}");
            }
        }
    }
}
