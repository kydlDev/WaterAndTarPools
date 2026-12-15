// PoolFish.cs - Fish in pump water pools (user, 2026-10-20: "fish don't swim in the water in my pool ...

using System.Collections.Generic;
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

    private const float RadiusSlack = 0.001f;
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
        bool gravity = b != null && b.useGravity;
        string speed = b != null ? b.linearVelocity.magnitude.ToString("0.00") : "?";
        string waypoint = HaveWaypoint(f) ? Waypoint(f).ToString("0.0") : "none";
        string refused = st.LastTry.Length > 0 ? ", last refused: " + st.LastTry : "";
        string fled = st.Flees > 0 ? ", fled from a player " + st.Flees + " steps (land check skipped)" : "";
        bool owner = Nview(f) != null && Nview(f).IsOwner();
        ModLog.Verbose("Fish " + f.name + " @" + f.GetInstanceID() + " in " + st.Pool + ": y " +
                       f.transform.position.y.ToString("0.00") + ", water " + st.Surface.ToString("0.00") +
                       ", gravity " + gravity + ", speed " +
                       speed + ", jumping " + IsJumping(f) +
                       ", waypoint " + waypoint + ", spawn " +
                       SpawnPoint(f).ToString("0.0") + ", minDepth " + f.m_minDepth.ToString("0.0") +
                       ", swimRange " + f.m_swimRange.ToString("0") + " | water level asks " + st.LevelAsks + " (" +
                       st.DryAsks + " answered dry), swim targets " + st.WaypointOk + " of " + st.WaypointTries +
                       " tries" +
                       refused + fled +
                       " | owner " + owner + ", water level now " +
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
        bool result;
        if (IsJumping(f))
        {
            st.LastTry = "jumping";
            result = HaveWaypoint(f) && Waypoint(f) == st.OurTarget;
        }
        else
        {
            result = SearchTarget(f, st, timeNow);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("State.PickTarget:90", Number2, $"State.PickTarget: returns {result} (jumping={IsJumping(f)})");
        }

        return result;
    }

    private static bool SearchTarget(Fish f, State st, float timeNow)
    {
        Vector3 pos = f.transform.position;
        Vector3 spawn = SpawnPoint(f);
        bool found = false;
        for (int i = 0; i < TargetTries && !found; i++)
        {
            found = TryCandidate(f, st, new Vector3[] { pos, spawn }, timeNow);
        }

        bool result = false;
        if (found)
        {
            result = HaveWaypoint(f) && Waypoint(f) == st.OurTarget;
        }
        else
        {
            HaveWaypoint(f) = false; // an old / foreign target would lead out of the water: hold still instead
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("State.SearchTarget", Number2, $"State.SearchTarget: returns {result} (found={found})");
        }

        return result;
    }

    /// One random candidate target: set as the fish's waypoint when the water is deep enough there and halfway;
    /// `ps` = fish position, spawn point.
    private static bool TryCandidate(Fish f, State st, Vector3[] ps, float timeNow)
    {
        Vector3 pos = ps[0], spawn = ps[1];
        Vector2 c = Random.insideUnitCircle * f.m_swimRange;
        float sx = spawn.x + c.x, sz = spawn.z + c.y, surface, mid;
        float depth = PoolDepth(sx, sz, st.Surface, out surface);
        float midDepth = depth < f.m_minDepth
            ? 0f
            : PoolDepth((sx + pos.x) * 0.5f, (sz + pos.z) * 0.5f, st.Surface, out mid);
        bool ok = false;
        if (depth < f.m_minDepth)
        {
            st.LastTry = "target (" + sx.ToString("0.0") + ", " + sz.ToString("0.0") + ") " +
                         (depth < 0f ? "outside the pool's water" : "only " + depth.ToString("0.00") + " m deep");
        }
        else if (midDepth < f.m_minDepth)
        {
            st.LastTry = "the way to (" + sx.ToString("0.0") + ", " + sz.ToString("0.0") + ") is only " +
                         midDepth.ToString("0.00") + " m deep halfway";
        }
        else
        {
            float deepest = Mathf.Min(f.m_maxDepth, depth - f.m_height);
            var wp = new Vector3(sx, surface - Random.Range(f.m_minDepth, Mathf.Max(f.m_minDepth, deepest)), sz);
            Waypoint(f) = wp;
            WaypointFF(f) = null;
            HaveWaypoint(f) = true;
            SwimTimer(f) = Random.Range(f.m_wpDurationMin, f.m_wpDurationMax);
            BlockChange(f) = timeNow + Random.Range(f.m_blockChangeDurationMin, f.m_blockChangeDurationMax);
            st.OurTarget = wp;
            st.WaypointOk++;
            ok = true;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("State.TryCandidate", Number2,
                $"State.TryCandidate: returns {ok} (depth={depth}, mid={midDepth})");
        }

        return ok;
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
        bool owner = nv != null && nv.IsValid() && nv.IsOwner(); // only the owner moves the fish
        if (!owner || KeepTarget(f, st) || Time.time < st.NextTry)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.DriveTarget:120", Number2,
                    $"State.DriveTarget: returns (owner={owner}, nextTry={st.NextTry}) - inputs (f={f}, st={st})");
            }

            return;
        } // no target found a moment ago: up to 16 rays per try, so not every step

        if (!PickTarget(f, st, Time.time))
        {
            st.NextTry = Time.time + RetryAfter;
        }
    }

    /// True when the fish still swims to a target this code set (and has time left); a foreign target is counted and
    /// cleared (never follow a target that was not checked against the pool).
    private static bool KeepTarget(Fish f, State st)
    {
        bool have = HaveWaypoint(f), ours = have && Waypoint(f) == st.OurTarget;
        if (have && !ours)
        {
            st.Foreign++;
            HaveWaypoint(f) = false;
        }

        bool keep = ours && SwimTimer(f) > Time.fixedDeltaTime * Number23;
        if (RuleLog.IsOn())
        {
            ModLog.Every("State.KeepTarget", Number2, $"State.KeepTarget: returns {keep} (have={have}, ours={ours})");
        }

        return keep;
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
            float s = CandidateSurface(v, p);
            if (float.IsNaN(s))
            {
                continue;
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

        bool found = best != null;
        if (found)
        {
            surface = bestS;
            pool = best.name;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("State.PoolSurface:166", Number2,
                $"State.PoolSurface: returns {found} (surface={surface}, pool={pool})");
        }

        return found;
    }

    /// The surface of pump pool v over p, or NaN when v does not count (not a pump pool, p outside its grid, too dry,
    /// no surface here or far above, a pool on a higher floor).
    private static float CandidateSurface(LiquidVolume v, Vector3 p)
    {
        float result = float.NaN;
        if (v != null && v.m_liquidType == LiquidType.Water && TarPits.IsPumpPool(v))
        {
            Vector2 g = TarPits.ToGrid(v, p);
            float depth = TarPits.InGrid(v, g) ? GridDepth(v, g) : -1f;
            float s = depth < MinWater ? float.NaN : v.GetSurface(p);
            if (!float.IsNaN(s) && s >= -Number9999 && s <= p.y + Number50)
            {
                result = s;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("State.CandidateSurface", Number2,
                $"State.CandidateSurface: returns {result} (p={p})");
        }

        return result;
    }

    /// The water depth of v at grid point g; -1 when the depth list is not ready.
    private static float GridDepth(LiquidVolume v, Vector2 g)
    {
        float depth = -1f;
        using (TarPits.Hold(v))
        {
            List<float> d = TarPits.Depths(v);
            if (d != null && d.Count >= (v.m_width + 1) * (v.m_width + 1))
            {
                depth = TarPits.DepthAt(v, d, g.x, g.y);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("State.GridDepth", Number2, $"State.GridDepth: returns {depth} (g={g})");
        }

        return depth;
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
