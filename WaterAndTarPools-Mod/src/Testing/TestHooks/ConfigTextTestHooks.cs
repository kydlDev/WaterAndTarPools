// ConfigTextTestHooks.cs - TestLab hooks: every shown setting of the mod has its texts (the check itself is KydlCore's)

using KydlCore.Common;

namespace WaterAndTarPools.Testing;

/// <summary>TestLab hooks: every shown setting of the mod has its texts. The check itself is KydlCore's.</summary>
internal static class ConfigTextTestHooks
{
    /// <summary>How many texts are missing (0 = all there).</summary>
    [TestHook("waterandtarpools.cfgTextMissing")]
    private static int CfgTextMissing()
    {
        return TestLabSupport.ConfigTextsMissing(Plugin.Instance.Config);
    }

    /// <summary>True when the mod's settings have at least `min` texts.</summary>
    [TestHook("waterandtarpools.cfgTextCountAtLeast")]
    private static bool CfgTextCountAtLeast(int min)
    {
        return TestLabSupport.ConfigTextCount(Plugin.Instance.Config) >= min;
    }

    /// <summary>The text shown for a part of a setting: kind = section, name or desc.</summary>
    [TestHook("waterandtarpools.cfgTextShown")]
    private static string CfgTextShown(string section, string key, string kind)
    {
        return TestLabSupport.ConfigTextShown(Plugin.Instance.Config, section, key, kind);
    }
}
