// ModInstaller.cs - The start and the end of the mod: its page in the F6 menu and its features.

using System.Collections.Generic;
using BepInEx.Configuration;
using KydlCore.Common;
using KydlCore.Core;
using KydlCore.Features.Hub.Contracts;
using WaterAndTarPools.Presentation.Hub.Registration;

namespace WaterAndTarPools.Bootstrap;

/// <summary>
///     Starts and stops the mod: its page in the F6 menu and its features (through KydlCore's KyModInstaller).
/// </summary>
internal sealed class ModInstaller : KyModInstaller
{
    private const int SettingsPlace = 1;

    internal ModInstaller(ConfigFile config) : base(Plugin.ModGuid, "Water And Tar Pools", config)
    {
        ModLog.Verbose($"ModInstaller: made for {Title}");
    }

    internal static ModInstaller Current => Find<ModInstaller>();

    /// <inheritdoc />
    protected override int SettingsOrder => SettingsPlace;

    /// <inheritdoc />
    protected override IEnumerable<IFeature> CreateFeatures()
    {
        var features = new IFeature[] { new WaterAndTarPoolsFeature() };
        ModLog.Verbose($"ModInstaller.CreateFeatures: returns {features.Length} feature(s)");
        return features;
    }

    /// <inheritdoc />
    protected override bool RegisterPage()
    {
        bool pageAdded = base.RegisterPage();
        bool tabsAdded = HubTabs.AddPoolsTab();
        bool added = pageAdded && tabsAdded;
        ModLog.Verbose($"ModInstaller.RegisterPage: returns {added}");
        return added;
    }

    /// <inheritdoc />
    protected override bool UnregisterPage()
    {
        bool pageGone = base.UnregisterPage();
        bool tabsGone = HubTabs.RemovePoolsTab();
        bool gone = pageGone && tabsGone;
        ModLog.Verbose($"ModInstaller.UnregisterPage: returns {gone}");
        return gone;
    }
}
