// HubTabs.cs - What WaterAndTarPools declares to the KY hub (F6, MIGRATION_DECISIONS B11): its title, ...

using BepInEx.Configuration;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using WaterAndTarPools.Signs;

namespace WaterAndTarPools.Presentation.Hub.Registration;

/// <summary>
///     What WaterAndTarPools declares to the KY hub (F6, MIGRATION_DECISIONS B11): its title, the Pools page (PoolMenu)
///     and the settings tab (every config entry).
/// </summary>
internal static class HubTabs
{
    /// <summary>The Pools tab (described page, refreshed while open). Expected outcome: true when it is
    /// there.</summary>
    internal static bool AddPoolsTab()
    {
        PoolMenu.Register();
        bool added = KyHub.HasTab(Plugin.ModGuid, PoolMenu.TabId);
        ModLog.Verbose($"HubTabs.AddPoolsTab: returns {added}");
        return added;
    }

    /// <summary>Removes the Pools tab. Expected outcome: true when it is gone.</summary>
    internal static bool RemovePoolsTab()
    {
        KyHub.RemoveTab(Plugin.ModGuid, PoolMenu.TabId);
        PoolMenu.Unregister();
        bool gone = !KyHub.HasTab(Plugin.ModGuid, PoolMenu.TabId);
        ModLog.Verbose($"HubTabs.RemovePoolsTab: returns {gone}");
        return gone;
    }
}
