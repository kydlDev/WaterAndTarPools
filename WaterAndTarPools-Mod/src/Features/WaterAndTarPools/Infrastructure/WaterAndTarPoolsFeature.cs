// WaterAndTarPoolsFeature.cs - The whole mod as one feature (same decision as DrainTarPit, 2026-11-03). Gate: ...

using System.Diagnostics.CodeAnalysis;
using KydlCore.Common;
using KydlCore.Core;
using WaterAndTarPools.Core;

namespace WaterAndTarPools;

/// <summary>
///     The whole mod as one feature (same decision as DrainTarPit, 2026-11-03). Gate: [General] Enable Mod, DrainTarPit
///     on, and at least one of [Pools] / [Effects] / [Visuals] Enable.
///     The section switches keep gating their own parts inside the working code (read every time, so they work live);
///     Start / Stop only carry the <see cref="Running" /> flag.
/// </summary>
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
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
        bool any = (ModSettings.PoolsEnable != null && ModSettings.PoolsEnable.Value)
                   || (ModSettings.EffectsEnable != null && ModSettings.EffectsEnable.Value)
                   || (ModSettings.VisualsEnable != null && ModSettings.VisualsEnable.Value);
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
