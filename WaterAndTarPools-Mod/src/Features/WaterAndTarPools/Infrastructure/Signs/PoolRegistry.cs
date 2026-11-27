using System.Collections.Generic;
using System.Reflection;
using DrainTarPit;
using DrainTarPit.Drain;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Drain;
using WaterAndTarPools.Ui;
using WaterAndTarPools.Visuals;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

/// <summary>
/// T-023 (d) (e) (f) (user, 2026-10-20): the world's named pools for the pool menu, and the admin's world water style.
/// The SERVER answers: it holds every object of the world in memory (ZDOMan), so it lists every pool sign with a name and the closest
/// portal (tag) to it without loading any zone - nothing is kept active, nothing has to be visited (the user's teleport-tracking idea is not
/// needed for that). Clients ask with DTP_PoolListReq and get DTP_PoolList back. The world style is a world-saved global key
/// ("dtp_waterstyle <style>") that only an admin can set (DTP_SetWorldStyle, checked on the server). RPCs are registered when a game
/// session's ZRoutedRpc appears (Plugin.Update -> Tick), no Harmony patch needed.
/// </summary>
internal static class PoolRegistry
{
    internal const string RpcListReq = "DTP_PoolListReq", RpcList = "DTP_PoolList", RpcSetWorldStyle = "DTP_SetWorldStyle";
    internal const string WorldKey = "dtp_waterstyle";
    const float CacheSeconds = 5f;

    internal sealed class Entry
    {
        public string Id = "", Name = "", Style = "", Portal = "", Liquid = "";      // Liquid (T-60): "tar" / "water" / "" (not known yet)
        public Vector3 Pos;
        public float PortalDistance = -1f;              // -1 = no portal in the world
    }

    static ZRoutedRpc _registeredOn;
    static readonly List<Entry> Cache = new();
    static float _cacheAt = -100f;
    static List<string> _portalPrefabs;

    /// The last list the server sent (the menu shows it). Bumped `Version` when a new one arrived.
    internal static readonly List<Entry> Received = new();
    internal static int Version;
    internal static float RequestedAt = -100f;

    internal static void Tick()
    {
        var rpc = ZRoutedRpc.instance;
        if (rpc == null || rpc == _registeredOn) { if (RuleLog.IsOn()) ModLog.Every("Entry.Tick:49", 2d, $"Entry.Tick: returns (line 49) - when rpc == null || rpc == _registeredOn: rpc={(rpc)}, _registeredOn={(_registeredOn)}"); return; }
        _registeredOn = rpc;
        rpc.Register<ZPackage>(RpcListReq, OnListRequest);
        rpc.Register<ZPackage>(RpcList, OnList);
        rpc.Register<string>(RpcSetWorldStyle, OnSetWorldStyle);
        _portalPrefabs = null; Cache.Clear(); _cacheAt = -100f;
        ModLog.Verbose("PoolRegistry: RPCs registered for this session (" + (ZNet.instance != null && ZNet.instance.IsServer() ? "server" : "client") + ")");
    }

    // --- client side ----------------------------------------------------------------------------------------------------
    /// Asks the server for the list (the answer arrives in Received). Returns 1 when sent, 0 when not in a game.
    internal static int Request()
    {
        if (ZRoutedRpc.instance == null || _registeredOn != ZRoutedRpc.instance) { if (RuleLog.IsOn()) ModLog.Verbose($"Entry.Request: returns 0 (line 62) - when ZRoutedRpc.instance == null || _registeredOn != ZRoutedRpc.instance: ZRoutedRpc.instance={(ZRoutedRpc.instance)}, _registeredOn={(_registeredOn)}"); return 0; }
        RequestedAt = Time.unscaledTime;
        ZRoutedRpc.instance.InvokeRoutedRPC(ServerId(), RpcListReq, new ZPackage());
        ModLog.Verbose($"PoolRegistry.Request: pool list requested from the server (peer {ServerId()}), returns 1");
        return 1;
    }

    /// Asks the server to set the world water style (the server checks that the sender is an admin).
    internal static int SetWorldStyle(string style)
    {
        if (ZRoutedRpc.instance == null || _registeredOn != ZRoutedRpc.instance) { if (RuleLog.IsOn()) ModLog.Verbose($"Entry.SetWorldStyle: returns 0 (line 72) - inputs (style={style})"); return 0; }
        ZRoutedRpc.instance.InvokeRoutedRPC(ServerId(), RpcSetWorldStyle, style ?? "");
        ModLog.Verbose("PoolRegistry: world water style " + style + " sent to the server");
        return 1;
    }

    /// The server's peer id (on the host / in single player: our own).
    static long ServerId()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"PoolRegistry.ServerId: ZNet present={(ZNet.instance != null)}");
        if (ZNet.instance == null || ZNet.instance.IsServer()) { var returnedAt82 = ZNet.GetUID(); if (RuleLog.IsOn()) ModLog.Verbose($"Entry.ServerId: returns {returnedAt82} (line 82)"); return returnedAt82; }
        var p = ZNet.instance.GetServerPeer();
        { var returnedAt84 = p != null ? p.m_uid : ZNet.GetUID(); if (RuleLog.IsOn()) ModLog.Verbose($"Entry.ServerId: returns {returnedAt84} (line 84)"); return returnedAt84; }
    }

    static void OnList(long sender, ZPackage pkg)
    {
        Received.Clear();
        int n = pkg.ReadInt();
        for (int i = 0; i < n; i++)
            Received.Add(new Entry { Id = pkg.ReadString(), Name = pkg.ReadString(), Style = pkg.ReadString(), Pos = pkg.ReadVector3(), Portal = pkg.ReadString(), PortalDistance = pkg.ReadSingle(), Liquid = pkg.ReadString() });
        Version++;
        ModLog.Verbose("PoolRegistry: " + n + " named pool(s) received from the server");
    }

    // --- server side ----------------------------------------------------------------------------------------------------
    static void OnListRequest(long sender, ZPackage req)
    {
        if (ZNet.instance == null || !ZNet.instance.IsServer()) { if (RuleLog.IsOn()) ModLog.Verbose($"Entry.OnListRequest: returns (line 100) - inputs (sender={sender}, req={req})"); return; }
        if (Time.unscaledTime - _cacheAt > CacheSeconds) Build();
        var pkg = new ZPackage();
        pkg.Write(Cache.Count);
        foreach (var e in Cache) { pkg.Write(e.Id); pkg.Write(e.Name); pkg.Write(e.Style); pkg.Write(e.Pos); pkg.Write(e.Portal); pkg.Write(e.PortalDistance); pkg.Write(e.Liquid); }
        ZRoutedRpc.instance.InvokeRoutedRPC(sender, RpcList, pkg);
        ModLog.Verbose("PoolRegistry: sent " + Cache.Count + " named pool(s) to peer " + sender);
    }

    /// Every pool sign with a name, and the closest portal to it, straight from the server's object list.
    static void Build()
    {
        Cache.Clear();
        _cacheAt = Time.unscaledTime;
        var signs = All(PoolSignPiece.PrefabName);
        var portals = new List<ZDO>();
        foreach (var p in PortalPrefabs()) portals.AddRange(All(p));
        foreach (var z in signs)
        {
            string name = z.GetString(PoolSign.KeyName, "");
            if (string.IsNullOrEmpty(name)) continue;                     // user: "if a pool has no sign with name set then it is not displayed"
            var e = new Entry { Id = PoolSign.KeyOf(z), Name = name, Style = z.GetString(PoolSign.KeyStyle, ""), Pos = z.GetPosition(), Liquid = z.GetString(PoolSign.KeyLiquid, "") };   // T-60: the kept key, not the ZDOID
            float best = float.MaxValue;
            foreach (var p in portals)
            {
                float d = Vector3.Distance(e.Pos, p.GetPosition());
                if (d < best) { best = d; e.Portal = p.GetString(ZDOVars.s_tag, ""); }
            }
            e.PortalDistance = best < float.MaxValue ? best : -1f;
            Cache.Add(e);
        }
        Cache.Sort((a, b) => string.Compare(a.Name, b.Name, System.StringComparison.OrdinalIgnoreCase));
        ModLog.Verbose("PoolRegistry: " + signs.Count + " pool sign(s), " + Cache.Count + " named, " + portals.Count + " portal(s) in the world (" + string.Join(", ", PortalPrefabs()) + ")");
    }

    static List<ZDO> All(string prefab)
    {
        if (RuleLog.IsOn()) ModLog.Every("Entry.All", 2d, $"Entry.All(prefab={prefab})");
        var list = new List<ZDO>();
        if (ZDOMan.instance == null) { var returnedAt139 = list; if (RuleLog.IsOn()) ModLog.Every("Entry.All:139", 2d, $"Entry.All: returns {returnedAt139} (line 139)"); return returnedAt139; }
        int index = 0, guard = 0;
        while (!ZDOMan.instance.GetAllZDOsWithPrefabIterative(prefab, list, ref index) && guard++ < 100000) { }
        { var returnedAt142 = list; if (RuleLog.IsOn()) ModLog.Every("Entry.All:142", 2d, $"Entry.All: returns {returnedAt142} (line 142)"); return returnedAt142; }
    }

    /// The game's portal prefabs (everything with a TeleportWorld component), found once per session.
    static List<string> PortalPrefabs()
    {
        if (RuleLog.IsOn()) ModLog.Every("Entry.PortalPrefabs", 2d, $"PoolRegistry.PortalPrefabs: cached={(_portalPrefabs != null)}");
        if (_portalPrefabs != null) { var returnedAt149 = _portalPrefabs; if (RuleLog.IsOn()) ModLog.Every("Entry.PortalPrefabs:149", 2d, $"Entry.PortalPrefabs: returns {returnedAt149} (line 149)"); return returnedAt149; }
        _portalPrefabs = new List<string>();
        if (ZNetScene.instance != null)
            foreach (var p in ZNetScene.instance.m_prefabs)
                if (p != null && p.GetComponent<TeleportWorld>() != null) _portalPrefabs.Add(p.name);
        { var returnedAt154 = _portalPrefabs; if (RuleLog.IsOn()) ModLog.Every("Entry.PortalPrefabs:154", 2d, $"Entry.PortalPrefabs: returns {returnedAt154} (line 154)"); return returnedAt154; }
    }

    static void OnSetWorldStyle(long sender, string style)
    {
        if (ZNet.instance == null || !ZNet.instance.IsServer() || ZoneSystem.instance == null) { if (RuleLog.IsOn()) ModLog.Verbose($"Entry.OnSetWorldStyle: returns (line 159) - inputs (sender={sender}, style={style})"); return; }
        if (!SenderIsAdmin(sender)) { ModLog.Warn("PoolRegistry: peer " + sender + " is not an admin - world water style '" + style + "' refused"); return; }
        if (string.IsNullOrEmpty(style))
        {
            ZoneSystem.instance.RemoveGlobalKey(WorldKey);
            ModLog.Info("PoolRegistry: world water style cleared by peer " + sender + " (each player's config decides again)");
            return;
        }
        WaterStyleOption s;
        if (!System.Enum.TryParse(style, true, out s)) { ModLog.Warn("PoolRegistry: unknown water style '" + style + "' refused"); return; }
        ZoneSystem.instance.SetGlobalKey(WorldKey + " " + s.ToString().ToLowerInvariant());
        ModLog.Info("PoolRegistry: world water style set to " + s + " by peer " + sender);
    }

    static readonly MethodInfo MListContains = AccessTools.Method(typeof(ZNet), "ListContainsId");
    static readonly FieldInfo FAdminList = AccessTools.Field(typeof(ZNet), "m_adminList");

    /// The host itself, or a peer whose platform id is in the server's admin list.
    static bool SenderIsAdmin(long sender)
    {
        if (sender == ZNet.GetUID()) { var returnedAt179 = ZNet.instance.IsServer(); if (RuleLog.IsOn()) ModLog.Verbose($"Entry.SenderIsAdmin: returns {returnedAt179} (line 179)"); return returnedAt179; }
        var peer = ZNet.instance.GetPeer(sender);
        int admin = 0;
        string host = "?";
        if (peer != null && peer.m_rpc != null && MListContains != null && FAdminList != null)
        {
            host = peer.m_rpc.GetSocket().GetHostName();
            object result = MListContains.Invoke(ZNet.instance, new[] { FAdminList.GetValue(ZNet.instance), (object)host });
            admin = result is bool b && b ? 1 : 0;
        }
        else if (RuleLog.IsOn()) ModLog.Warn("PoolRegistry: admin check not possible for peer " + sender + " (peer or game method missing) - treated as not admin");
        ModLog.Verbose("PoolRegistry: peer " + sender + " (" + host + ") admin: " + admin);
        return admin == 1;
    }
}
