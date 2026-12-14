// PoolRegistry.cs - T-023 (d) (e) (f) (user, 2026-10-20): the world's named pools for the pool menu, and ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using DrainTarPit;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

/// <summary>
///     T-023 (d) (e) (f) (user, 2026-10-20): the world's named pools for the pool menu, and the admin's world water
///     style. The SERVER answers: it holds every object of the world in memory (ZDOMan), so it lists every pool sign
///     with a name and the closest portal (tag) to it without loading any zone - nothing is kept active, nothing has to
///     be visited (the user's teleport-tracking idea is not needed for that). Clients ask with DTP_PoolListReq and get
///     DTP_PoolList back. The world style is a world-saved global key ("dtp_waterstyle STYLE") that only an admin can
///     set (DTP_SetWorldStyle, checked on the server). RPCs are registered when a game session's ZRoutedRpc appears
///     (Plugin.Update -> Tick), no Harmony patch needed.
/// </summary>
[SuppressMessage("Major Code Smell", "S2223:Non-constant static fields should not be visible",
    Justification = "Config entries are assigned when the settings load (BepInEx Bind); they cannot be readonly")]
[SuppressMessage("Major Code Smell", "S108:Nested blocks of code should not be left empty",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class PoolRegistry
{
    private const double Number2 = 2d;
    private const int Number100000 = 100000;
    private const float Number100 = 100f;

    internal const string RpcListReq = "DTP_PoolListReq",
        RpcList = "DTP_PoolList",
        RpcSetWorldStyle = "DTP_SetWorldStyle";

    internal const string WorldKey = "dtp_waterstyle";
    private const float CacheSeconds = 5f;

    private static ZRoutedRpc _registeredOn;
    private static readonly List<Entry> Cache = new();
    private static float _cacheAt = -100f;
    private static List<string> _portalPrefabs;

    /// The last list the server sent (the menu shows it). Bumped `Version` when a new one arrived.
    internal static readonly List<Entry> Received = new();

    internal static int Version;
    internal static float RequestedAt = -100f;

    private static readonly MethodInfo MListContains = AccessTools.Method(typeof(ZNet), "ListContainsId");
    private static readonly FieldInfo FAdminList = AccessTools.Field(typeof(ZNet), "m_adminList");

    internal static void Tick()
    {
        ZRoutedRpc rpc = ZRoutedRpc.instance;
        if (rpc == null || rpc == _registeredOn)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Entry.Tick:49", Number2,
                    $"Entry.Tick: returns (line 49) - when rpc == null || rpc == _registeredOn: rpc={rpc}, " +
                    $"_registeredOn={_registeredOn}");
            }

            return;
        }

        _registeredOn = rpc;
        rpc.Register<ZPackage>(RpcListReq, OnListRequest);
        rpc.Register<ZPackage>(RpcList, OnList);
        rpc.Register<string>(RpcSetWorldStyle, OnSetWorldStyle);
        _portalPrefabs = null;
        Cache.Clear();
        _cacheAt = -Number100;
        ModLog.Verbose("PoolRegistry: RPCs registered for this session (" +
                       (ZNet.instance != null && ZNet.instance.IsServer() ? "server" : "client") + ")");
    }

    // --- client side
    // ----------------------------------------------------------------------------------------------------
    /// Asks the server for the list (the answer arrives in Received). Returns 1 when sent, 0 when not in a game.
    internal static int Request()
    {
        if (ZRoutedRpc.instance == null || _registeredOn != ZRoutedRpc.instance)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"Entry.Request: returns 0 (line 62) - when ZRoutedRpc.instance == null || _registeredOn != " +
                    $"ZRoutedRpc.instance: ZRoutedRpc.instance={ZRoutedRpc.instance}, " +
                    $"_registeredOn={_registeredOn}");
            }

            return 0;
        }

        RequestedAt = Time.unscaledTime;
        ZRoutedRpc.instance.InvokeRoutedRPC(ServerId(), RpcListReq, new ZPackage());
        ModLog.Verbose($"PoolRegistry.Request: pool list requested from the server (peer {ServerId()}), returns 1");
        return 1;
    }

    /// Asks the server to set the world water style (the server checks that the sender is an admin).
    internal static int SetWorldStyle(string style)
    {
        if (ZRoutedRpc.instance == null || _registeredOn != ZRoutedRpc.instance)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Entry.SetWorldStyle: returns 0 (line 72) - inputs (style={style})");
            }

            return 0;
        }

        ZRoutedRpc.instance.InvokeRoutedRPC(ServerId(), RpcSetWorldStyle, style ?? "");
        ModLog.Verbose("PoolRegistry: world water style " + style + " sent to the server");
        return 1;
    }

    /// The server's peer id (on the host / in single player: our own).
    private static long ServerId()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRegistry.ServerId: ZNet present={ZNet.instance != null}");
        }

        if (ZNet.instance == null || ZNet.instance.IsServer())
        {
            long uID = ZNet.GetUID();
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Entry.ServerId: returns {uID} (line 82)");
            }

            return uID;
        }

        ZNetPeer p = ZNet.instance.GetServerPeer();
        {
            long serverId = p != null ? p.m_uid : ZNet.GetUID();
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Entry.ServerId: returns {serverId} (line 84)");
            }

            return serverId;
        }
    }

    private static void OnList(long sender, ZPackage pkg)
    {
        Received.Clear();
        int n = pkg.ReadInt();
        for (int i = 0; i < n; i++)
        {
            Received.Add(new Entry
            {
                Id = pkg.ReadString(),
                Name = pkg.ReadString(),
                Style = pkg.ReadString(),
                Pos = pkg.ReadVector3(),
                Portal = pkg.ReadString(),
                PortalDistance = pkg.ReadSingle(),
                Liquid = pkg.ReadString()
            });
        }

        Version++;
        ModLog.Verbose("PoolRegistry: " + n + " named pool(s) received from the server");
    }

    // --- server side
    // ----------------------------------------------------------------------------------------------------
    private static void OnListRequest(long sender, ZPackage req)
    {
        if (ZNet.instance == null || !ZNet.instance.IsServer())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Entry.OnListRequest: returns (line 100) - inputs (sender={sender}, req={req})");
            }

            return;
        }

        if (Time.unscaledTime - _cacheAt > CacheSeconds)
        {
            Build();
        }

        var pkg = new ZPackage();
        pkg.Write(Cache.Count);
        foreach (Entry e in Cache)
        {
            pkg.Write(e.Id);
            pkg.Write(e.Name);
            pkg.Write(e.Style);
            pkg.Write(e.Pos);
            pkg.Write(e.Portal);
            pkg.Write(e.PortalDistance);
            pkg.Write(e.Liquid);
        }

        ZRoutedRpc.instance.InvokeRoutedRPC(sender, RpcList, pkg);
        ModLog.Verbose("PoolRegistry: sent " + Cache.Count + " named pool(s) to peer " + sender);
    }

    /// Every pool sign with a name, and the closest portal to it, straight from the server's object list.
    private static void Build()
    {
        Cache.Clear();
        _cacheAt = Time.unscaledTime;
        List<ZDO> signs = All(PoolSignPiece.PrefabName);
        var portals = new List<ZDO>();
        foreach (string p in PortalPrefabs())
        {
            portals.AddRange(All(p));
        }

        foreach (ZDO z in signs)
        {
            string name = z.GetString(PoolSign.KeyName);
            if (string.IsNullOrEmpty(name))
            {
                continue; // user: "if a pool has no sign with name set then it is not displayed"
            }

            var e = new Entry
            {
                Id = PoolSign.KeyOf(z),
                Name = name,
                Style = z.GetString(PoolSign.KeyStyle),
                Pos = z.GetPosition(),
                Liquid = z.GetString(PoolSign.KeyLiquid)
            }; // T-60: the kept key, not the ZDOID
            float best = float.MaxValue;
            foreach (ZDO p in portals)
            {
                float d = Vector3.Distance(e.Pos, p.GetPosition());
                if (d < best)
                {
                    best = d;
                    e.Portal = p.GetString(ZDOVars.s_tag);
                }
            }

            e.PortalDistance = best < float.MaxValue ? best : -1f;
            Cache.Add(e);
        }

        Cache.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        ModLog.Verbose("PoolRegistry: " + signs.Count + " pool sign(s), " + Cache.Count + " named, " + portals.Count +
                       " portal(s) in the world (" + string.Join(", ", PortalPrefabs()) + ")");
    }

    private static List<ZDO> All(string prefab)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Entry.All", Number2, $"Entry.All(prefab={prefab})");
        }

        var list = new List<ZDO>();
        if (ZDOMan.instance == null)
        {
            List<ZDO> all = list;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Entry.All:139", Number2, $"Entry.All: returns {all} (line 139)");
            }

            return all;
        }

        int index = 0, guard = 0;
        while (!ZDOMan.instance.GetAllZDOsWithPrefabIterative(prefab, list, ref index) && guard++ < Number100000)
        {
        }

        {
            List<ZDO> allResult = list;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Entry.All:142", Number2, $"Entry.All: returns {allResult} (line 142)");
            }

            return allResult;
        }
    }

    /// The game's portal prefabs (everything with a TeleportWorld component), found once per session.
    private static List<string> PortalPrefabs()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Entry.PortalPrefabs", Number2,
                $"PoolRegistry.PortalPrefabs: cached={_portalPrefabs != null}");
        }

        if (_portalPrefabs != null)
        {
            List<string> portalPrefabs = _portalPrefabs;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Entry.PortalPrefabs:149", Number2,
                    $"Entry.PortalPrefabs: returns {portalPrefabs} (line 149)");
            }

            return portalPrefabs;
        }

        _portalPrefabs = new List<string>();
        if (ZNetScene.instance != null)
        {
            foreach (GameObject p in ZNetScene.instance.m_prefabs)
            {
                if (p != null && p.GetComponent<TeleportWorld>() != null)
                {
                    _portalPrefabs.Add(p.name);
                }
            }
        }

        {
            List<string> portalPrefabsResult = _portalPrefabs;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Entry.PortalPrefabs:154", Number2,
                    $"Entry.PortalPrefabs: returns {portalPrefabsResult} (line 154)");
            }

            return portalPrefabsResult;
        }
    }

    private static void OnSetWorldStyle(long sender, string style)
    {
        if (ZNet.instance == null || !ZNet.instance.IsServer() || ZoneSystem.instance == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Entry.OnSetWorldStyle: returns (line 159) - inputs (sender={sender}, style={style})");
            }

            return;
        }

        if (!SenderIsAdmin(sender))
        {
            ModLog.Warn("PoolRegistry: peer " + sender + " is not an admin - world water style '" + style +
                        "' refused");
            return;
        }

        if (string.IsNullOrEmpty(style))
        {
            ZoneSystem.instance.RemoveGlobalKey(WorldKey);
            ModLog.Info("PoolRegistry: world water style cleared by peer " + sender +
                        " (each player's config decides again)");
            return;
        }

        WaterStyleOption s;
        if (!Enum.TryParse(style, true, out s))
        {
            ModLog.Warn("PoolRegistry: unknown water style '" + style + "' refused");
            return;
        }

        ZoneSystem.instance.SetGlobalKey(WorldKey + " " + s.ToString().ToLowerInvariant());
        ModLog.Info("PoolRegistry: world water style set to " + s + " by peer " + sender);
    }

    /// The host itself, or a peer whose platform id is in the server's admin list.
    private static bool SenderIsAdmin(long sender)
    {
        if (sender == ZNet.GetUID())
        {
            bool isServer = ZNet.instance.IsServer();
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Entry.SenderIsAdmin: returns {isServer} (line 179)");
            }

            return isServer;
        }

        ZNetPeer peer = ZNet.instance.GetPeer(sender);
        int admin = 0;
        string host = "?";
        if (peer != null && peer.m_rpc != null && MListContains != null && FAdminList != null)
        {
            host = peer.m_rpc.GetSocket().GetHostName();
            object result = MListContains.Invoke(ZNet.instance, new[] { FAdminList.GetValue(ZNet.instance), host });
            admin = result is bool b && b ? 1 : 0;
        }
        else if (RuleLog.IsOn())
        {
            ModLog.Warn("PoolRegistry: admin check not possible for peer " + sender +
                        " (peer or game method missing) - treated as not admin");
        }
        else
        {
            // nothing else to do for this case
        }

        ModLog.Verbose("PoolRegistry: peer " + sender + " (" + host + ") admin: " + admin);
        return admin == 1;
    }

    internal sealed class Entry
    {
        internal string
            Id = "",
            Name = "",
            Style = "",
            Portal = "",
            Liquid = ""; // Liquid (T-60): "tar" / "water" / "" (not known yet)

        internal float PortalDistance = -1f; // -1 = no portal in the world
        internal Vector3 Pos;
    }
}
