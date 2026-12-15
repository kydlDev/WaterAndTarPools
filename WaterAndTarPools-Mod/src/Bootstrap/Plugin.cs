// Plugin.cs - T-069 (user, 2026-10-21): the pools the pump makes (tar and water), pumping water, ...

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using BepInEx;
using DrainTarPit;
using DrainTarPit.Debug;
using DrainTarPit.Drain;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Bootstrap;
using WaterAndTarPools.Core;
using WaterAndTarPools.Debug;
using WaterAndTarPools.Drain;
using WaterAndTarPools.Signs;
using WaterAndTarPools.Visuals;

// T-070: the user's KydlTools mod (never published) holds the live water editor, which works on this mod's internals
[assembly: InternalsVisibleTo("KydlTools")]
[assembly: InternalsVisibleTo("WaterAndTarPools.UnitTests")]

namespace WaterAndTarPools;

/// <summary>
///     T-069 (user, 2026-10-21): the pools the pump makes (tar and water), pumping water, water styles, pool signs and
///     the pool menu, fish in pools and the jump boost - split out of DrainTarPit. Needs DrainTarPit (hard dependency):
///     it hooks into DrainTarPit's pump through PoolHooks.
/// </summary>
[BepInPlugin(ModGuid, ModName, ModVersion)]
[BepInDependency("com.kydldev.KydlCore", "1.3.0")]
[BepInDependency("com.kydldev.DrainTarPit")]
// Network check: ModSync.cs (KydlCore 1.2.0 KyNetwork, EveryoneMustHave - MIGRATION_PLAN part 0).
public sealed class Plugin : BaseUnityPlugin, IDisposable
{
    internal const string ModGuid = "com.kydldev.WaterAndTarPools";
    internal const string ModName = "WaterAndTarPools";
    internal const string ModVersion = "2.0.3";
    internal const string BundleName = "waterandtarpools";

    private const double Number2 = 2d;

    private Harmony _harmony;
    private ModInstaller _installer;

    internal static Plugin Instance { get; set; }

    /// The water assets (see PluginBoot.Bundle).
    internal static AssetBundle Bundle => PluginBoot.Bundle;

    private void Awake()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Plugin.Awake: starting {ModName} {ModVersion}");
        }

        _harmony = PluginBoot.Start(this, Logger);
    }

    /// The KY hub tabs (Pools + Settings) and the feature in the FeatureRegistry. The pools themselves are registered
    /// from a ZNetScene.Awake patch (TarPool): the KyPrefabs event fires in the main menu, before any ZNetScene exists.
    internal void StartInstaller()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Plugin.StartInstaller: creating the ModInstaller for {Config.ConfigFilePath}");
        }

        _installer = new ModInstaller(Config);
        bool installed = _installer.Install();
        Config.SettingChanged += (s, e) =>
        {
            if (_installer != null)
            {
                _installer.Refresh();
            }
        };
        ModLog.Verbose("Plugin: ModInstaller " + (installed ? "installed" : "reported a problem"));
    }

    private void Update()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Plugin.Update", Number2, $"Plugin.Update: pools on={ModSettings.PoolsOn}");
        }

        PluginBoot.DrainDeferred();
        PoolRegistry.Tick(); // pool list / world style RPCs, registered once per game session
        PoolStyles.Tick(); // an admin changed the world water style -> pools redraw
        if (!ModSettings.PoolsOn)
        {
            PoolSignMenu.Shut("mod switched off");
            if (RuleLog.IsOn())
            {
                ModLog.Every("Plugin.Update:returns", Number2,
                    $"Plugin.Update: returns - pools are off (PoolsOn={ModSettings.PoolsOn})");
            }

            return;
        }

        PoolSignMenu.Tick(); // Escape / walking away closes the sign menu
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Plugin.OnDestroy: disposing, installer present={_installer != null}");
        }

        Dispose();
    }

    /// Takes the KY hub tabs and the patches away again.
    public void Dispose()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"Plugin.Dispose: installer present={_installer != null}, harmony present={_harmony != null}");
        }

        if (_installer != null)
        {
            _installer.Uninstall();
            _installer = null;
        }

        if (_harmony != null)
        {
            _harmony.UnpatchSelf();
            _harmony = null;
        }
    }

    internal void RunCoroutine(IEnumerator routine)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Plugin.RunCoroutine", Number2, $"Plugin.RunCoroutine(routine={routine})");
        }

        StartCoroutine(routine);
    }
}
