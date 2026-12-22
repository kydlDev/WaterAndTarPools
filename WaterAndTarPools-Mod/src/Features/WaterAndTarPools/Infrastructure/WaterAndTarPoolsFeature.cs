// WaterAndTarPoolsFeature.cs - The whole mod as one feature (same decision as DrainTarPit, 2026-11-03). Gate: ...

using KydlCore.Common;
using KydlCore.Core;
using WaterAndTarPools.Core;

namespace WaterAndTarPools;

/// <summary>
///     The whole mod as one feature (same decision as DrainTarPit, 2026-11-03). Gate: [General] Enable Mod, DrainTarPit
///     on, and at least one of [Pools] / [Effects] / [Visuals] Enable. The section switches keep gating their own parts
///     inside the working code (read every time, so they work live); Start / Stop only carry the <see cref="Running" />
///     flag.
/// </summary>
internal sealed class WaterAndTarPoolsFeature : IFeature
{
    internal const string FeatureId = "waterandtarpools";

    /// <summary>True between Start and Stop.</summary>
    internal static bool Running { get; private set; }

    public string Id => FeatureId;

    public bool IsEnabled()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"WaterAndTarPoolsFeature.IsEnabled: running={Running}");
        }

        bool all = ModSettings.EnableMod != null && ModSettings.EnableMod.Value && DrainTarPit.ModSettings.On;
        bool pools = ModSettings.PoolsEnable != null && ModSettings.PoolsEnable.Value;
        bool effects = ModSettings.EffectsEnable != null && ModSettings.EffectsEnable.Value;
        bool visuals = ModSettings.VisualsEnable != null && ModSettings.VisualsEnable.Value;
        bool any = pools || effects || visuals;
        {
            bool isEnabled = Functions.IsOn(all, any);
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"WaterAndTarPoolsFeature.IsEnabled: returns {isEnabled} (line 27)");
            }

            return isEnabled;
        }
    }

    public bool Start()
    {
        Running = true;
        ModLog.Verbose($"WaterAndTarPoolsFeature.Start: started, returns {Running}");
        return Running;
    }

    public bool Stop()
    {
        Running = false;
        ModLog.Verbose($"WaterAndTarPoolsFeature.Stop: stopped, returns {!Running}");
        return !Running;
    }
}
