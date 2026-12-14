// Plugin.cs - T-069 (user, 2026-10-21): the pools the pump makes (tar and water), pumping water, ...

using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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
[BepInDependency(KydlCore.Bootstrap.Plugin.ModGuid, "1.2.4")]
[BepInDependency(DrainTarPit.Plugin.ModGuid)]
// Network check: ModSync.cs (KydlCore 1.2.0 KyNetwork, EveryoneMustHave - MIGRATION_PLAN part 0).
[SuppressMessage("Major Code Smell", "S2931:Classes with \"IDisposable\" members should implement \"IDisposable\"",
    Justification = "The plugin and its watcher live as long as the game process")]
[SuppressMessage("Major Code Smell", "S2696:Instance members should not write to \"static\" fields",
    Justification = "The plugin instance sets its own static singleton once in Awake")]
[SuppressMessage("Major Code Smell", "S2339:Public constant members should not be used",
    Justification = "Public constants are the stable ZDO/prefab keys that other mods and saved worlds read")]
[SuppressMessage("Major Code Smell", "S2223:Non-constant static fields should not be visible",
    Justification = "Config entries are assigned when the settings load (BepInEx Bind); they cannot be readonly")]
[SuppressMessage("Major Code Smell", "S1200:Classes should not be coupled to too many other classes",
    Justification = "Composition root of the feature; splitting would only move the same dependencies")]
[SuppressMessage("Major Code Smell", "S4055:String literals should not be duplicated or localized",
    Justification = "Log lines are developer text; player-facing text goes through KydlCore Loc (gate G22 checks it)")]
public class Plugin : BaseUnityPlugin
{
    private const double Number2 = 2d;
    private const int Number200 = 200;
    private const int Number50 = 50;
    private const int Number6 = 6;

    public const string ModGuid = "com.kydldev.WaterAndTarPools";
    public const string ModName = "WaterAndTarPools";
    public const string ModVersion = "2.0.3";
    public const string BundleName = "waterandtarpools";

    internal static Plugin Instance;

    private static bool _signRegistered;
    private static int _mainThread;
    private static readonly ConcurrentQueue<string> Deferred = new();
    private Harmony _harmony;
    private ModInstaller _installer;

    /// The water assets (pool water shader DTP/PoolWater + the style materials), built in WaterAndTarPools-Unity
    /// (T-071: only this mod ships them).
    internal static AssetBundle Bundle { get; private set; }

    private void Awake()
    {
        Instance = this;
        ModLog.Init(Logger, ModName, () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value);
        ModLog.Info(ModName + " " + ModVersion + " loaded (dll built " +
                    File.GetLastWriteTime(typeof(Plugin).Assembly.Location).ToString("yyyy-MM-dd HH:mm:ss") +
                    ")");
        _mainThread = Thread.CurrentThread.ManagedThreadId;
        RuleLog.Sink = LogFromAnyThread; // the pure code logs through ModLog (PROJECT_RULES 8, KydlCore D-103)
        RuleLog.DebugOn = () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value;
        Loc.Register(WtpText.En); // the texts of the pool tab, the sign menu and the sign piece (English only)
        ModSettings.Bind(Config);
        int adminShared =
            ModSync.ShareAdminOnly(Config); // network check + server-decided settings (KydlCore KyNetwork)
        OldFiles.Carry();
        Bundle = LoadBundle();
        AudioClip splash =
            Bundle != null
                ? Bundle.LoadAsset<AudioClip>("assets/audio/water_splash.ogg")
                : null; // T-073: in the bundle, not written to disk
        if (splash != null)
        {
            PoolHooks.Clips["water_splash"] = splash;
        }

        ModLog.Verbose("Water splash sound " + (splash != null
            ? "handed to DrainTarPit (" + splash.length.ToString("0.00") + " s)"
            : "not in the water bundle - water pours silently"));

        PoolHooks.PoolsMod = ModName + " " + ModVersion;
        PoolHooks.Deposit = Deposit;
        PoolHooks.WaterColourFor = WaterTint.ColourFor;
        PoolVolumeHooks.Install();
        PoolHooks.Commands["ptest"] = args => PoolTests.Run(args);
        PoolHooks.Commands["meshdump"] = args =>
            DtpCommands.Print(MeshDump.Run(args.Length > 0 && int.TryParse(args[0], out int r) ? r : Number6));
        PoolHooks.Commands["cleanpools"] = CleanPools;

        // the pool sign is cloned from the game's sign, so it needs the vanilla prefabs (KydlCore 1.2.0: also runs when
        // the mod is switched on after they appeared)
        KyPrefabs.WhenVanillaAvailable(RegisterSign);
        // the pools themselves are registered from a ZNetScene.Awake patch (TarPool): this event fires in the main
        // menu, before any ZNetScene exists
        _installer =
            new ModInstaller(Config); // the KY hub tabs (Pools + Settings) and the feature in the FeatureRegistry
        bool installed = _installer.Install();
        Config.SettingChanged += (s, e) =>
        {
            if (_installer != null)
            {
                _installer.Refresh();
            }
        };
        ModLog.Verbose("Plugin: ModInstaller " + (installed ? "installed" : "reported a problem"));
        _harmony = new Harmony(ModGuid);
        PatchInstaller.Apply(_harmony, typeof(Plugin).Assembly);
        ModLog.Info("Hooked into DrainTarPit " + DrainTarPit.Plugin.ModVersion +
                    " (deposits, water colour, pool volume hooks, dtp ptest / meshdump / cleanpools)");
    }

    private void Update()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Plugin.Update", Number2, $"Plugin.Update: pools on={ModSettings.PoolsOn}");
        }

        string queued;
        int drained = 0;
        while (drained < Number50 && Deferred.TryDequeue(out queued))
        {
            ModLog.Verbose("(worker thread) " + queued);
            drained++;
        }

        PoolRegistry.Tick(); // pool list / world style RPCs, registered once per game session
        PoolStyles.Tick(); // an admin changed the world water style -> pools redraw
        if (!ModSettings.PoolsOn)
        {
            PoolSignMenu.Shut("mod switched off");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Plugin.Update:145", Number2,
                        $"Plugin.Update: returns (line 142) - when !ModSettings.PoolsOn: " +
                        $"ModSettings.PoolsOn={ModSettings.PoolsOn}");
                }

                return;
            }
        }

        PoolSignMenu.Tick(); // Escape / walking away closes the sign menu
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"Plugin.OnDestroy: installer present={_installer != null}, harmony present={_harmony != null}");
        }

        if (_installer != null)
        {
            _installer.Uninstall();
            _installer = null;
        }

        if (_harmony != null)
        {
            _harmony.UnpatchSelf();
        }
    }

    /// The pour of a stroke reached the nozzle (DrainTarPit, PoolHooks.Deposit): the liquid goes into a real pool where
    /// the stream lands.
    private static void Deposit(Vector3 at, Vector3 dir, float volume, PumpLiquid liquid)
    {
        if (!ModSettings.PoolsOn)
        {
            ModLog.Verbose("Deposit: " + liquid + " not deposited, [General] Enable Mod or [Pools] Enable is off");
            return;
        }

        bool wanted = liquid == PumpLiquid.Tar
            ? ModSettings.DepositTar.Value
            : liquid == PumpLiquid.Water && ModSettings.DepositWater.Value;
        if (!wanted)
        {
            ModLog.Verbose("Deposit: " + liquid + " not deposited ([General] Deposit" + liquid +
                           " off), it only pours out visually");
            return;
        }

        TarPool.DepositAtNozzle(at, dir, volume, liquid);
    }

    private static void CleanPools(string[] args)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Plugin.CleanPools(args={args})");
        }

        float max = 1f;
        bool small = args.Length > 0 && args[0].ToLowerInvariant() == "small";
        if (small && args.Length > 1 && !float.TryParse(args[1].Replace(',', '.'), NumberStyles.Float,
                CultureInfo.InvariantCulture, out max))
        {
            max = 1f;
        }

        List<string> report =
            small ? PoolDebug.RemoveSmallPumpPools(Mathf.Max(0.01f, max)) : PoolDebug.RemoveJunkPools();
        foreach (string line in report)
        {
            DtpCommands.Print(line);
        }
    }

    /// RuleLog's sink. ModLog writes synchronously into Unity's log, which must not be called off the game thread
    /// (KydlCore ModLog), so a line from a worker thread (the mesh patches) is queued and written by Update on the game
    /// thread.
    private static void LogFromAnyThread(string message)
    {
        if (Thread.CurrentThread.ManagedThreadId == _mainThread)
        {
            ModLog.Verbose(message);
            return;
        }

        if (Deferred.Count < Number200)
        {
            Deferred.Enqueue(message);
        }
    }


    private static void RegisterSign()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Plugin.RegisterSign: sign already registered={_signRegistered}");
        }

        if (_signRegistered)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"Plugin.RegisterSign: returns (line 249) - when _signRegistered: " +
                    $"_signRegistered={_signRegistered}");
            }

            return;
        } // WhenVanillaAvailable runs again on every later ObjectDB copy; the contribution stays registered

        _signRegistered = true;
        PoolSignPiece.Register();
        PoolSignPlacement.LogTargets();
    }

    /// This mod's water bundle: embedded resource, else a file next to the DLL. null = only the Game water style works
    /// (logged).
    private static AssetBundle LoadBundle()
    {
        Assembly asm = typeof(Plugin).Assembly;
        foreach (string res in asm.GetManifestResourceNames())
        {
            if (res != BundleName && !res.EndsWith("." + BundleName))
            {
                continue;
            }

            using (Stream stream = asm.GetManifestResourceStream(res))
            {
                using (var ms = new MemoryStream())
                {
                    if (stream != null)
                    {
                        stream.CopyTo(ms);
                    }

                    var b = AssetBundle.LoadFromMemory(ms.ToArray());
                    if (b != null)
                    {
                        ModLog.Info("Water bundle loaded from the DLL (" + b.GetAllAssetNames().Length + " assets)");
                        return b;
                    }
                }
            }
        }

        string file = Path.Combine(Path.GetDirectoryName(asm.Location) ?? "", BundleName);
        if (File.Exists(file))
        {
            var b = AssetBundle.LoadFromFile(file);
            if (b != null)
            {
                ModLog.Info("Water bundle loaded from " + file);
                return b;
            }
        }

        ModLog.Error("Water bundle '" + BundleName +
                     "' not found: only the Game water style works (Tropical / Lake / Ashlands need it)");
        return null;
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
