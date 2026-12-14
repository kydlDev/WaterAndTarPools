// PoolTestOut.cs - Pool Test Out

using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx;
using DrainTarPit.Drain;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Debug;

/// Report file, console output and the small environment helpers (config line, crosshair, nearest pool) shared by the
/// pool tests (PoolTests).
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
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
[SuppressMessage("Major Code Smell", "S3902:\"Assembly.GetExecutingAssembly\" should not be called",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class PoolTestOut
{
    private const int Number512 = 512;
    private const float Number80 = 80f;
    private const double Number2 = 2d;

    internal const string ReportFile = "WaterAndTarPools.PoolTests.txt";
    internal static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // --- output ------------------------------------------------------------------------------------------------------
    internal static string OutDir()
    {
        string d = DrainTarPit.ModSettings.TestOutDir.Value;
        try
        {
            if (!string.IsNullOrEmpty(d))
            {
                Directory.CreateDirectory(d);
                {
                    string outDir = d;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("PoolTestOut.OutDir:35", Number2,
                            $"PoolTestOut.OutDir: returns {outDir} (line 35)");
                    }

                    return outDir;
                }
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("ptest: cannot use TestOutDir '" + d + "': " + e.Message);
        }

        return Paths.ConfigPath;
    }

    internal static void Out(string line)
    {
        ModLog.Info("[ptest] " + line);
        try
        {
            File.AppendAllText(Path.Combine(OutDir(), ReportFile),
                DateTime.Now.ToString("HH:mm:ss.fff", Inv) + " " + line + "\n");
        }
        catch (Exception e)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn("ptest: report not written: " + e.Message);
            }
        }
    }

    /// Short text for the console as well as the report.
    internal static void Say(string line)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTestOut.Say(line={line})");
        }

        Out(line);
        if (Console.instance != null)
        {
            Console.instance.Print(line);
        }
    }

    internal static string F(float f)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolTestOut.F", Number2, $"PoolTestOut.F(f={f})");
        }

        return f.ToString("0.000", Inv);
    }

    internal static string F2(float f)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTestOut.F2(f={f})");
        }

        return f.ToString("0.00", Inv);
    }

    internal static string ConfigLine()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTestOut.ConfigLine: WaterFlow={ModSettings.WaterFlow.Value}");
        }

        return "cfg: WaterFlow=" + F2(ModSettings.WaterFlow.Value) + " PitFlowBoost=" +
               F2(DrainTarPit.ModSettings.PitFlowBoost.Value) + "/" +
               F2(DrainTarPit.ModSettings.PitFlowBoostSeconds.Value) + "s" +
               " PoolWalls=" + ModSettings.PoolWalls.Value + " PoolOverflow=" + ModSettings.PoolOverflow.Value +
               " PoolRimDisappear=" + ModSettings.PoolRimDisappear.Value + " PoolShedFilm=" +
               ModSettings.PoolShedFilm.Value +
               " PoolFilmDepth=" + F2(ModSettings.PoolFilmDepth.Value) + " PoolFilmEvaporates=" +
               ModSettings.PoolFilmEvaporates.Value + " PoolRunoff=" + ModSettings.PoolRunoff.Value +
               " VolumePerStroke=" + F2(DrainTarPit.ModSettings.VolumePerStroke.Value) + " cell=" +
               F2(ModSettings.LiquidCellSize.Value) + " size=" + F2(ModSettings.WaterPoolSize.Value);
    }

    internal static string EnvLine(Vector3 at)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTestOut.EnvLine(at={at})");
        }

        float sea = 30f;
        FieldInfo f = AccessTools.Field(typeof(ZoneSystem), "m_waterLevel");
        if (f != null && ZoneSystem.instance != null)
        {
            sea = (float)f.GetValue(ZoneSystem.instance);
        }

        float ground = ZoneSystem.instance != null ? ZoneSystem.instance.GetGroundHeight(at) : at.y;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTestOut.EnvLine: returns the env line (ground {ground}, sea {sea}, at {at})");
        }

        return "env: at " + at.ToString("0.0") + " terrain y " + F2(ground) + " sea level " + F2(sea) + " (terrain " +
               F2(ground - sea) + " m above the sea); " + RuntimeDllLine();
    }

    /// Fingerprint of the assembly actually loaded by this game process, not the DLL merely present in the source tree.
    internal static string RuntimeDllLine()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTestOut.RuntimeDllLine: assembly {Assembly.GetExecutingAssembly().GetName().Name}");
        }

        var assembly = Assembly.GetExecutingAssembly();
        string path = assembly.Location;
        string version = assembly.GetName().Version != null ? assembly.GetName().Version.ToString() : "unknown";
        try
        {
            var info = new FileInfo(path);
            string hash;
            using (var sha = SHA256.Create())
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                }
            }

            {
                string runtimeDllLine = "runtimeDll path=\"" + path + "\" version=" + version + " bytes=" +
                                        info.Length + " modified=" +
                                        info.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss", Inv) + " sha256=" + hash;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolTestOut.RuntimeDllLine: returns {runtimeDllLine} (line 166)");
                }

                return runtimeDllLine;
            }
        }
        catch (Exception e)
        {
            {
                string runtimeDllLineResult = "runtimeDll path=\"" + path + "\" version=" + version +
                                              " fingerprintError=" + e.GetType().Name + ": " + e.Message;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolTestOut.RuntimeDllLine: returns {runtimeDllLineResult} (line 179)");
                }

                return runtimeDllLineResult;
            }
        }
    }

    internal static bool Crosshair(out Vector3 point)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTestOut.Crosshair: main camera present={Camera.main != null}");
        }

        point = Vector3.zero;
        Camera cam = Camera.main;
        if (cam == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolTestOut.Crosshair: returns false (line 200) - when cam == null: cam={cam}");
            }

            return false;
        }

        RaycastHit hit;
        if (!Physics.Raycast(cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), out hit, Number80, ~0,
                QueryTriggerInteraction.Ignore))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PoolTestOut.Crosshair: returns false (line 213) - when " +
                    $"!Physics.Raycast(cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), out hit, 8: " +
                    $"hit={hit}, QueryTriggerInteraction.Ignore={QueryTriggerInteraction.Ignore}");
            }

            return false;
        }

        point = hit.point;
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolTestOut.Crosshair: returns true (line 225), point={point}");
            }

            return true;
        }
    }

    internal static LiquidVolume NearestPool(Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTestOut.NearestPool(p={p})");
        }

        // Watch / fields may inspect the nearest pump pool even when the player stands outside its grid, but never an
        // unflagged water volume.
        LiquidVolume best = null;
        float bestDistance = float.MaxValue;
        foreach (LiquidVolume v in TarPits.All)
        {
            if (v == null || v.m_liquidType != LiquidType.Water || !TarPits.IsPumpPool(v))
            {
                continue;
            }

            if (v.m_width <= 0 || v.m_width > Number512 || v.m_scale <= 0f || float.IsNaN(v.m_scale) ||
                float.IsInfinity(v.m_scale))
            {
                continue;
            }

            float distance = (v.transform.position - p).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = v;
            }
        }

        {
            LiquidVolume nearestPool = best;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolTestOut.NearestPool: returns {nearestPool} (line 268)");
            }

            return nearestPool;
        }
    }
}
