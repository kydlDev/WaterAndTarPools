using System.Collections.Generic;
using System.IO;
using BepInEx;
using DrainTarPit;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Drain;
using WaterAndTarPools.Ui;
using WaterAndTarPools.Visuals;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

/// <summary>
/// T-023 (d) (e): which water style a pool shows ON THIS PC. Order: the player's own choice for that pool (pool menu, F9; only for pools
/// with a named sign, saved per world on this PC: BepInEx/config/DrainTarPit.PoolStyles/&lt;world&gt;.txt) - the world style an admin set
/// (world-saved global key, PoolRegistry) - this PC's [Visuals] WaterStyle. Three players can see three styles on the same pool.
/// </summary>
internal static class PoolStyles
{
    static readonly Dictionary<string, WaterStyleOption> Mine = new();
    static string _loadedFor;
    static string _lastWorldKey = "";
    static float _nextWorldCheck;
    static readonly Dictionary<LiquidVolume, PoolSign> SignOf = new();
    static int _signGen = -1;

    // --- world style (admin) --------------------------------------------------------------------------------------------
    /// The world style an admin set, or null when none was set in this world.
    internal static WaterStyleOption? World()
    {
        if (RuleLog.IsOn()) ModLog.Every("PoolStyles.World", 2d, $"PoolStyles.World: world state ready={(ZoneSystem.instance != null)}");
        string v;
        WaterStyleOption s;
        if (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(PoolRegistry.WorldKey, out v) && System.Enum.TryParse(v, true, out s)) { var returnedAt36 = s; if (RuleLog.IsOn()) ModLog.Every("PoolStyles.World:36", 2d, $"PoolStyles.World: returns {returnedAt36} (line 36)"); return returnedAt36; }
        { if (RuleLog.IsOn()) ModLog.Every("PoolStyles.World:37", 2d, $"PoolStyles.World: returns null (line 37), world state ready={(ZoneSystem.instance != null)}"); return null; }
    }

    /// What a pool without a personal choice shows: the world style, else this PC's config.
    internal static WaterStyleOption Default
    {
        get
        {
            var w = World();
            return w ?? (ModSettings.WaterStyle != null ? ModSettings.WaterStyle.Value : WaterStyleOption.Game);
        }
    }

    /// Called every frame (Plugin.Update): notices a changed world style (an admin changed it) once a second and redraws the pools.
    internal static void Tick()
    {
        if (Time.unscaledTime < _nextWorldCheck) { if (RuleLog.IsOn()) ModLog.Every("PoolStyles.Tick:53", 2d, $"PoolStyles.Tick: returns (line 53) - when Time.unscaledTime < _nextWorldCheck: Time.unscaledTime={(Time.unscaledTime)}, _nextWorldCheck={(_nextWorldCheck)}"); return; }
        _nextWorldCheck = Time.unscaledTime + 1f;
        var w = World();
        string key = w.HasValue ? w.Value.ToString() : "";
        if (key == _lastWorldKey) { if (RuleLog.IsOn()) ModLog.Every("PoolStyles.Tick:57", 2d, $"PoolStyles.Tick: returns (line 57) - when key == _lastWorldKey: key={(key)}, _lastWorldKey={(_lastWorldKey)}"); return; }
        ModLog.Verbose("PoolStyles: world water style " + (key.Length == 0 ? "not set (each PC's config)" : key) + " (was " + (_lastWorldKey.Length == 0 ? "not set" : _lastWorldKey) + ")");
        _lastWorldKey = key;
        PoolWater.RequestRefresh();
    }

    // --- personal choice per pool -------------------------------------------------------------------------------------------
    static string FileFor()
    {
        if (RuleLog.IsOn()) ModLog.Every("PoolStyles.FileFor", 2d, $"PoolStyles.FileFor: world present={(ZNet.World != null)}");
        var w = ZNet.World;
        string world = w != null ? w.m_name + "_" + w.m_uid : "unknown";
        foreach (char c in Path.GetInvalidFileNameChars()) world = world.Replace(c, '_');
        { var returnedAt70 = Path.Combine(Path.Combine(Paths.ConfigPath, "WaterAndTarPools.PoolStyles"), world + ".txt"); if (RuleLog.IsOn()) ModLog.Every("PoolStyles.FileFor:70", 2d, $"PoolStyles.FileFor: returns {returnedAt70} (line 70)"); return returnedAt70; }
    }

    static void Load()
    {
        string file = FileFor();
        if (_loadedFor == file) { if (RuleLog.IsOn()) ModLog.Every("PoolStyles.Load:76", 2d, $"PoolStyles.Load: returns (line 76) - when _loadedFor == file: _loadedFor={(_loadedFor)}, file={(file)}"); return; }
        _loadedFor = file;
        Mine.Clear();
        try
        {
            if (File.Exists(file))
                foreach (var line in File.ReadAllLines(file))
                {
                    int eq = line.IndexOf('=');
                    WaterStyleOption s;
                    if (eq > 0 && System.Enum.TryParse(line.Substring(eq + 1).Trim(), true, out s)) Mine[line.Substring(0, eq).Trim()] = s;
                }
            ModLog.Verbose("PoolStyles: " + Mine.Count + " personal pool style(s) loaded from " + file);
        }
        catch (IOException e) { ModLog.Warn("PoolStyles: could not read " + file + ": " + e.Message); }
        catch (System.UnauthorizedAccessException e) { ModLog.Warn("PoolStyles: no permission to read " + file + ": " + e.Message); }
    }

    /// This player's choice for the pool of sign `signId`, or null (= Default).
    internal static WaterStyleOption? MineFor(string signId)
    {
        if (RuleLog.IsOn()) ModLog.Every("PoolStyles.MineFor", 2d, $"PoolStyles.MineFor(signId={signId})");
        Load();
        WaterStyleOption s;
        { var returnedAt100 = signId != null && Mine.TryGetValue(signId, out s) ? s : (WaterStyleOption?)null; if (RuleLog.IsOn()) ModLog.Every("PoolStyles.MineFor:100", 2d, $"PoolStyles.MineFor: returns {returnedAt100} (line 100)"); return returnedAt100; }
    }

    /// Sets (or with null clears) this player's choice for a pool and saves the file. Returns the number of personal choices now.
    internal static int SetMine(string signId, WaterStyleOption? style)
    {
        Load();
        if (style.HasValue) Mine[signId] = style.Value; else Mine.Remove(signId);
        string file = FileFor();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var lines = new List<string>();
            foreach (var kv in Mine) lines.Add(kv.Key + "=" + kv.Value);
            File.WriteAllLines(file, lines.ToArray());
            ModLog.Verbose("PoolStyles: pool " + signId + " -> " + (style.HasValue ? style.Value.ToString() : "world / default") + ", saved to " + file);
        }
        catch (IOException e) { ModLog.Warn("PoolStyles: could not save " + file + ": " + e.Message); }
        catch (System.UnauthorizedAccessException e) { ModLog.Warn("PoolStyles: no permission to save " + file + ": " + e.Message); }
        PoolWater.RequestRefresh();
        { var returnedAt120 = Mine.Count; if (RuleLog.IsOn()) ModLog.Every("PoolStyles.SetMine:120", 2d, $"PoolStyles.SetMine: returns {returnedAt120} (line 120)"); return returnedAt120; }
    }

    // --- what a pool shows ----------------------------------------------------------------------------------------------------
    /// The style the pool `v` shows on this PC (called when the pool redraws, PoolWater).
    internal static WaterStyleOption For(LiquidVolume v)
    {
        if (RuleLog.IsOn()) ModLog.Every("PoolStyles.For", 2d, $"PoolStyles.For(v={v})");
        var sign = SignFor(v);
        var mine = sign != null ? MineFor(sign.Id) : null;
        { var returnedAt130 = mine ?? Default; if (RuleLog.IsOn()) ModLog.Every("PoolStyles.For:130", 2d, $"PoolStyles.For: returns {returnedAt130} (line 130)"); return returnedAt130; }
    }

    /// The loaded named sign standing on / next to the pool (cached until a sign loads, unloads or is renamed).
    static PoolSign SignFor(LiquidVolume v)
    {
        if (_signGen != PoolSign.Generation) { SignOf.Clear(); _signGen = PoolSign.Generation; }
        PoolSign found;
        if (SignOf.TryGetValue(v, out found)) { var returnedAt138 = found; if (RuleLog.IsOn()) ModLog.Every("PoolStyles.SignFor:138", 2d, $"PoolStyles.SignFor: returns {returnedAt138} (line 138)"); return returnedAt138; }
        found = null;
        foreach (var s in PoolSign.Loaded)
            if (s != null && !string.IsNullOrEmpty(s.SignName) && s.Pool() == v) { found = s; break; }
        SignOf[v] = found;
        ModLog.Verbose("PoolStyles: pool " + v.name + " at " + v.transform.position.ToString("0") + " has " + (found != null ? "sign '" + found.SignName + "' (" + found.Id + ")" : "no named sign"));
        return found;
    }
}
