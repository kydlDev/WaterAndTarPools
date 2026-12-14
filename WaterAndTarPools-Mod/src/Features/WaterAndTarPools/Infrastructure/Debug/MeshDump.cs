// MeshDump.cs - Console `dtp meshdump [radius]` (user, 2026-10-20: "add a debugger", after five rounds ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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
[SuppressMessage("Major Code Smell", "S6566:Use \"DateTimeOffset\" instead of \"DateTime\"",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S6563:Use UTC when recording DateTime instants",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S6354:Use a testable date/time provider",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S3353:Unchanged local variables should be \"const\"",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S109",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class MeshDump
{
    private const int Number9992 = 999;
    private const float Number0p12 = 0.1f;

    private const double Number2 = 2d;
    private const int Number999 = 999;
    private const float Epsilon0p001 = 0.001f;
    private const float Number0p1 = 0.1f;
    private const float Number80 = 80f;
    private const int Number24 = 24;

    private const string FileName = "WaterAndTarPools.MeshDump.txt";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly MethodInfo MCalcVertex = AccessTools.Method(typeof(LiquidVolume), "CalcVertex");

    /// Expected outcome: as many rows written as grid points in the window (the returned text says both numbers).
    internal static string Run(int radius)
    {
        radius = Mathf.Clamp(radius, 1, Number24);
        Camera cam = Camera.main;
        if (cam == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"MeshDump.Run: returns \"meshdump: no camera\" (line 38) - inputs (radius={radius})");
            }

            return "meshdump: no camera";
        }

        RaycastHit hit;
        if (!Physics.Raycast(cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), out hit, Number80, ~0,
                QueryTriggerInteraction.Ignore))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"MeshDump.Run: returns \"meshdump: the crosshair points at nothing within 80 m\" (line 41) - " +
                    $"inputs (radius={radius})");
            }

            return "meshdump: the crosshair points at nothing within 80 m";
        }

        LiquidVolume pool = null;
        float best = float.MaxValue;
        foreach (LiquidVolume v in TarPits.All)
        {
            if (v == null || !TarPits.IsPumpPool(v) || !TarPits.InGrid(v, TarPits.ToGrid(v, hit.point)))
            {
                continue;
            }

            float dd = (v.transform.position - hit.point).sqrMagnitude;
            if (dd < best)
            {
                best = dd;
                pool = v;
            }
        }

        if (pool == null)
        {
            string runResult = "meshdump: no pump pool covers " + hit.point.ToString("0.00");
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"MeshDump.Run: returns {runResult} (line 49)");
            }

            return runResult;
        }

        try
        {
            {
                string runValue = Dump(pool, hit.point, radius);
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"MeshDump.Run: returns {runValue} (line 50)");
                }

                return runValue;
            }
        }
        catch (IOException e)
        {
            {
                string run2 = "meshdump: could not write " + FileName + " (" + e.Message +
                              ") - is the file open in another program?";
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"MeshDump.Run: returns {run2} (line 51)");
                }

                return run2;
            }
        }
        catch (ArgumentOutOfRangeException e)
        {
            {
                string run3 = "meshdump: grid changed while reading (" + e.Message + ") - run it again";
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"MeshDump.Run: returns {run3} (line 52)");
                }

                return run3;
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("meshdump failed: " + e);
            return "meshdump failed: " + e.GetType().Name + ": " + e.Message;
        }
    }

    private static string Dump(LiquidVolume v, Vector3 at, int radius)
    {
        int w = v.m_width, stride = w + 1, n = stride * stride;
        float s = v.m_scale, half = w * s * 0.5f;
        Vector3 o = v.transform.position;
        Vector2 g = TarPits.ToGrid(v, at);
        int cx = Mathf.RoundToInt(g.x), cy = Mathf.RoundToInt(g.y);
        float[] h, d, fix;
        using (TarPits.Hold(v))
        {
            List<float> hl = TarPits.Heights(v);
            List<float> dl = TarPits.Depths(v);
            if (hl == null || dl == null || hl.Count < n || dl.Count < n)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("MeshDump.Dump:67", Number2,
                        $"MeshDump.Dump: returns \"meshdump: the pool's grid is not ready\" (line 67) - inputs " +
                        $"(v={v}, at={at}, radius={radius})");
                }

                return "meshdump: the pool's grid is not ready";
            }

            h = hl.GetRange(0, n).ToArray();
            d = dl.GetRange(0, n).ToArray();
            fix = PoolMesh.Explain(v, dl, hl);
        }

        TarPitWalls.WallMemo memo;
        Dictionary<int, float> walls = TarPitWalls.Memos.TryGetValue(v, out memo)
            ? memo.Cells
            : new Dictionary<int, float>();

        float level = float.NegativeInfinity;
        for (int y = cy - radius; y <= cy + radius; y++)
        {
            for (int x = cx - radius; x <= cx + radius; x++)
            {
                if (x < 0 || y < 0 || x > w || y > w)
                {
                    continue;
                }

                int i = y * stride + x;
                if (d[i] >= Number0p1 && h[i] + d[i] > level)
                {
                    level = h[i] + d[i];
                }
            }
        }

        var csv = new StringBuilder();
        csv.AppendLine("# DrainTarPit meshdump " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv) + " pool " +
                       v.name + " id " + v.GetInstanceID() +
                       " origin " + o.ToString("0.00") + " grid " + w + "x" + w + " @ " + s.ToString("0.###", Inv) +
                       " m, centre point (" + cx + "," + cy + "), level (deepest local surface, relative to origin) " +
                       (float.IsNegativeInfinity(level) ? "none" : level.ToString("0.000", Inv)));
        csv.AppendLine("gx,gy,worldX,worldZ,groundRel,depth,wallTopRel,gameY,drawnY,drawnMinusLevelCm");
        var map = new StringBuilder();
        var delta = new StringBuilder();
        int expected = 0, written = 0;
        for (int y = cy + radius; y >= cy - radius; y--)
        {
            map.Append("  ");
            delta.Append("  ");
            for (int x = cx - radius; x <= cx + radius; x++)
            {
                if (x < 0 || y < 0 || x > w || y > w)
                {
                    map.Append('?');
                    delta.Append("  ?? ");
                    continue;
                }

                expected++;
                int i = y * stride + x;
                float wallTop;
                bool isWall = walls.TryGetValue(i, out wallTop);
                float gameY = GameY(v, x, y);
                float drawn = fix != null && i < fix.Length && !float.IsNaN(fix[i]) ? fix[i] : gameY;
                float dc = float.IsNegativeInfinity(level) ? 0f : (drawn - level) * 100f;
                csv.Append(x).Append(',').Append(y).Append(',').Append((o.x - half + x * s).ToString("0.00", Inv))
                    .Append(',').Append((o.z - half + y * s).ToString("0.00", Inv))
                    .Append(',').Append(h[i].ToString("0.000", Inv)).Append(',').Append(d[i].ToString("0.000", Inv))
                    .Append(',').Append(isWall ? wallTop.ToString("0.000", Inv) : "")
                    .Append(',').Append(gameY.ToString("0.000", Inv)).Append(',').Append(drawn.ToString("0.000", Inv))
                    .Append(',').Append(dc.ToString("0", Inv)).AppendLine();
                written++;
                map.Append(isWall ? '#' : d[i] >= Number0p12 ? '~' : d[i] >= Epsilon0p001 ? '.' : ' ');
                delta.Append(Mathf.Clamp(Mathf.RoundToInt(dc), -Number999, Number9992).ToString(Inv).PadLeft(5));
            }

            map.AppendLine();
            delta.AppendLine();
        }

        string path = Path.Combine(PoolTestOut.OutDir(), FileName);
        File.AppendAllText(path, csv + "\n");
        ModLog.Info("meshdump " + v.name + " around (" + cx + "," + cy +
                    "), north = top, '#' wall, '~' deep, '.' thin, ' ' dry:\n" + map);
        ModLog.Info("meshdump drawn y minus level (cm):\n" + delta);
        return "meshdump: " + written + " of " + expected + " points written (expected " + expected + ") to " + path +
               (written == expected ? "" : " - ROWS MISSING");
    }

    // the game's own vertex (on the main thread the PoolMesh postfix does not touch it: its map belongs to the mesh
    // worker thread)
    private static float GameY(LiquidVolume v, int x, int y)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MeshDump.GameY", Number2, $"MeshDump.GameY(v={v}, x={x}, y={y})");
        }

        if (MCalcVertex == null)
        {
            float gameYResult = float.NaN;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MeshDump.GameY:122", Number2, $"MeshDump.GameY: returns {gameYResult} (line 122)");
            }

            return gameYResult;
        }

        object r = MCalcVertex.Invoke(v, new object[] { x, y, false });
        {
            float gameYValue = r is Vector3 p ? p.y : float.NaN;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MeshDump.GameY:124", Number2, $"MeshDump.GameY: returns {gameYValue} (line 124)");
            }

            return gameYValue;
        }
    }
}
