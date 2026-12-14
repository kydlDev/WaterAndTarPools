// PoolStyles.cs - T-023 (d) (e): which water style a pool shows ON THIS PC. Order: the player's own ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using BepInEx;
using DrainTarPit;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Visuals;

namespace WaterAndTarPools.Signs;

/// <summary>
///     T-023 (d) (e): which water style a pool shows ON THIS PC. Order: the player's own choice for that pool (pool
///     menu, F9; only for pools with a named sign, saved per world on this PC:
///     BepInEx/config/DrainTarPit.PoolStyles/&lt;world&gt;.txt) - the world style an admin set (world-saved global key,
///     PoolRegistry) - this PC's [Visuals] WaterStyle. Three players can see three styles on the same pool.
/// </summary>
[SuppressMessage("Major Code Smell",
    "S134:Control flow statements \"if\", \"for\", \"while\", \"switch\" and \"try\" should not be nested too deeply",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static class PoolStyles
{
    private const double Number2 = 2d;

    private static readonly Dictionary<string, WaterStyleOption> Mine = new();
    private static string _loadedFor;
    private static string _lastWorldKey = "";
    private static float _nextWorldCheck;
    private static readonly Dictionary<LiquidVolume, PoolSign> SignOf = new();
    private static int _signGen = -1;

    /// What a pool without a personal choice shows: the world style, else this PC's config.
    internal static WaterStyleOption Default
    {
        get
        {
            WaterStyleOption? w = World();
            return w ?? (ModSettings.WaterStyle != null ? ModSettings.WaterStyle.Value : WaterStyleOption.Game);
        }
    }

    // --- world style (admin)
    // --------------------------------------------------------------------------------------------
    /// The world style an admin set, or null when none was set in this world.
    internal static WaterStyleOption? World()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolStyles.World", Number2,
                $"PoolStyles.World: world state ready={ZoneSystem.instance != null}");
        }

        string v;
        WaterStyleOption s;
        if (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(PoolRegistry.WorldKey, out v) &&
            Enum.TryParse(v, true, out s))
        {
            WaterStyleOption worldResult = s;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolStyles.World:36", Number2, $"PoolStyles.World: returns {worldResult} (line 36)");
            }

            return worldResult;
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolStyles.World:37", Number2,
                    $"PoolStyles.World: returns null (line 37), world state ready={ZoneSystem.instance != null}");
            }

            return null;
        }
    }

    /// Called every frame (Plugin.Update): notices a changed world style (an admin changed it) once a second and
    /// redraws the pools.
    internal static void Tick()
    {
        if (Time.unscaledTime < _nextWorldCheck)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolStyles.Tick:53", Number2,
                    $"PoolStyles.Tick: returns (line 53) - when Time.unscaledTime < _nextWorldCheck: " +
                    $"Time.unscaledTime={Time.unscaledTime}, _nextWorldCheck={_nextWorldCheck}");
            }

            return;
        }

        _nextWorldCheck = Time.unscaledTime + 1f;
        WaterStyleOption? w = World();
        string key = w.HasValue ? w.Value.ToString() : "";
        if (key == _lastWorldKey)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolStyles.Tick:57", Number2,
                    $"PoolStyles.Tick: returns (line 57) - when key == _lastWorldKey: key={key}, " +
                    $"_lastWorldKey={_lastWorldKey}");
            }

            return;
        }

        ModLog.Verbose("PoolStyles: world water style " + (key.Length == 0 ? "not set (each PC's config)" : key) +
                       " (was " + (_lastWorldKey.Length == 0 ? "not set" : _lastWorldKey) + ")");
        _lastWorldKey = key;
        PoolWater.RequestRefresh();
    }

    // --- personal choice per pool
    // -------------------------------------------------------------------------------------------
    private static string FileFor()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolStyles.FileFor", Number2, $"PoolStyles.FileFor: world present={ZNet.World != null}");
        }

        World w = ZNet.World;
        string world = w != null ? w.m_name + "_" + w.m_uid : "unknown";
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            world = world.Replace(c, '_');
        }

        {
            string combine = Path.Combine(Path.Combine(Paths.ConfigPath, "WaterAndTarPools.PoolStyles"),
                world + ".txt");
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolStyles.FileFor:70", Number2, $"PoolStyles.FileFor: returns {combine} (line 70)");
            }

            return combine;
        }
    }

    private static void Load()
    {
        string file = FileFor();
        if (_loadedFor == file)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolStyles.Load:76", Number2,
                    $"PoolStyles.Load: returns (line 76) - when _loadedFor == file: _loadedFor={_loadedFor}, " +
                    $"file={file}");
            }

            return;
        }

        _loadedFor = file;
        Mine.Clear();
        try
        {
            if (File.Exists(file))
            {
                foreach (string line in File.ReadAllLines(file))
                {
                    int eq = line.IndexOf('=');
                    WaterStyleOption s;
                    if (eq > 0 && Enum.TryParse(line.Substring(eq + 1).Trim(), true, out s))
                    {
                        Mine[line.Substring(0, eq).Trim()] = s;
                    }
                }
            }

            ModLog.Verbose("PoolStyles: " + Mine.Count + " personal pool style(s) loaded from " + file);
        }
        catch (IOException e)
        {
            ModLog.Warn("PoolStyles: could not read " + file + ": " + e.Message);
        }
        catch (UnauthorizedAccessException e)
        {
            ModLog.Warn("PoolStyles: no permission to read " + file + ": " + e.Message);
        }
    }

    /// This player's choice for the pool of sign `signId`, or null (= Default).
    internal static WaterStyleOption? MineFor(string signId)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolStyles.MineFor", Number2, $"PoolStyles.MineFor(signId={signId})");
        }

        Load();
        WaterStyleOption s;
        {
            WaterStyleOption? mineFor = signId != null && Mine.TryGetValue(signId, out s) ? s : null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolStyles.MineFor:100", Number2, $"PoolStyles.MineFor: returns {mineFor} (line 100)");
            }

            return mineFor;
        }
    }

    /// Sets (or with null clears) this player's choice for a pool and saves the file. Returns the number of personal
    /// choices now.
    internal static int SetMine(string signId, WaterStyleOption? style)
    {
        Load();
        if (style.HasValue)
        {
            Mine[signId] = style.Value;
        }
        else
        {
            Mine.Remove(signId);
        }

        string file = FileFor();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var lines = new List<string>();
            foreach (KeyValuePair<string, WaterStyleOption> kv in Mine)
            {
                lines.Add(kv.Key + "=" + kv.Value);
            }

            File.WriteAllLines(file, lines.ToArray());
            ModLog.Verbose("PoolStyles: pool " + signId + " -> " +
                           (style.HasValue ? style.Value.ToString() : "world / default") + ", saved to " + file);
        }
        catch (IOException e)
        {
            ModLog.Warn("PoolStyles: could not save " + file + ": " + e.Message);
        }
        catch (UnauthorizedAccessException e)
        {
            ModLog.Warn("PoolStyles: no permission to save " + file + ": " + e.Message);
        }

        PoolWater.RequestRefresh();
        {
            int setMine = Mine.Count;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolStyles.SetMine:120", Number2, $"PoolStyles.SetMine: returns {setMine} (line 120)");
            }

            return setMine;
        }
    }

    // --- what a pool shows
    // ----------------------------------------------------------------------------------------------------
    /// The style the pool `v` shows on this PC (called when the pool redraws, PoolWater).
    internal static WaterStyleOption For(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolStyles.For", Number2, $"PoolStyles.For(v={v})");
        }

        PoolSign sign = SignFor(v);
        WaterStyleOption? mine = sign != null ? MineFor(sign.Id) : null;
        {
            WaterStyleOption result = mine ?? Default;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolStyles.For:130", Number2, $"PoolStyles.For: returns {result} (line 130)");
            }

            return result;
        }
    }

    /// The loaded named sign standing on / next to the pool (cached until a sign loads, unloads or is renamed).
    private static PoolSign SignFor(LiquidVolume v)
    {
        if (_signGen != PoolSign.Generation)
        {
            SignOf.Clear();
            _signGen = PoolSign.Generation;
        }

        PoolSign found;
        if (SignOf.TryGetValue(v, out found))
        {
            PoolSign signFor = found;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolStyles.SignFor:138", Number2, $"PoolStyles.SignFor: returns {signFor} (line 138)");
            }

            return signFor;
        }

        found = null;
        foreach (PoolSign s in PoolSign.Loaded)
        {
            if (s != null && !string.IsNullOrEmpty(s.SignName) && s.Pool() == v)
            {
                found = s;
                break;
            }
        }

        SignOf[v] = found;
        ModLog.Verbose("PoolStyles: pool " + v.name + " at " + v.transform.position.ToString("0") + " has " +
                       (found != null ? "sign '" + found.SignName + "' (" + found.Id + ")" : "no named sign"));
        return found;
    }
}
