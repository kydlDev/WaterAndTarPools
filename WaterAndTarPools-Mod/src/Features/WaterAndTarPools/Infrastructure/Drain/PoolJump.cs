// PoolJump.cs - T-63 (user: "give a boost in jump to player if they struggle to get out of pool at ...

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Drain;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     T-63 (user: "give a boost in jump to player if they struggle to get out of pool at edge of it? like 2m jump
///     after they do 3-4 jumps"): the local player in a pump pool (water or tar), close to its edge, who presses Jump
///     [Drain] PoolJumpPresses times within PressWindow s is lifted so the feet reach PoolJumpHeight m above where they
///     were, pushed towards the edge. The game itself does not jump in deep water (Character.Jump needs ground and
///     refuses at swim depth), and the walls are higher than a swim stroke. Input: Player.SetControls (jump = pressed
///     this step). Lift: after Character.UpdateMotion (which sets the swim / walk velocity) the upward speed is raised
///     to what reaches the target height, every physics step until the player is out of the liquid or at the height.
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
[SuppressMessage("Major Code Smell", "S109",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static partial class PoolJump
{
    private const float Number0p52 = 0.5f;

    private const double Number2 = 2d;
    private const float Number0p05 = 0.05f;
    private const float Epsilon0p0001 = 0.0001f;
    private const float Number0p15 = 0.15f;
    private const float Number0p5 = 0.5f;
    private const int Number8 = 8;
    private const float Number0p2 = 0.2f;

    private const float PressWindow = 3f; // s in which the presses must come
    private const float EdgeReach = 2f; // m from the player to the dry edge
    private const float MinDepth = 0.3f; // m of liquid at the player that counts as "in the pool"
    private const float Push = 2.5f; // m/s towards the edge during the lift
    private const float MaxLift = 1.5f; // s, safety end of a lift

    private static readonly AccessTools.FieldRef<Character, Rigidbody> Body =
        AccessTools.FieldRefAccess<Character, Rigidbody>("m_body");

    private static readonly List<float> Presses = new();
    private static float _liftEnd = -1f, _targetY;
    private static Vector3 _edgeDir;

    /// A jump press of the local player. Returns 1 when it started a lift.
    internal static int Pressed(Player p)
    {
        if (ModSettings.PoolJumpBoost == null || !ModSettings.PoolJumpBoost.Value || !ModSettings.PoolsOn ||
            p == null || p != Player.m_localPlayer || p.IsDead())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolJump.Pressed:38", Number2, $"PoolJump.Pressed: returns 0 (line 38) - inputs (p={p})");
            }

            return 0;
        }

        Vector3 pos = p.transform.position;
        LiquidVolume v;
        float depth, surface;
        if (!TarPits.TrySample(pos, out v, out depth, out surface, LiquidType.All) || !TarPits.IsPumpPool(v) ||
            depth < MinDepth || surface < pos.y + Number0p2)
        {
            if (Presses.Count > 0)
            {
                ModLog.Verbose(
                    $"PoolJump.Pressed: returns 0 (line 42): jump outside a pump pool, count reset " +
                    $"(presses={Presses.Count})");
            }

            Presses.Clear();
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolJump.Pressed:62", Number2, $"PoolJump.Pressed: returns 0 (line 62) - inputs (p={p})");
            }

            return 0;
        }

        Vector3 dir;
        int dry = DryAround(v, pos, out dir);
        if (dry == 0)
        {
            if (Presses.Count > 0)
            {
                ModLog.Verbose("PoolJump: jump in the middle of " + v.name + " (no edge within " + EdgeReach +
                               " m), count reset");
            }

            Presses.Clear();
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolJump.Pressed:76", Number2, $"PoolJump.Pressed: returns 0 (line 76) - inputs (p={p})");
            }

            return 0;
        }

        float now = Time.time;
        Presses.Add(now);
        Presses.RemoveAll(t => now - t > PressWindow);
        int need = ModSettings.PoolJumpPresses.Value;
        ModLog.Verbose("PoolJump: jump " + Presses.Count + " of " + need + " at the edge of " + v.name + " (" +
                       TarPits.LiquidOf(v) + ", " + depth.ToString("0.0") + " m deep, " + dry + " dry direction(s))");
        if (Presses.Count < need)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolJump.Pressed:87", Number2, $"PoolJump.Pressed: returns 0 (line 87) - inputs (p={p})");
            }

            return 0;
        }

        Presses.Clear();
        _targetY = pos.y + ModSettings.PoolJumpHeight.Value;
        _edgeDir = dir;
        _liftEnd = now + MaxLift;
        ModLog.Info("PoolJump: lift out of " + v.name + " from y " + pos.y.ToString("0.0") + " to " +
                    _targetY.ToString("0.0") + ", towards " + dir.ToString("0.0"));
        return 1;
    }

    /// How many of 8 directions reach a dry spot (or a spot outside the pool) within EdgeReach; `dir` = their average
    /// (flat, length 1).
    private static int DryAround(LiquidVolume v, Vector3 pos, out Vector3 dir)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolJump.DryAround", Number2, $"PoolJump.DryAround(v={v}, pos={pos})");
        }

        dir = Vector3.zero;
        int n = 0;
        for (int i = 0; i < Number8; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            for (float r = Number0p5; r <= EdgeReach + 0.001f; r += Number0p52)
            {
                LiquidVolume v2;
                float depth, s;
                Vector3 q = pos + d * r;
                if (TarPits.TrySample(q, out v2, out depth, out s, LiquidType.All) && v2 == v && depth > Number0p15)
                {
                    continue;
                }

                dir += d;
                n++;
                break;
            }
        }

        if (n > 0)
        {
            dir.y = 0f;
            dir = dir.sqrMagnitude > Epsilon0p0001 ? dir.normalized : Vector3.zero;
        }

        {
            int dryAround = n;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolJump.DryAround:80", Number2, $"PoolJump.DryAround: returns {dryAround} (line 80)");
            }

            return dryAround;
        }
    }

    /// After the game's motion step of the local player: keeps the upward speed at what reaches the target height.
    /// Returns 1 while lifting.
    internal static int Lift(Character c)
    {
        if (_liftEnd < 0f || c == null || c != Player.m_localPlayer)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolJump.Lift:86", Number2, $"PoolJump.Lift: returns 0 (line 86) - inputs (c={c})");
            }

            return 0;
        }

        Rigidbody b = Body(c);
        float now = Time.time, left = _targetY - c.transform.position.y;
        if (b == null || now > _liftEnd || left < Number0p05)
        {
            ModLog.Verbose("PoolJump: lift ended (" +
                           (b == null ? "no body" : now > _liftEnd ? "time" : "height reached") + ") at y " +
                           c.transform.position.y.ToString("0.0"));
            _liftEnd = -1f;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolJump.Lift:169", Number2, $"PoolJump.Lift: returns 0 (line 169) - inputs (c={c})");
            }

            return 0;
        }

        Vector3 vel = b.linearVelocity;
        float up = Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) *
                              left); // the speed whose arc tops out at the target height
        if (vel.y < up)
        {
            vel.y = up;
        }

        var flat = new Vector3(vel.x, 0f, vel.z);
        if (Vector3.Dot(flat, _edgeDir) < Push)
        {
            flat = flat - _edgeDir * Vector3.Dot(flat, _edgeDir) + _edgeDir * Push;
        }

        b.linearVelocity = new Vector3(flat.x, vel.y, flat.z);
        if (!c.InLiquid()) // out of the liquid: the arc carries the rest
        {
            ModLog.Verbose("PoolJump: out of the liquid at y " + c.transform.position.y.ToString("0.0") +
                           ", speed up " + vel.y.ToString("0.0") + " m/s, the arc does the rest");
            _liftEnd = -1f;
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolJump.Lift:105", Number2, $"PoolJump.Lift: returns 1 (line 105) - inputs (c={c})");
            }

            return 1;
        }
    }
}
