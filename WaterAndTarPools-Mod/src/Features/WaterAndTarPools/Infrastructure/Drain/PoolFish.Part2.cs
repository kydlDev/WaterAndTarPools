// PoolFish.Part2.cs - more members of PoolFish (class split: no class over 500 lines)

using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

internal static partial class PoolFish
{
    /// Holds a fish in its pool. Returns 0 = nothing to do, 1 = stopped at the edge, 2 = put back into the water.
    private static int KeepIn(Fish f, State st)
    {
        int result = 0;
        ZNetView nv = Nview(f);
        Rigidbody b = Body(f);
        bool on = ModSettings.PoolFishStayIn != null && ModSettings.PoolFishStayIn.Value && ModSettings.PoolsOn;
        bool mine = nv != null && nv.IsValid() && nv.IsOwner() && b != null;
        if (on && mine)
        {
            Vector3 pos = b.position;
            float s;
            string pool;
            result = PoolSurface(new Vector3(pos.x, st.Surface, pos.z), out s, out pool)
                ? HoldAtEdge(f, st, b)
                : PutBack(f, st, b);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("State.KeepIn:179", LogSeconds, $"State.KeepIn: returns {result} (f={f}, on={on}, " +
                                                         $"mine={mine})");
        }

        return result;
    }

    /// The fish is in the water: remember a safe point, and stop it when it swims out of the water (1 = stopped).
    private static int HoldAtEdge(Fish f, State st, Rigidbody b)
    {
        Vector3 pos = b.position;
        if (pos.y <= st.Surface + SurfaceSlack && Inner(pos, st.Surface))
        {
            st.LastWet = pos; // in the water, away from the edge (not in the air of a jump): a safe point
        }

        Vector3 v = b.linearVelocity, flat = new(v.x, 0f, v.z);
        int result = 0;
        if (flat.sqrMagnitude >= Epsilon0p0001)
        {
            Vector3 ahead = pos + flat.normalized * EdgeLook;
            float s;
            string pool;
            if (!PoolSurface(new Vector3(ahead.x, st.Surface, ahead.z), out s, out pool))
            {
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

                result = 1;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("State.HoldAtEdge:188", LogSeconds,
                $"State.HoldAtEdge: returns {result} (f={f}, flat={flat.sqrMagnitude})");
        }

        return result;
    }

    /// The fish is outside the water. T-61b (log 02:46: two fish that had just loaded at the edge got out, their last
    /// point had gone dry): the last safe point if it is still well inside the water, else the closest point well
    /// inside the water (within ReturnSearch), else the game takes over (0). 2 = put back.
    private static int PutBack(Fish f, State st, Rigidbody b)
    {
        Vector3 pos = b.position;
        Vector3 back = st.LastWet;
        bool usable = !float.IsNaN(back.x) && Inner(back, st.Surface);
        if (!usable)
        {
            float d = FindWater(pos, st.Surface, ReturnSearch, out back);
            if (d < 0f)
            {
                ModLog.Verbose("Fish " + f.name + " @" + f.GetInstanceID() + " is outside the water of " + st.Pool +
                               " and no water within " + ReturnSearch + " m to put it back into: the game takes over");
            }
            else
            {
                ModLog.Verbose("Fish " + f.name + " @" + f.GetInstanceID() +
                               ": its last point in the water is not usable, the closest water well inside the pool " +
                               "is " + d.ToString("0.0") + " m away");
                st.LastWet = back;
                usable = true;
            }
        }

        int result = 0;
        if (usable)
        {
            b.position = back;
            f.transform.position = back;
            b.linearVelocity = Vector3.zero;
            HaveWaypoint(f) = false;
            st.Returns++;
            ModLog.Verbose("Fish " + f.name + " @" + f.GetInstanceID() + " was outside the water of " + st.Pool +
                           " at " + pos.ToString("0.0") + ", put back at " + back.ToString("0.0"));
            result = MovedBack;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("State.PutBack:200", LogSeconds, $"State.PutBack: returns {result} (f={f}, usable={usable})");
        }

        return result;
    }

    /// Pool water at p AND InnerMargin around it (the edge of the water moves while the pool settles, a point right at
    /// it can go dry).
    private static bool Inner(Vector3 p, float surfaceHint)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("State.Inner", LogSeconds, $"State.Inner(p={p}, surfaceHint={surfaceHint})");
        }

        float s;
        string pool;
        var q = new Vector3(p.x, surfaceHint, p.z);
        bool centre = PoolSurface(q, out s, out pool);
        bool sides = PoolSurface(q + Vector3.right * InnerMargin, out s, out pool) &&
                     PoolSurface(q - Vector3.right * InnerMargin, out s, out pool);
        bool ends = PoolSurface(q + Vector3.forward * InnerMargin, out s, out pool) &&
                    PoolSurface(q - Vector3.forward * InnerMargin, out s, out pool);
        bool inner = centre && sides && ends;
        ModLog.Verbose($"PoolFish.Inner: returns {inner} (centre={centre}, sides={sides}, ends={ends})");
        return inner;
    }

    /// The closest safe point (Inner) within `radius` of p, at a swimming depth (1 m under the surface, at most half
    /// the water depth). Returns its horizontal distance, -1 = none.
    private static float FindWater(Vector3 p, float surfaceHint, float radius, out Vector3 at)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("State.FindWater", LogSeconds,
                $"State.FindWater(p={p}, surfaceHint={surfaceHint}, radius={radius})");
        }

        at = p;
        for (float r = HalfStep; r <= radius + RadiusSlack; r += HalfStep)
        {
            for (int i = 0; i < SearchDirections; i++)
            {
                float a = i * Mathf.PI / 8f;
                var q = new Vector3(p.x + Mathf.Cos(a) * r, surfaceHint, p.z + Mathf.Sin(a) * r);
                if (!Inner(q, surfaceHint))
                {
                    continue;
                }

                float surface, depth = PoolDepth(q.x, q.z, surfaceHint, out surface);
                if (depth < MinFishDepth)
                {
                    continue;
                }

                at = new Vector3(q.x, surface - Mathf.Min(1f, depth * HalfDepth), q.z);
                {
                    float findWater = r;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("State.FindWater:242", LogSeconds,
                            $"State.FindWater: returns {findWater} (line 242)");
                    }

                    return findWater;
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("State.FindWater:244", LogSeconds,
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
        int result = 0;
        Rigidbody b = Body(f);
        bool can = RescuePossible(f, st, b);
        if (can)
        {
            result = RescueInto(f, st, b);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("State.Rescue:251", LogSeconds, $"State.Rescue: returns {result} (f={f}, can={can})");
        }

        return result;
    }

    /// Only the owner, only a fish with no water volume that lies out of the water, and not every step.
    private static bool FishStayInOff()
    {
        bool off = ModSettings.PoolFishStayIn == null || !ModSettings.PoolFishStayIn.Value || !ModSettings.PoolsOn;
        if (RuleLog.IsOn())
        {
            ModLog.Every("State.FishStayInOff", LogSeconds, $"State.FishStayInOff: returns {off}");
        }

        return off;
    }

    private static bool NotOwner(Fish f)
    {
        ZNetView nv = Nview(f);
        bool notMine = nv == null || !nv.IsValid() || !nv.IsOwner();
        if (RuleLog.IsOn())
        {
            ModLog.Every("State.NotOwner", LogSeconds, $"State.NotOwner: returns {notMine} (f={f})");
        }

        return notMine;
    }

    private static bool RescuePossible(Fish f, State st, Rigidbody b)
    {
        bool switchedOff = FishStayInOff();
        bool notMine = NotOwner(f);
        bool eligible = !switchedOff && WaterVol(f) == null && f.IsOutOfWater();
        bool can = eligible && !notMine && b != null && Time.time >= st.NextTry;
        if (RuleLog.IsOn())
        {
            ModLog.Every("State.RescuePossible", LogSeconds,
                $"State.RescuePossible: returns {can} (f={f}, switchedOff={switchedOff}, notMine={notMine})");
        }

        return can;
    }

    /// Puts the fish back into the pool it was spawned in (1), when that pool is near and has water.
    private static int RescueInto(Fish f, State st, Rigidbody b)
    {
        st.NextTry = Time.time + 1f;
        Vector3 spawn = SpawnPoint(f);
        float s;
        string pool;
        Vector3 back;
        bool near = PoolSurface(spawn, out s, out pool) &&
                    (new Vector2(spawn.x, spawn.z) - new Vector2(b.position.x, b.position.z)).magnitude <= SpawnRange;
        int result = 0;
        if (near && (FindWater(b.position, s, ReturnSearch, out back) >= 0f ||
                     FindWater(spawn, s, SpawnSearchRadius, out back) >= 0f))
        {
            Vector3 was = b.position;
            b.position = back;
            f.transform.position = back;
            b.linearVelocity = Vector3.zero;
            HaveWaypoint(f) = false;
            ModLog.Verbose("Fish " + f.name + " @" + f.GetInstanceID() + " lay outside pump pool " + pool + " at " +
                           was.ToString("0.0") + " (spawned in it), put back into the water at " +
                           back.ToString("0.0"));
            result = 1;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("State.RescueInto", LogSeconds, $"State.RescueInto: returns {result} (f={f}, near={near})");
        }

        return result;
    }

    private static void Consider(SurfacePick pick, LiquidVolume v, float s, float y)
    {
        if (float.IsNaN(s))
        {
            // v does not count
        }
        else if (s >= y - SinkSlack)
        {
            // the fish is in this water: the lowest such surface wins
            if (s < pick.BestS)
            {
                pick.BestS = s;
                pick.Best = v;
            }
        }
        else if (s >= y - AboveSurface && s > pick.JumpS)
        {
            // the fish is a little above this surface (a jump)
            pick.JumpS = s;
            pick.Jump = v;
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolFish.Consider", LogSeconds,
                $"PoolFish.Consider: v={v}, s={s}, y={y}, best={pick.BestS}, jump={pick.JumpS}");
        }
    }

    /// The best pool so far: `Best` = the lowest surface the fish is in, `Jump` = the highest one just below it.
    private sealed class SurfacePick
    {
        internal LiquidVolume Best, Jump;
        internal float BestS = float.MaxValue, JumpS = float.MinValue;
    }
}
