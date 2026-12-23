// PoolJump.cs - T-63 (user: "give a boost in jump to player if they struggle to get out of pool at ...

using System.Collections.Generic;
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
internal static partial class PoolJump
{
    private const float EdgeStep = 0.5f;

    private const double LogSeconds = 2d;
    private const float MinLiftLeft = 0.05f;
    private const float Epsilon0p0001 = 0.0001f;
    private const float MinEdgeDepth = 0.15f;
    private const int SearchDirections = 8;
    private const float MinSurfaceAbove = 0.2f;

    private const float PressWindow = 3f; // s in which the presses must come
    private const float ReachSlack = 0.001f;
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
        bool switchedOff = ModSettings.PoolJumpBoost == null || !ModSettings.PoolJumpBoost.Value ||
                           !ModSettings.PoolsOn;
        int result = 0;
        if (!switchedOff && p != null && p == Player.m_localPlayer && !p.IsDead())
        {
            result = CountPress(p);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolJump.Pressed:38", LogSeconds,
                $"PoolJump.Pressed: returns {result} (p={p}, switchedOff={switchedOff})");
        }

        return result;
    }

    private static int CountPress(Player p)
    {
        Vector3 pos = p.transform.position;
        LiquidVolume v;
        float depth, surface;
        bool inPool = TarPits.TrySample(pos, out v, out depth, out surface, LiquidType.All) &&
                      TarPits.IsPumpPool(v) && depth >= MinDepth && surface >= pos.y + MinSurfaceAbove;
        int result = 0;
        Vector3 dir = Vector3.zero;
        int dry = inPool ? DryAround(v, pos, out dir) : 0;
        if (!inPool)
        {
            ResetPresses("jump outside a pump pool");
        }
        else if (dry == 0)
        {
            ResetPresses("jump in the middle of " + v.name + " (no edge within " + EdgeReach + " m)");
        }
        else
        {
            result = AddPress(v, depth, dry) ? StartLift(v, pos, dir) : 0;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolJump.CountPress", LogSeconds,
                $"PoolJump.CountPress: returns {result} (inPool={inPool}, dry={dry}, p={p})");
        }

        return result;
    }

    /// Counts this press; true when there are enough of them for a lift.
    private static bool AddPress(LiquidVolume v, float depth, int dry)
    {
        float now = Time.time;
        Presses.Add(now);
        Presses.RemoveAll(t => now - t > PressWindow);
        int need = ModSettings.PoolJumpPresses.Value;
        ModLog.Verbose("PoolJump: jump " + Presses.Count + " of " + need + " at the edge of " + v.name + " (" +
                       TarPits.LiquidOf(v) + ", " + depth.ToString("0.0") + " m deep, " + dry + " dry direction(s))");
        bool enough = Presses.Count >= need;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolJump.AddPress", LogSeconds,
                $"PoolJump.AddPress: returns {enough} (presses={Presses.Count})");
        }

        return enough;
    }

    private static int StartLift(LiquidVolume v, Vector3 pos, Vector3 dir)
    {
        Presses.Clear();
        _targetY = pos.y + ModSettings.PoolJumpHeight.Value;
        _edgeDir = dir;
        _liftEnd = Time.time + MaxLift;
        ModLog.Info("PoolJump: lift out of " + v.name + " from y " + pos.y.ToString("0.0") + " to " +
                    _targetY.ToString("0.0") + ", towards " + dir.ToString("0.0"));
        ModLog.Verbose($"PoolJump.StartLift: returns 1 (targetY={_targetY}, liftEnd={_liftEnd})");
        return 1;
    }

    private static void ResetPresses(string why)
    {
        if (Presses.Count > 0)
        {
            ModLog.Verbose($"PoolJump: {why}, count reset (presses={Presses.Count})");
        }

        Presses.Clear();
    }

    /// How many of 8 directions reach a dry spot (or a spot outside the pool) within EdgeReach; `dir` = their average
    /// (flat, length 1).
    private static int DryAround(LiquidVolume v, Vector3 pos, out Vector3 dir)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolJump.DryAround", LogSeconds, $"PoolJump.DryAround(v={v}, pos={pos})");
        }

        dir = Vector3.zero;
        int n = 0;
        for (int i = 0; i < SearchDirections; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            for (float r = EdgeStep; r <= EdgeReach + ReachSlack; r += EdgeStep)
            {
                LiquidVolume v2;
                float depth, s;
                Vector3 q = pos + d * r;
                if (TarPits.TrySample(q, out v2, out depth, out s, LiquidType.All) && v2 == v && depth > MinEdgeDepth)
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
                ModLog.Every("PoolJump.DryAround:80", LogSeconds, $"PoolJump.DryAround: returns {dryAround} (line 80)");
            }

            return dryAround;
        }
    }

    /// After the game's motion step of the local player: keeps the upward speed at what reaches the target height.
    /// Returns 1 while lifting.
    internal static int Lift(Character c)
    {
        bool active = _liftEnd >= 0f && c != null && c == Player.m_localPlayer;
        int result = active ? LiftStep(c) : 0;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolJump.Lift:86", LogSeconds, $"PoolJump.Lift: returns {result} (active={active}, c={c})");
        }

        return result;
    }

    /// One step of a running lift: ends it (0) or keeps the upward speed up (1).
    private static int LiftStep(Character c)
    {
        Rigidbody b = Body(c);
        float now = Time.time, left = _targetY - c.transform.position.y;
        bool over = b == null || now > _liftEnd || left < MinLiftLeft;
        if (over)
        {
            ModLog.Verbose("PoolJump: lift ended (" + LiftEndReason(b, now) + ") at y " +
                           c.transform.position.y.ToString("0.0"));
            _liftEnd = -1f;
        }
        else
        {
            float speedUp = Boost(b, left);
            if (!c.InLiquid()) // out of the liquid: the arc carries the rest
            {
                ModLog.Verbose("PoolJump: out of the liquid at y " + c.transform.position.y.ToString("0.0") +
                               ", speed up " + speedUp.ToString("0.0") + " m/s, the arc does the rest");
                _liftEnd = -1f;
            }
        }

        int result = over ? 0 : 1;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolJump.LiftStep", LogSeconds,
                $"PoolJump.LiftStep: returns {result} (over={over}, left={left})");
        }

        return result;
    }

    /// Keeps the upward speed at what reaches the target height, and the push towards the edge; returns the speed up.
    private static float Boost(Rigidbody b, float left)
    {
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
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolJump.Boost", LogSeconds, $"PoolJump.Boost: returns {vel.y} (left={left})");
        }

        return vel.y;
    }

    private static string LiftEndReason(Rigidbody b, float now)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolJump.LiftEndReason(body present={b != null}, now={now})");
        }

        if (b == null)
        {
            const string liftEndReason = "no body";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolJump.LiftEndReason: returns {liftEndReason}");
            }

            return liftEndReason;
        }

        string liftEndReason2 = now > _liftEnd ? "time" : "height reached";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolJump.LiftEndReason: returns {liftEndReason2}");
        }

        return liftEndReason2;
    }
}
