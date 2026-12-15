// TarPool.Part2.cs - more members of TarPool (class split: no class over 500 lines)

using System;
using System.Collections;
using System.Globalization;
using System.Reflection;
using DrainTarPit.Building;
using DrainTarPit.Drain;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using Object = UnityEngine.Object;

namespace WaterAndTarPools.Drain;

internal static partial class TarPool
{
    private static void Set(object o, string field, object value)
    {
        FieldInfo f = AccessTools.Field(o.GetType(), field);
        if (f == null)
        {
            ModLog.Warn("TarPool: LiquidVolume has no field " + field);
            return;
        }

        f.SetValue(o, Convert.ChangeType(value, f.FieldType));
    }

    private static bool IsTarVolumeCandidate(GameObject p)
    {
        LiquidVolume lv = p.GetComponentInChildren<LiquidVolume>(true);
        bool tar = lv != null && lv.m_liquidType == LiquidType.Tar;
        bool hasView = p.GetComponent<ZNetView>() != null;
        bool ours = p.name.StartsWith("DTP_TarPool") || p.name.StartsWith("DTP_WaterPool"); // a second ZNetScene.Awake
        bool candidate = tar && hasView && !ours;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.IsTarVolumeCandidate: returns {candidate} (prefab {p.name}, " +
                           $"tar={tar}, view={hasView}, ours={ours})");
        }

        return candidate;
    }

    // a game prefab with a ZNetView on its root and a tar LiquidVolume (on the root or below it), so cloning it gives
    // just the liquid, not a whole location. The vanilla pit prefab 'TarLiquid' wins.
    private static GameObject FindVanillaTarVolume(ZNetScene scene)
    {
        GameObject best = null;
        foreach (GameObject p in scene.m_prefabs)
        {
            if (p == null)
            {
                continue;
            }

            if (!IsTarVolumeCandidate(p))
            {
                continue;
            }

            ModLog.Verbose("TarPool: tar volume prefab candidate '" + p.name + "'");
            if (p.name == VanillaPitName)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPool.FindVanillaTarVolume:520", Number2,
                        $"TarPool.FindVanillaTarVolume: returns {p} (line 520) - inputs (scene={scene})");
                }

                return p;
            }

            if (best == null)
            {
                best = p;
            }
        }

        {
            GameObject findVanillaTarVolume = best;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPool.FindVanillaTarVolume: returns {findVanillaTarVolume} (line 533)");
            }

            return findVanillaTarVolume;
        }
    }

    /// Distance to the nearest walkable ground (not a piece, not a character, not a wall) along a segment.
    private static float NearestGround(Vector3 from, Vector3 dir, float len, out Vector3 point)
    {
        int cnt = Physics.RaycastNonAlloc(from, dir, LandHits, len, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        point = Vector3.zero;
        for (int k = 0; k < cnt; k++)
        {
            RaycastHit h = LandHits[k];
            if (h.collider == null || h.distance >= best || h.normal.y < Number0p3)
            {
                continue;
            }

            if (h.collider.GetComponentInParent<DtpPiece>() != null ||
                h.collider.GetComponentInParent<Character>() != null)
            {
                continue;
            }

            best = h.distance;
            point = h.point;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.NearestGround: returns {best} at {point} (hits={cnt}, len={len})");
        }

        return best;
    }

    // ReSharper disable Unity.PerformanceAnalysis
    /// Follows the stream from the nozzle (exit speed NozzlePressure along dir, gravity) until it hits ground. `time` =
    /// flight time.
    private static Vector3 Landing(Vector3 pos, Vector3 dir, out float time)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.Landing(pos={pos}, dir={dir})");
        }

        Vector3 v = dir.normalized * Mathf.Max(0.5f, DrainTarPit.ModSettings.NozzlePressure.Value),
            p = pos,
            g = new(0f, -9.81f, 0f);
        const float dt = 0.02f;
        time = 0f;
        for (int i = 0; i < Number250; i++)
        {
            Vector3 np = p + v * dt + g * (0.5f * dt * dt);
            Vector3 seg = np - p;
            float len = seg.magnitude;
            if (len > Epsilon0p0001)
            {
                Vector3 hp = Vector3.zero;
                float best = NearestGround(p, seg / len, len, out hp);
                if (best < float.MaxValue)
                {
                    time += dt * (best / len);
                    {
                        Vector3 landingResult = hp;
                        if (RuleLog.IsOn())
                        {
                            ModLog.Verbose($"TarPool.Landing: returns {landingResult} (line 595)");
                        }

                        return landingResult;
                    }
                }
            }

            v += g * dt;
            p = np;
            time += dt;
        }

        if (ZoneSystem.instance != null)
        {
            p.y = ZoneSystem.instance.GetGroundHeight(p);
        }

        {
            Vector3 landingValue = p;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPool.Landing: returns {landingValue} (line 617)");
            }

            return landingValue;
        }
    }

    // highest ground around the landing point = the rim; the pool's origin sits there so its rays (MaxDepth up, 2 x
    // MaxDepth down) see the hole
    private static float RimHeight(Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPool.RimHeight", Number2, $"TarPool.RimHeight(p={p})");
        }

        if (ZoneSystem.instance == null)
        {
            float rimHeight = p.y;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPool.RimHeight:638", Number2, $"TarPool.RimHeight: returns {rimHeight} (line 638)");
            }

            return rimHeight;
        }

        float top = ZoneSystem.instance.GetGroundHeight(p);
        for (int i = 0; i < Number8; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            top = Mathf.Max(top,
                ZoneSystem.instance.GetGroundHeight(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Number2p5));
        }

        {
            float rimHeightResult = top + 0.2f;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPool.RimHeight:656", Number2,
                    $"TarPool.RimHeight: returns {rimHeightResult} (line 656)");
            }

            return rimHeightResult;
        }
    }

    // --- deposit
    // ------------------------------------------------------------------------------------------------------
    /// Called on the pumping client with the volume that really left the source. The liquid arrives when the stream
    /// lands.
    internal static void DepositAtNozzle(Vector3 at, Vector3 dir, float volume, PumpLiquid liquid = PumpLiquid.Tar)
    {
        if (volume <= 0f || Plugin.Instance == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"TarPool.DepositAtNozzle: returns (line 674) - inputs (at={at}, dir={dir}, volume={volume}, " +
                    $"liquid={liquid})");
            }

            return;
        }

        try
        {
            float flight;
            Vector3 land = Landing(at, dir, out flight);
            Plugin.Instance.RunCoroutine(DepositAfter(flight, land, volume, liquid));
        }
        catch (Exception e)
        {
            ModLog.Warn("TarPool deposit failed: " + e.Message);
        }
    }

    private static IEnumerator DepositAfter(float delay, Vector3 land, float volume, PumpLiquid liquid)
    {
        yield return new WaitForSeconds(Mathf.Clamp(delay, 0f, Number3));
        try
        {
            if (liquid == PumpLiquid.Water)
            {
                float depth, surface;
                if (Liquids.WaterDepthAt(land, out depth, out surface))
                {
                    yield break; // lands in the sea / a lake: it just joins it
                }
            }

            LiquidVolume target = FindVolume(land, liquid);
            bool made = target == null;
            if (made)
            {
                target = Spawn(land, liquid);
            }

            if (target == null)
            {
                yield break;
            }

            ModLog.Verbose("TarPool: deposit " + volume.ToString("0.000", CultureInfo.InvariantCulture) + " m3 at " +
                           land.ToString("0.00") +
                           " into " + TarPoolDiagnostics.DescribeVolume(target) +
                           (made ? " (new pool)" : " (existing pool)"));
            TarPitDeposit.RequestDeposit(target, land, volume);
        }
        catch (Exception e)
        {
            ModLog.Warn("TarPool deposit failed: " + e.Message);
        }
    }

    internal static LiquidVolume FindVolume(Vector3 p, PumpLiquid liquid)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPool.FindVolume", Number2, $"TarPool.FindVolume(p={p}, liquid={liquid})");
        }

        return PoolTarget.Find(p, liquid);
    }

    internal static LiquidVolume Spawn(Vector3 land, PumpLiquid liquid)
    {
        GameObject prefab = Get(liquid);
        if (prefab == null || ZNetScene.instance == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPool.Spawn:368", Number2,
                    $"TarPool.Spawn: returns null (line 745) - inputs (land={land}, liquid={liquid})");
            }

            return null;
        }

        var pos = new Vector3(land.x, RimHeight(land), land.z);
        GameObject go = Object.Instantiate(prefab, pos, Quaternion.identity);
        LiquidVolume lv = go.GetComponentInChildren<LiquidVolume>(true);
        if (lv == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPool.Spawn:372", Number2,
                    $"TarPool.Spawn: returns null (line 759) - inputs (land={land}, liquid={liquid})");
            }

            return null;
        }

        TarPits.MarkPool(lv);
        ModLog.Verbose("TarPool: new " + liquid + " pool at " + pos.ToString("0.0"));
        return lv;
    }

    // --- runoff into the next pool
    // --------------------------------------------------------------------------------------
    /// Runs on the owner of `from`. The liquid reached the edge of from's grid and the ground goes on downhill there (a
    /// long moat, a ditch, a slope): the rest `volume` (m3) is poured into the pool beyond the edge, which is made if
    /// it does not exist yet. `hop` counts the pools in a row, so a stroke can never spread over the whole map. Returns
    /// true when the liquid was handed to the next pool (counted as 'nextPool' in the stroke accounting), false when it
    /// was discarded. `origin` = where the player's stroke landed, `prevAt` = where it landed in `from`. User
    /// (2026-10-20, D-029): overflow runs down to the low point and collects there, but only within MaxRunoffDistance
    /// of the pool it came from; it never flows back towards it (two pools on a slope used to hand it back and forth
    /// until the hop limit); reaching the sea / a river (ground under the water level) ends it there. false = the rest
    /// vanishes at the ground (booked as edgeDiscarded).
    internal static bool Continue(LiquidVolume from, Vector3 edge, float volume, int hop, Vector3 origin,
        Vector3 prevAt)
    {
        bool tooSmall = from == null || volume < Number0p05 || hop > MaxRunoffHops;
        if (tooSmall || ZNetScene.instance == null || !ModSettings.PoolRunoff.Value)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPool.Continue:405", Number2,
                    $"TarPool.Continue: returns false (line 789) - inputs (from={from}, edge={edge}, " +
                    $"volume={volume}, hop={hop}, origin={origin}, prevAt={prevAt})");
            }

            return false;
        }

        try
        {
            PumpLiquid liquid = TarPits.LiquidOf(from);
            Vector3 o = from.transform.position;
            var dir = new Vector3(edge.x - o.x, 0f, edge.z - o.z);
            if (dir.sqrMagnitude < Number0p01)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPool.Continue:411", Number2,
                        $"TarPool.Continue: returns false (line 806) - inputs (from={from}, edge={edge}, " +
                        $"volume={volume}, hop={hop}, origin={origin}, prevAt={prevAt})");
                }

                return false;
            }

            dir.Normalize();
            Vector3 into = edge + dir * 1.5f; // lands just beyond the edge
            string why;
            if (!RunoffRules.Allowed(into, origin, prevAt, out why))
            {
                ModLog.Verbose("TarPool: runoff " + why);
                return false;
            }

            LiquidVolume target = FindVolume(into, liquid);
            if (target == null)
            {
                GameObject prefab = Get(liquid);
                LiquidVolume plv = prefab != null ? prefab.GetComponentInChildren<LiquidVolume>(true) : null;
                if (plv == null)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("TarPool.Continue:421", Number2,
                            $"TarPool.Continue: returns false (line 832) - inputs (from={from}, edge={edge}, " +
                            $"volume={volume}, hop={hop}, origin={origin}, prevAt={prevAt})");
                    }

                    return false;
                }

                float half = plv.m_width * plv.m_scale * 0.5f;
                target = Spawn(edge + dir * Mathf.Max(Number3, half - Number4),
                    liquid); // the new grid covers the edge point with 4 m to spare
                RunoffCleanup.MarkRunoff(target); // removed again if it keeps (almost) nothing
            }

            if (target == null || target == from)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPool.Continue:426", Number2,
                        $"TarPool.Continue: returns false (line 850) - inputs (from={from}, edge={edge}, " +
                        $"volume={volume}, hop={hop}, origin={origin}, prevAt={prevAt})");
                }

                return false;
            }

            ModLog.Verbose("TarPool: " + volume.ToString("0.00", CultureInfo.InvariantCulture) + " m3 continues from " +
                           TarPoolDiagnostics.DescribeVolume(from) +
                           " into next pool " + TarPoolDiagnostics.DescribeVolume(target) + " (hop " + hop + ")");
            TarPitDeposit.RequestDeposit(target, into, volume, hop, origin);
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPool.Continue:430", Number2,
                        $"TarPool.Continue: returns true (line 865) - inputs (from={from}, edge={edge}, " +
                        $"volume={volume}, hop={hop}, origin={origin}, prevAt={prevAt})");
                }

                return true;
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("TarPool runoff failed: " + e.Message);
            return false;
        }
    }
}
