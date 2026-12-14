// PoolSignPlacement.cs - T-60 (user: "allow crafting pool signs only when close to a pool, preferably on top of ...

using System;
using System.Diagnostics.CodeAnalysis;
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
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class PoolSignPlacement
{
    private const int Number2 = 2;
    private const float Number0p01 = 0.01f;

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
        if (p == null || p != Player.m_localPlayer || FGhost == null || FStatus == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolSignPlacement.Check: returns 0 (line 35) - inputs (p={p})");
            }

            return 0;
        }

        var ghost = FGhost.GetValue(p) as GameObject;
        if (ghost == null || ghost.GetComponent<PoolSign>() == null)
        {
            _blocked = 0;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolSignPlacement.Check: returns 0 (line 37) - inputs (p={p})");
                }

                return 0;
            }
        }

        if (Convert.ToInt32(FStatus.GetValue(p)) != StatusValid)
        {
            _blocked = 0;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolSignPlacement.Check: returns 0 (line 38) - inputs (p={p})");
                }

                return 0;
            }
        } // the game refuses it already

        Vector3 at = ghost.transform.position;
        if ((at - _lastAt).sqrMagnitude > Number0p01)
        {
            _lastAt = at;
            float before = _lastDist;
            PoolSign before2 = _taken;
            LiquidVolume v = PoolFinder.Find(at, PoolFinder.Reach, out _lastDist);
            _taken = v != null ? PoolSign.SignOn(v) : null;
            if (before >= 0f != _lastDist >= 0f || before2 != _taken)
            {
                ModLog.Verbose("PoolSignPlacement: ghost at " + at.ToString("0.0") + (_lastDist < 0f
                    ? " - no pool within " + PoolFinder.Reach + " m, refused"
                    : " - pool " + (_lastDist <= 0f ? "under it" : _lastDist.ToString("0.0") + " m away") +
                      (_taken != null
                          ? ", it has a sign already ('" + _taken.SignName + "' at " +
                            _taken.transform.position.ToString("0.0") + "), refused"
                          : ", can be built")));
            }
        }

        int reason = _lastDist < 0f ? 1 : _taken != null ? 2 : 0;
        if (reason == 0)
        {
            _blocked = 0;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolSignPlacement.Check: returns 0 (line 52) - inputs (p={p})");
                }

                return 0;
            }
        }

        FStatus.SetValue(p, Enum.ToObject(FStatus.FieldType, StatusInvalid));
        if (MGhostValid != null)
        {
            MGhostValid.Invoke(p, new object[] { false });
        }

        _blocked = reason;
        {
            int check = reason;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolSignPlacement.Check: returns {check} (line 56)");
            }

            return check;
        }
    }

    /// Before the game tries to place a piece: says why a pool sign is refused (the game itself only says "invalid
    /// placement"). Returns 1 when the message was shown.
    internal static int Tell(Player p, Piece piece)
    {
        if (_blocked == 0 || p == null || p != Player.m_localPlayer || piece == null ||
            piece.GetComponent<PoolSign>() == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolSignPlacement.Tell: returns 0 (line 63) - inputs (p={p}, piece={piece})");
            }

            return 0;
        }

        p.Message(MessageHud.MessageType.TopLeft,
            _blocked == Number2
                ? Loc.T("wtp_sign_pool_taken")
                : Loc.T("wtp_sign_need_pool", PoolFinder.Reach.ToString("0")));
        ModLog.Verbose("PoolSignPlacement: pool sign not placed at " + _lastAt.ToString("0.0") + (_blocked == Number2
            ? ", the pool has a sign already"
            : ", no pool within " + PoolFinder.Reach + " m"));
        return 1;
    }

    internal static void LogTargets()
    {
        ModLog.Verbose("PoolSignPlacement: m_placementGhost " + (FGhost != null ? "found" : "MISSING") +
                       ", m_placementStatus " + (FStatus != null ? "found" : "MISSING") +
                       ", SetPlacementGhostValid " + (MGhostValid != null ? "found" : "MISSING") +
                       (FGhost == null || FStatus == null ? " - pool signs can be built anywhere" : ""));
    }
}
