// PoolSignPlacement.cs - T-60 (user: "allow crafting pool signs only when close to a pool, preferably on top of ...

using System;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

/// <summary>
///     T-60 (user: "allow crafting pool signs only when close to a pool, preferably on top of it, but being within 5m
///     of a pool is accepted"): the pool sign's build ghost turns red (placement Invalid) when no pool (pump pool or
///     tar pit, PoolFinder) is under it or within PoolFinder.Reach; trying to place it then tells why. Every other
///     piece is left alone. T-62 (user: "limit signs at 1 per pool"): also refused when that pool already has a pool
///     sign (a loaded one; signs stand next to their pool, so they are loaded with it).
/// </summary>
internal static class PoolSignPlacement
{
    private const double LogSeconds = 2d;
    private const int BlockedTaken = 2;
    private const int ReasonNoPool = 1, ReasonTaken = 2; // RefusalReason: 0 = it can be built
    private const float MovedSquare = 0.01f;

    private const int StatusValid = 0, StatusInvalid = 1; // Player.PlacementStatus.Valid / Invalid
    private static readonly FieldInfo FGhost = AccessTools.Field(typeof(Player), "m_placementGhost");
    private static readonly FieldInfo FStatus = AccessTools.Field(typeof(Player), "m_placementStatus");
    private static readonly MethodInfo MGhostValid = AccessTools.Method(typeof(Player), "SetPlacementGhostValid");
    private static Vector3 _lastAt = new(float.MaxValue, 0f, 0f);
    private static float _lastDist = -1f;
    private static int _blocked; // 0 = buildable, 1 = no pool near, 2 = the pool has a sign already
    private static PoolSign _taken;

    /// After the game placed the ghost: a pool sign without a pool near is refused. Returns 1 when this frame's
    /// placement was refused.
    internal static int Check(Player p)
    {
        int reason = 0;
        bool applies = p != null && p == Player.m_localPlayer && FGhost != null && FStatus != null;
        if (applies)
        {
            var ghost = FGhost.GetValue(p) as GameObject;
            bool buildable = ghost != null && ghost.GetComponent<PoolSign>() != null &&
                             Convert.ToInt32(FStatus.GetValue(p)) == StatusValid; // else the game refuses it already
            if (buildable)
            {
                TrackGhost(ghost.transform.position);
                reason = RefusalReason();
                if (reason != 0)
                {
                    Refuse(p);
                }
            }

            _blocked = reason;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSignPlacement.Check: returns {reason} (p={p}, applies={applies})");
        }

        return reason;
    }

    /// Looks for a pool near the ghost when it moved; logs when the verdict changes.
    private static void TrackGhost(Vector3 at)
    {
        if ((at - _lastAt).sqrMagnitude > MovedSquare)
        {
            _lastAt = at;
            float before = _lastDist;
            PoolSign before2 = _taken;
            LiquidVolume v = PoolFinder.Find(at, PoolFinder.Reach, out _lastDist);
            _taken = v != null ? PoolSign.SignOn(v) : null;
            if (before >= 0f != _lastDist >= 0f || before2 != _taken)
            {
                ModLog.Verbose("PoolSignPlacement: ghost at " + at.ToString("0.0") + GhostVerdict());
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSignPlacement.TrackGhost", LogSeconds,
                $"PoolSignPlacement.TrackGhost: at={at}, distance={_lastDist}");
        }
    }

    private static void Refuse(Player p)
    {
        FStatus.SetValue(p, Enum.ToObject(FStatus.FieldType, StatusInvalid));
        if (MGhostValid != null)
        {
            MGhostValid.Invoke(p, new object[] { false });
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSignPlacement.Refuse", LogSeconds, $"PoolSignPlacement.Refuse: p={p}");
        }
    }

    /// 1 = no pool within reach, 2 = the pool has a sign already, 0 = it can be built.
    private static int RefusalReason()
    {
        int reason = 0;
        if (_lastDist < 0f)
        {
            reason = ReasonNoPool;
        }
        else if (_taken != null)
        {
            reason = ReasonTaken;
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSignPlacement.RefusalReason: returns {reason} (dist={_lastDist}, taken={_taken})");
        }

        return reason;
    }

    private static string GhostVerdict()
    {
        string verdict;
        if (_lastDist < 0f)
        {
            verdict = " - no pool within " + PoolFinder.Reach + " m, refused";
        }
        else
        {
            string where = _lastDist <= 0f ? "under it" : _lastDist.ToString("0.0") + " m away";
            string fate = ", can be built";
            if (_taken != null)
            {
                fate = ", it has a sign already ('" + _taken.SignName + "' at " +
                       _taken.transform.position.ToString("0.0") + "), refused";
            }

            verdict = " - pool " + where + fate;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSignPlacement.GhostVerdict: returns {verdict}");
        }

        return verdict;
    }

    /// Before the game tries to place a piece: says why a pool sign is refused (the game itself only says "invalid
    /// placement"). Returns 1 when the message was shown.
    internal static int Tell(Player p, Piece piece)
    {
        bool notLocal = p == null || p != Player.m_localPlayer || piece == null;
        if (_blocked == 0 || notLocal || piece.GetComponent<PoolSign>() == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolSignPlacement.Tell: returns 0 (line 63) - inputs (p={p}, piece={piece})");
            }

            return 0;
        }

        p.Message(MessageHud.MessageType.TopLeft,
            _blocked == BlockedTaken
                ? Loc.T("wtp_sign_pool_taken")
                : Loc.T("wtp_sign_need_pool", PoolFinder.Reach.ToString("0")));
        ModLog.Verbose("PoolSignPlacement: pool sign not placed at " + _lastAt.ToString("0." +
            "0") + (_blocked == BlockedTaken
            ? ", the pool has a sign already"
            : ", no pool within " + PoolFinder.Reach + " m"));
        return 1;
    }

    internal static void LogTargets()
    {
        string anywhere = FGhost == null || FStatus == null ? " - pool signs can be built anywhere" : "";
        ModLog.Verbose("PoolSignPlacement: m_placementGhost " + Found(FGhost) +
                       ", m_placementStatus " + Found(FStatus) +
                       ", SetPlacementGhostValid " + Found(MGhostValid) + anywhere);
    }

    private static string Found(object target)
    {
        string text = target != null ? "found" : "MISSING";
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSignPlacement.Found", LogSeconds, $"PoolSignPlacement.Found: returns {text}");
        }

        return text;
    }
}
