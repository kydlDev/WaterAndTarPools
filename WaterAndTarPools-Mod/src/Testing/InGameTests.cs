// InGameTests.cs - In-game tests run by the user's Kydl.GameProbe (dev tool, never a dependency: it finds ...

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Signs;

namespace WaterAndTarPools.Testing;

/// <summary>
///     In-game tests run by the user's Kydl.GameProbe (dev tool, never a dependency: it finds this class by its NAME
///     `InGameTests`). Startup_* at the main menu; World_* 5 s after a world is loaded and again on GameProbe's
///     RetestKey (PageDown). Each returns "PASS: ..." / "FAIL: ..." / "SKIP: ..." with the numbers that decided it.
///     Read-only: nothing is changed.
/// </summary>
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S3353:Unchanged local variables should be \"const\"",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class InGameTests
{
    private static string Startup_ConfigBound()
    {
        if (ModSettings.EnableMod == null || ModSettings.DebugLog == null)
        {
            return "FAIL: ModSettings.Bind did not run (EnableMod / DebugLog null)";
        }

        string r = ModSettings.On
            ? "PASS: on (own EnableMod and DrainTarPit's), debug log " + ModSettings.DebugLog.Value
            : "SKIP: off (EnableMod here or in DrainTarPit)";
        ModLog.Verbose("InGameTests: Startup_ConfigBound -> " + r);
        return r;
    }

    private static string Startup_BundleLoaded()
    {
        AssetBundle b = Plugin.Bundle;
        string r = b != null
            ? "PASS: bundle '" + Plugin.BundleName + "' with " + b.GetAllAssetNames().Length + " asset(s)"
            : "FAIL: no water bundle - only the Game water style works";
        ModLog.Verbose("InGameTests: Startup_BundleLoaded -> " + r);
        return r;
    }

    /// The base mod is loaded (hard dependency) and its version is reported.
    private static string Startup_DrainTarPitLoaded()
    {
        PluginInfo info;
        string r = Chainloader.PluginInfos.TryGetValue(DrainTarPit.Plugin.ModGuid, out info) && info.Instance != null
            ? "PASS: DrainTarPit " + info.Metadata.Version + " loaded"
            : "FAIL: DrainTarPit (" + DrainTarPit.Plugin.ModGuid + ") not loaded";
        ModLog.Verbose("InGameTests: Startup_DrainTarPitLoaded -> " + r);
        return r;
    }

    /// The pool sign piece is known to ZNetScene and in the Hammer's build table.
    private static string World_PoolSignRegistered()
    {
        if (ZNetScene.instance == null || ObjectDB.instance == null)
        {
            return "SKIP: ZNetScene / ObjectDB not ready";
        }

        string name = PoolSignPiece.PrefabName;
        bool inScene = ZNetScene.instance.GetPrefab(name) != null;
        GameObject hammer = ObjectDB.instance.GetItemPrefab("Hammer");
        PieceTable table = hammer != null && hammer.GetComponent<ItemDrop>() != null
            ? hammer.GetComponent<ItemDrop>().m_itemData.m_shared.m_buildPieces
            : null;
        bool inHammer = table != null && table.m_pieces.Any(p => p != null && p.name == name);
        string r = inScene && inHammer
            ? "PASS: " + name + " in ZNetScene and the Hammer"
            : "FAIL: " + name + (inScene ? "" : " not in ZNetScene") +
              (inHammer ? "" : " not in the Hammer build table");
        ModLog.Verbose("InGameTests: World_PoolSignRegistered -> " + r);
        return r;
    }
}
