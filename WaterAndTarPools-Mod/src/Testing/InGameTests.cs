// InGameTests.cs - In-game tests run by the user's Kydl.GameProbe (dev tool, never a dependency: it finds ...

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
internal static class InGameTests
{
    internal static string Startup_ConfigBound()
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

    internal static string Startup_BundleLoaded()
    {
        AssetBundle b = Plugin.Bundle;
        string r = b != null
            ? "PASS: bundle '" + Plugin.BundleName + "' with " + b.GetAllAssetNames().Length + " asset(s)"
            : "FAIL: no water bundle - only the Game water style works";
        ModLog.Verbose("InGameTests: Startup_BundleLoaded -> " + r);
        return r;
    }

    /// The base mod is loaded (hard dependency) and its version is reported.
    internal static string Startup_DrainTarPitLoaded()
    {
        PluginInfo info;
        string r = Chainloader.PluginInfos.TryGetValue(DrainTarPit.Plugin.ModGuid, out info) && info.Instance != null
            ? "PASS: DrainTarPit " + info.Metadata.Version + " loaded"
            : "FAIL: DrainTarPit (" + DrainTarPit.Plugin.ModGuid + ") not loaded";
        ModLog.Verbose("InGameTests: Startup_DrainTarPitLoaded -> " + r);
        return r;
    }

    /// The pool sign piece is known to ZNetScene and in the Hammer's build table.
    private static PieceTable HammerPieces()
    {
        GameObject hammer = ObjectDB.instance.GetItemPrefab("Hammer");
        ItemDrop drop = hammer != null ? hammer.GetComponent<ItemDrop>() : null;
        PieceTable table = drop != null ? drop.m_itemData.m_shared.m_buildPieces : null;
        ModLog.Verbose($"InGameTests.HammerPieces: returns {table} (hammer={hammer})");
        return table;
    }

    private static string SignRegistration(string name, bool inScene, bool inHammer)
    {
        string result = "PASS: " + name + " in ZNetScene and the Hammer";
        if (!inScene || !inHammer)
        {
            string missing = (inScene ? "" : " not in ZNetScene") + (inHammer ? "" : " not in the Hammer build table");
            result = "FAIL: " + name + missing;
        }

        ModLog.Verbose($"InGameTests.SignRegistration: returns {result}");
        return result;
    }

    internal static string World_PoolSignRegistered()
    {
        if (ZNetScene.instance == null || ObjectDB.instance == null)
        {
            return "SKIP: ZNetScene / ObjectDB not ready";
        }

        const string name = PoolSignPiece.PrefabName;
        bool inScene = ZNetScene.instance.GetPrefab(name) != null;
        PieceTable table = HammerPieces();
        bool inHammer = table != null && table.m_pieces.Any(p => p != null && p.name == name);
        string r = SignRegistration(name, inScene, inHammer);
        ModLog.Verbose("InGameTests: World_PoolSignRegistered -> " + r);
        return r;
    }
}
