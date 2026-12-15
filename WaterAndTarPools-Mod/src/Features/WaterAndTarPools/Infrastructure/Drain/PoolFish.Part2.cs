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
            ModLog.Every("State.FindWater", Number2,
                $"State.FindWater(p={p}, surfaceHint={surfaceHint}, radius={radius})");
        }

        at = p;
        for (float r = Number0p5; r <= radius + RadiusSlack; r += 0.5f)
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
        bool switchedOff = ModSettings.PoolFishStayIn == null || !ModSettings.PoolFishStayIn.Value ||
                           !ModSettings.PoolsOn;
        if (switchedOff || WaterVol(f) != null || !f.IsOutOfWater())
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
        bool notMine = nv == null || !nv.IsValid() || !nv.IsOwner();
        if (notMine || b == null || Time.time < st.NextTry)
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
}
