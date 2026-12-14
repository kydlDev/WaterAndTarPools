// PoolFish.cs - Fish in pump water pools (user, 2026-10-20: "fish don't swim in the water in my pool ...

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using DrainTarPit.Drain;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Fish in pump water pools (user, 2026-10-20: "fish don't swim in the water in my pool ... they just jump on the
///     floor"). Why (read from the game's Fish code): a fish only knows it is in water through SetLiquidLevel, which
///     the liquid's trigger calls. A pump pool is a LiquidVolume whose LiquidSurface trigger is a thin sheet at the
///     surface, so a fish UNDER the surface is never inside it: m_inWater stays -10000, IsOutOfWater() is true, gravity
///     is switched on and the fish flops on the pool floor. And for swimming the fish asks GetWaterLevel(), which
///     without a WaterVolume (sea / lake) returns the fixed 30 m sea level, so in a pool above the sea every waypoint
///     looks like dry land. Fix: while a fish is inside a pump WATER pool (its x/z on the grid with some water, and not
///     far above the surface) its water level is the pool surface, every physics step before the fish's own update;
///     GetWaterLevel answers the pool surface for points over the pool. Fish in the sea / lakes (a WaterVolume) are
///     never touched. Leaving the pool hands the fish back to the game (water level -10000
///     = out of water).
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
[SuppressMessage("Major Code Smell", "S138:Functions should not have too many lines of code",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static partial class PoolFish
{
    private const float Number9999 = 9999f;

    private const double Number2 = 2d;
    private const float Number3 = 3f;
    private const float Number20 = 20f;
    private const float Number0p5 = 0.5f;
    private const float Number0p2 = 0.2f;
    private const int Number16 = 16;
    private const int Number22 = 2;
    private const float Epsilon0p0001 = 0.0001f;
    private const float Number0p05 = 0.05f;
    private const float Number0p4 = 0.4f;
    private const float Number50 = 50f;
    private const float Number10000 = 10000f;
    private const float Number23 = 2f;

    private const float MinWater = 0.05f; // m of water at the fish's x/z that counts as "in the pool"
    private const float AboveSurface = 2f; // a fish this far above the surface (a jump) still belongs to the pool
    private const int RecheckEvery = 5; // physics steps between two pool look-ups of one fish

    private const int LeaveAfter = 4; // pool look-ups in a row that must miss before a fish counts as out of the pool
    private const float ReportEvery = 3f; // s between two debug state lines of one fish in a pool

    // T-44 (debugger, log 19:51): "water level asks 0" while "swim targets 0 of 60 tries" - inside RandomizeWaypoint
    // the game's GetPointDepth / GetWaterLevel calls never reached the GetWaterLevel patch (most likely inlined by the
    // JIT, so a patch on that
    // small method is skipped there);
    // every target looked like dry land (sea level 30 m under the pool) and was refused. So for a fish in a pump pool
    // RandomizeWaypoint itself is replaced: the same rules as the game (a point within m_swimRange of the spawn point,
    // at least m_minDepth of water there AND halfway there, swim depth between m_minDepth and m_maxDepth under the
    // surface), but the depth is the pool's. Up to TargetTries points per call (the pool is small compared to the swim
    // range). Fish in the sea / lakes run the game's own code. Fishing floats are not looked for in pools (yet).
    private const int TargetTries = 8;

    private const float RetryAfter = 0.25f; // s between two target searches that found nothing

    // T-61 (user: "is there a way to block fishes from going through the walls of pool and landing outside? also from
    // jumping out of the pool"): the game moves a fish with its rigidbody, and built walls do not stop it. After the
    // fish's own update (only the owner, who moves it): when the point EdgeLook ahead of it (horizontal speed) is
    // outside the pool's water, its horizontal speed is taken away and it picks a new target (it turns back from the
    // edge; a jump keeps going up and down, but not over the wall); when the fish already is outside the water, it is
    // put back at the last point it was inside. A pool that has no water there any more lets the fish go (the game
    // takes over).
    private const float EdgeLook = 0.35f; // m ahead of the fish that must still be pool water

    private const float InnerMargin = 0.6f; // a safe point has pool water this far around it (4 directions)
    private const float ReturnSearch = 6f; // m around a fish that got out where water is looked for

    private static readonly AccessTools.FieldRef<Fish, bool> HaveWaypoint =
        AccessTools.FieldRefAccess<Fish, bool>("m_haveWaypoint");

    private static readonly AccessTools.FieldRef<Fish, bool> IsJumping =
        AccessTools.FieldRefAccess<Fish, bool>("m_isJumping");

    private static readonly AccessTools.FieldRef<Fish, Vector3> Waypoint =
        AccessTools.FieldRefAccess<Fish, Vector3>("m_waypoint");

    private static readonly AccessTools.FieldRef<Fish, Vector3> SpawnPoint =
        AccessTools.FieldRefAccess<Fish, Vector3>("m_spawnPoint");

    private static readonly AccessTools.FieldRef<Fish, Rigidbody> Body =
        AccessTools.FieldRefAccess<Fish, Rigidbody>("m_body");

    private static readonly AccessTools.FieldRef<Fish, ZNetView> Nview =
        AccessTools.FieldRefAccess<Fish, ZNetView>("m_nview");

    private static readonly AccessTools.FieldRef<Fish, int> Colliding =
        AccessTools.FieldRefAccess<Fish, int>("m_isColliding");

    private static readonly AccessTools.FieldRef<Fish, FishingFloat> WaypointFF =
        AccessTools.FieldRefAccess<Fish, FishingFloat>("m_waypointFF");

    private static readonly AccessTools.FieldRef<Fish, float> SwimTimer =
        AccessTools.FieldRefAccess<Fish, float>("m_swimTimer");

    private static readonly AccessTools.FieldRef<Fish, float> BlockChange =
        AccessTools.FieldRefAccess<Fish, float>("m_blockChange");

    private static readonly ConditionalWeakTable<Fish, State> States = new();

    private static readonly AccessTools.FieldRef<Fish, float> InWater =
        AccessTools.FieldRefAccess<Fish, float>("m_inWater");

    private static readonly AccessTools.FieldRef<Fish, WaterVolume> WaterVol =
        AccessTools.FieldRefAccess<Fish, WaterVolume>("m_waterVolume");

    // T-43 debugger (user standard: track everything when DebugLog is on): what the fish is doing, every ReportEvery s
    // while it is in a pool. LevelAsks = how often the game asked GetWaterLevel through our patch (0 = the call never
    // reaches the patch), WaypointTries / Ok = swim targets.
    private static void Report(Fish f, State st)
    {
        Rigidbody b = Body(f);
        ModLog.Verbose("Fish " + f.name + " @" + f.GetInstanceID() + " in " + st.Pool + ": y " +
                       f.transform.position.y.ToString("0.00") + ", water " + st.Surface.ToString("0.00") +
                       ", gravity " + (b != null && b.useGravity) + ", speed " +
                       (b != null ? b.linearVelocity.magnitude.ToString("0.00") : "?") + ", jumping " + IsJumping(f) +
                       ", waypoint " + (HaveWaypoint(f) ? Waypoint(f).ToString("0.0") : "none") + ", spawn " +
                       SpawnPoint(f).ToString("0.0") + ", minDepth " + f.m_minDepth.ToString("0.0") +
                       ", swimRange " + f.m_swimRange.ToString("0") + " | water level asks " + st.LevelAsks + " (" +
                       st.DryAsks + " answered dry), swim targets " + st.WaypointOk + " of " + st.WaypointTries +
                       " tries" +
                       (st.LastTry.Length > 0 ? ", last refused: " + st.LastTry : "") + (st.Flees > 0
                           ? ", fled from a player " + st.Flees + " steps (land check skipped)"
                           : "") +
                       " | owner " + (Nview(f) != null && Nview(f).IsOwner()) + ", water level now " +
                       InWater(f).ToString("0.00") + ", out of water " + f.IsOutOfWater() + ", swim timer " +
                       SwimTimer(f).ToString("0.00") +
                       ", touching " + Colliding(f) + ", game asked for a target " + st.GameCalls +
                       "x, foreign targets replaced " + st.Foreign + ", sea water level overridden " + st.SeaOverrides +
                       "x");
        st.LevelAsks = 0;
        st.DryAsks = 0;
        st.WaypointTries = 0;
        st.WaypointOk = 0;
        st.Flees = 0;
        st.GameCalls = 0;
        st.Foreign = 0;
        st.SeaOverrides = 0;
        st.LastTry = "";
    }

    /// Water depth of the pool at x/z (surface - floor under it), or -1 when there is no pool water there.
    private static float PoolDepth(float x, float z, float surfaceHint, out float surface)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("State.PoolDepth", Number2, $"State.PoolDepth(x={x}, z={z}, surfaceHint={surfaceHint})");
        }

        string pool;
        float floor;
        if (!PoolSurface(new Vector3(x, surfaceHint, z), out surface, out pool))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.PoolDepth:79", Number2,
                    $"State.PoolDepth: returns -1f (line 79) - inputs (x={x}, z={z}, surfaceHint={surfaceHint})");
            }

            return -1f;
        }

        if (ZoneSystem.instance == null ||
            !ZoneSystem.instance.GetSolidHeight(new Vector3(x, surface, z), out floor, 1))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.PoolDepth:80", Number2,
                    $"State.PoolDepth: returns -1f (line 80) - inputs (x={x}, z={z}, surfaceHint={surfaceHint})");
            }

            return -1f;
        } // ray from 1 m over the surface: hoses / roofs above do not count

        {
            float poolDepth = surface - floor;
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.PoolDepth:81", Number2, $"State.PoolDepth: returns {poolDepth} (line 81)");
            }

            return poolDepth;
        }
    }

    /// A swim target in the pool for this fish (the game's rules, the pool's depth). Expected outcome: true exactly
    /// when the fish has a target that this code set (st.OurTarget); false = none found this time (the fish holds still
    /// and it is tried again next step).
    private static bool PickTarget(Fish f, State st, float timeNow)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("State.PickTarget", Number2, $"State.PickTarget(f={f}, st={st}, timeNow={timeNow})");
        }

        st.WaypointTries++;
        if (IsJumping(f))
        {
            st.LastTry = "jumping";
            {
                bool haveWaypoint = HaveWaypoint(f) && Waypoint(f) == st.OurTarget;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("State.PickTarget:90", Number2, $"State.PickTarget: returns {haveWaypoint} (line 90)");
                }

                return haveWaypoint;
            }
        }

        Vector3 pos = f.transform.position;
        Vector3 spawn = SpawnPoint(f);
        for (int i = 0; i < TargetTries; i++)
        {
            Vector2 c = Random.insideUnitCircle * f.m_swimRange;
            float sx = spawn.x + c.x, sz = spawn.z + c.y, surface, mid;
            float depth = PoolDepth(sx, sz, st.Surface, out surface);
            if (depth < f.m_minDepth)
            {
                st.LastTry = "target (" + sx.ToString("0.0") + ", " + sz.ToString("0.0") + ") " +
                             (depth < 0f ? "outside the pool's water" : "only " + depth.ToString("0.00") + " m deep");
                continue;
            }

            float midDepth = PoolDepth((sx + pos.x) * 0.5f, (sz + pos.z) * 0.5f, st.Surface, out mid);
            if (midDepth < f.m_minDepth)
            {
                st.LastTry = "the way to (" + sx.ToString("0.0") + ", " + sz.ToString("0.0") + ") is only " +
                             midDepth.ToString("0.00") + " m deep halfway";
                continue;
            }

            float deepest = Mathf.Min(f.m_maxDepth, depth - f.m_height);
            var wp = new Vector3(sx, surface - Random.Range(f.m_minDepth, Mathf.Max(f.m_minDepth, deepest)), sz);
            Waypoint(f) = wp;
            WaypointFF(f) = null;
            HaveWaypoint(f) = true;
            SwimTimer(f) = Random.Range(f.m_wpDurationMin, f.m_wpDurationMax);
            BlockChange(f) = timeNow + Random.Range(f.m_blockChangeDurationMin, f.m_blockChangeDurationMax);
            st.OurTarget = wp;
            st.WaypointOk++;
            {
                bool pickTarget = HaveWaypoint(f) && Waypoint(f) == st.OurTarget;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("State.PickTarget:106", Number2, $"State.PickTarget: returns {pickTarget} (line 106)");
                }

                return pickTarget;
            }
        }

        HaveWaypoint(f) = false; // an old / foreign target would lead out of the water: hold still instead
        {
            bool pickTargetResult = HaveWaypoint(f);
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.PickTarget:109", Number2,
                    $"State.PickTarget: returns {pickTargetResult} (line 109)");
            }

            return pickTargetResult;
        }
    }

    // T-45 (log 20:15): even with RandomizeWaypoint patched, the fish's own update kept calling the game's original
    // (its targets had the spawn height 39.9 and our counter stayed 0), so the call from the fish's update does not
    // reach the patch either. The swim target is therefore also driven from the fixed-update prefix, which does run
    // (every log line comes from it): a new target when the fish has none, when its target is not one this code set
    // (the game's own, possibly in the air / on land), or just before the game would pick one (swim timer ends).
    private static void DriveTarget(Fish f, State st)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("State.DriveTarget", Number2, $"State.DriveTarget(f={f}, st={st})");
        }

        ZNetView nv = Nview(f);
        if (nv == null || !nv.IsValid() || !nv.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.DriveTarget:120", Number2,
                    $"State.DriveTarget: returns (line 120) - inputs (f={f}, st={st})");
            }

            return;
        } // only the owner moves the fish

        bool have = HaveWaypoint(f), ours = have && Waypoint(f) == st.OurTarget;
        if (have && !ours)
        {
            st.Foreign++;
        }

        if (have && ours && SwimTimer(f) > Time.fixedDeltaTime * Number23)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.DriveTarget:123", Number2,
                    $"State.DriveTarget: returns (line 123) - inputs (f={f}, st={st})");
            }

            return;
        }

        if (!ours && have)
        {
            HaveWaypoint(f) = false; // never follow a target that was not checked against the pool
        }

        if (Time.time < st.NextTry)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.DriveTarget:125", Number2,
                    $"State.DriveTarget: returns (line 125) - inputs (f={f}, st={st})");
            }

            return;
        } // no target found a moment ago: up to 16 rays per try, so not every step

        if (!PickTarget(f, st, Time.time))
        {
            st.NextTry = Time.time + RetryAfter;
        }
    }

    /// The pool surface over world point p, if p is over a pump water pool with water. Expected outcome: true exactly
    /// when a surface was found. T-43: TarPits.TrySample picks the pool with the MOST water at that x/z, which near two
    /// overlapping pools (here: a pool and the lower runoff pool next to it, log 19:42) can be a pool far below the
    /// fish. Now only pools whose surface is not under the fish (by more than the fish's own height) count, and of
    /// those the lowest surface wins (the water the fish is really in).
    internal static bool PoolSurface(Vector3 p, out float surface, out string pool)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("State.PoolSurface", Number2, $"State.PoolSurface(p={p})");
        }

        surface = -Number10000;
        pool = "";
        LiquidVolume best = null, jump = null;
        float bestS = float.MaxValue, jumpS = float.MinValue;
        foreach (LiquidVolume v in TarPits.All)
        {
            if (v == null || v.m_liquidType != LiquidType.Water || !TarPits.IsPumpPool(v))
            {
                continue;
            }

            Vector2 g = TarPits.ToGrid(v, p);
            if (!TarPits.InGrid(v, g))
            {
                continue;
            }

            float depth;
            using (TarPits.Hold(v))
            {
                List<float> d = TarPits.Depths(v);
                if (d == null || d.Count < (v.m_width + 1) * (v.m_width + 1))
                {
                    continue;
                }

                depth = TarPits.DepthAt(v, d, g.x, g.y);
            }

            if (depth < MinWater)
            {
                continue;
            }

            float s = v.GetSurface(p);
            if (s < -Number9999 || s > p.y + Number50)
            {
                continue; // no surface here, or far above (a pool on a higher floor)
            }

            if (s >= p.y - Number0p4)
            {
                if (s < bestS)
                {
                    bestS = s;
                    best = v;
                }
            } // the fish is in this water: the lowest such surface wins
            else if (s >= p.y - AboveSurface && s > jumpS)
            {
                jumpS = s;
                jump = v;
            } // the fish is a little above this surface (a jump)
            else
            {
                // nothing else to do for this case
            }
        }

        if (best == null && jump != null)
        {
            best = jump;
            bestS = jumpS;
        }

        if (best == null)
        {
            bool poolSurface = best != null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.PoolSurface:164", Number2, $"State.PoolSurface: returns {poolSurface} (line 164)");
            }

            return poolSurface;
        }

        surface = bestS;
        pool = best.name;
        {
            bool poolSurfaceResult = best != null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.PoolSurface:166", Number2,
                    $"State.PoolSurface: returns {poolSurfaceResult} (line 166)");
            }

            return poolSurfaceResult;
        }
    }

    /// Holds a fish in its pool. Returns 0 = nothing to do, 1 = stopped at the edge, 2 = put back into the water.
    private static int KeepIn(Fish f, State st)
    {
        if (ModSettings.PoolFishStayIn == null || !ModSettings.PoolFishStayIn.Value || !ModSettings.PoolsOn)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.KeepIn:179", Number2,
                    $"State.KeepIn: returns 0 (line 179) - inputs (f={f}, st={st})");
            }

            return 0;
        }

        ZNetView nv = Nview(f);
        Rigidbody b = Body(f);
        if (nv == null || !nv.IsValid() || !nv.IsOwner() || b == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.KeepIn:181", Number2,
                    $"State.KeepIn: returns 0 (line 181) - inputs (f={f}, st={st})");
            }

            return 0;
        }

        Vector3 pos = b.position;
        float s;
        string pool;
        if (PoolSurface(new Vector3(pos.x, st.Surface, pos.z), out s, out pool))
        {
            if (pos.y <= st.Surface + Number0p05 && Inner(pos, st.Surface))
            {
                st.LastWet = pos; // in the water, away from the edge (not in the air of a jump): a safe point
            }

            Vector3 v = b.linearVelocity, flat = new(v.x, 0f, v.z);
            if (flat.sqrMagnitude < Epsilon0p0001)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("State.KeepIn:188", Number2,
                        $"State.KeepIn: returns 0 (line 188) - inputs (f={f}, st={st})");
                }

                return 0;
            }

            Vector3 ahead = pos + flat.normalized * EdgeLook;
            if (PoolSurface(new Vector3(ahead.x, st.Surface, ahead.z), out s, out pool))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("State.KeepIn:190", Number2,
                        $"State.KeepIn: returns 0 (line 190) - inputs (f={f}, st={st})");
                }

                return 0;
            }

            b.linearVelocity = new Vector3(0f, v.y, 0f); // the wall / the dry edge: no further that way
            if (HaveWaypoint(f) && Waypoint(f) == st.OurTarget)
            {
                SwimTimer(f) = 0f; // new target next step (DriveTarget)
            }

            if (st.Stops++ == 0)
            {
                ModLog.Verbose("Fish " + f.name + " @" + f.GetInstanceID() + " stopped at the edge of " + st.Pool +
                               " at " + pos.ToString("0.0") + " (heading out " + flat.ToString("0.0") + ")");
            }

            return 1;
        }

        // T-61b (log 02:46: two fish that had just loaded at the edge got out, their last point had gone dry): the last
        // safe point if it is still well inside the water, else the closest point well inside the water (within
        // ReturnSearch), else the game takes over
        Vector3 back = st.LastWet;
        if (float.IsNaN(back.x) || !Inner(back, st.Surface))
        {
            float d = FindWater(pos, st.Surface, ReturnSearch, out back);
            if (d < 0f)
            {
                ModLog.Verbose("Fish " + f.name + " @" + f.GetInstanceID() + " is outside the water of " + st.Pool +
                               " and no water within " + ReturnSearch + " m to put it back into: the game takes over");
                return 0;
            }

            ModLog.Verbose("Fish " + f.name + " @" + f.GetInstanceID() +
                           ": its last point in the water is not usable, the closest water well inside the pool is " +
                           d.ToString("0.0") + " m away");
            st.LastWet = back;
        }

        b.position = back;
        f.transform.position = back;
        b.linearVelocity = Vector3.zero;
        HaveWaypoint(f) = false;
        st.Returns++;
        ModLog.Verbose("Fish " + f.name + " @" + f.GetInstanceID() + " was outside the water of " + st.Pool + " at " +
                       pos.ToString("0.0") + ", put back at " + back.ToString("0.0"));
        return Number22;
    }

    /// Pool water at p AND InnerMargin around it (the edge of the water moves while the pool settles, a point right at
    /// it can go dry).
    private static bool Inner(Vector3 p, float surfaceHint)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("State.Inner", Number2, $"State.Inner(p={p}, surfaceHint={surfaceHint})");
        }

        float s;
        string pool;
        var q = new Vector3(p.x, surfaceHint, p.z);
        return PoolSurface(q, out s, out pool) && PoolSurface(q + Vector3.right * InnerMargin, out s, out pool) &&
               PoolSurface(q - Vector3.right * InnerMargin, out s, out pool) &&
               PoolSurface(q + Vector3.forward * InnerMargin, out s, out pool) &&
               PoolSurface(q - Vector3.forward * InnerMargin, out s, out pool);
    }

    /// The closest safe point (Inner) within `radius` of p, at a swimming depth (1 m under the surface, at most half
    /// the water depth). Returns its horizontal distance, -1 = none.
    private static float FindWater(Vector3 p, float surfaceHint, float radius, out Vector3 at)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("State.FindWater", Number2,
                $"State.FindWater(p={p}, surfaceHint={surfaceHint}, radius={radius})");
        }

        at = p;
        for (float r = Number0p5; r <= radius + 0.001f; r += 0.5f)
        {
            for (int i = 0; i < Number16; i++)
            {
                float a = i * Mathf.PI / 8f;
                var q = new Vector3(p.x + Mathf.Cos(a) * r, surfaceHint, p.z + Mathf.Sin(a) * r);
                if (!Inner(q, surfaceHint))
                {
                    continue;
                }

                float surface, depth = PoolDepth(q.x, q.z, surfaceHint, out surface);
                if (depth < Number0p2)
                {
                    continue;
                }

                at = new Vector3(q.x, surface - Mathf.Min(1f, depth * Number0p5), q.z);
                {
                    float findWater = r;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("State.FindWater:242", Number2,
                            $"State.FindWater: returns {findWater} (line 242)");
                    }

                    return findWater;
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.FindWater:244", Number2,
                    $"State.FindWater: returns -1f (line 244) - inputs (p={p}, surfaceHint={surfaceHint}, " +
                    $"radius={radius})");
            }

            return -1f;
        }
    }

    // T-61b: a fish that got out before (earlier version, or the game took it over) and lies on dry land next to a pump
    // pool it was spawned in is put back into that pool. Only the owner; looked at every RecheckEvery steps of the fish
    // (the fixed-update prefix).
    private static int Rescue(Fish f, State st)
    {
        if (ModSettings.PoolFishStayIn == null || !ModSettings.PoolFishStayIn.Value || !ModSettings.PoolsOn ||
            WaterVol(f) != null || !f.IsOutOfWater())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.Rescue:251", Number2,
                    $"State.Rescue: returns 0 (line 251) - inputs (f={f}, st={st})");
            }

            return 0;
        }

        ZNetView nv = Nview(f);
        Rigidbody b = Body(f);
        if (nv == null || !nv.IsValid() || !nv.IsOwner() || b == null || Time.time < st.NextTry)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.Rescue:253", Number2,
                    $"State.Rescue: returns 0 (line 253) - inputs (f={f}, st={st})");
            }

            return 0;
        }

        st.NextTry = Time.time + 1f;
        Vector3 spawn = SpawnPoint(f);
        float s;
        string pool;
        if (!PoolSurface(spawn, out s, out pool) ||
            (new Vector2(spawn.x, spawn.z) - new Vector2(b.position.x, b.position.z)).magnitude > Number20)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.Rescue:257", Number2,
                    $"State.Rescue: returns 0 (line 257) - inputs (f={f}, st={st})");
            }

            return 0;
        }

        Vector3 back;
        if (FindWater(b.position, s, ReturnSearch, out back) < 0f && FindWater(spawn, s, Number3, out back) < 0f)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.Rescue:259", Number2,
                    $"State.Rescue: returns 0 (line 259) - inputs (f={f}, st={st})");
            }

            return 0;
        }

        Vector3 was = b.position;
        b.position = back;
        f.transform.position = back;
        b.linearVelocity = Vector3.zero;
        HaveWaypoint(f) = false;
        ModLog.Verbose("Fish " + f.name + " @" + f.GetInstanceID() + " lay outside pump pool " + pool + " at " +
                       was.ToString("0.0") + " (spawned in it), put back into the water at " + back.ToString("0.0"));
        return 1;
    }

    private sealed class State
    {
        internal int Countdown, Misses;
        internal bool InPool;
        internal string LastTry = "";
        internal Vector3 LastWet = new(float.NaN, 0f, 0f);
        internal int LevelAsks, DryAsks, WaypointTries, WaypointOk, Flees, GameCalls, Foreign, SeaOverrides;
        internal float NextReport, NextTry;
        internal Vector3 OurTarget = new(float.NaN, 0f, 0f);
        internal string Pool = "";
        internal int Stops, Returns; // T-61: last point inside the pool's water, how often the fish was held in
        internal float Surface = -10000f;
    }

    // T-46 (log 20:21, fish report "water level now 29.8, out of water True" right after the fish's update): the sea's
    // WaterVolume trigger reaches up over the coastal pool and calls SetLiquidLevel(sea surface) on the fish every
    // step, so it thought the water was under it and flopped. While the fish is in a pump pool, a lower water level
    // from the sea (or a lake) is replaced by the pool surface and the sea is not taken. T-44: when a player is near,
    // the fish swims away with "avoid land", which asks the same depth as above (GetPointDepth) and, getting the sea
    // level, stops the fish dead in a pool. For a fish in a pump pool that check is skipped: the swim targets already
    // keep it in deep water.
}
