// PluginHooks.cs - the hooks of this mod into DrainTarPit (pump deposit, water colour, commands), split out of
// PluginBoot (Sonar S1200).

using System.Collections.Generic;
using System.Globalization;
using DrainTarPit;
using DrainTarPit.Debug;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Debug;
using WaterAndTarPools.Drain;
using WaterAndTarPools.Visuals;

namespace WaterAndTarPools;

internal static class PluginHooks
{
    private const int DefaultDumpRadius = 6;

    internal static void HandSplashToDrainTarPit(AssetBundle bundle)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PluginHooks.HandSplashToDrainTarPit: bundle present={bundle != null}");
        }

        AudioClip splash = bundle != null
            ? bundle.LoadAsset<AudioClip>("assets/audio/water_splash.ogg")
            : null; // T-073: in the bundle, not written to disk
        if (splash != null)
        {
            PoolHooks.Clips["water_splash"] = splash;
        }

        ModLog.Verbose("Water splash sound " + (splash != null
            ? "handed to DrainTarPit (" + splash.length.ToString("0.00") + " s)"
            : "not in the water bundle - water pours silently"));
    }

    internal static void WireHooks()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"PluginHooks.WireHooks: {Plugin.ModName} {Plugin.ModVersion} hooks into DrainTarPit's pump");
        }

        PoolHooks.PoolsMod = Plugin.ModName + " " + Plugin.ModVersion;
        PoolHooks.Deposit = Deposit;
        PoolHooks.WaterColourFor = WaterTint.ColourFor;
        PoolVolumeHooks.Install();
        PoolHooks.Commands["ptest"] = args => PoolTests.Run(args);
        PoolHooks.Commands["meshdump"] = args =>
            DtpCommands.Print(
                MeshDump.Run(args.Length > 0 && int.TryParse(args[0], out int r) ? r : DefaultDumpRadius));
        PoolHooks.Commands["cleanpools"] = CleanPools;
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
}
