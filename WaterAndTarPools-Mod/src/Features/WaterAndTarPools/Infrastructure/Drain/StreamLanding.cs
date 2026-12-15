// StreamLanding.cs - where the pumped stream lands and where the pool rim is (split out of TarPool, class coupling)

using DrainTarPit.Building;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// Follows the stream from the nozzle to the ground and finds the rim height around a landing point.
internal static class StreamLanding
{
    private const float MinGroundNormalY = 0.3f;
    private const int MaxSteps = 250;
    private const float MinSegmentLength = 1e-4f;
    private const int RimSamples = 8;
    private const float RimSampleRadius = 2.5f;
    private const double LogSeconds = 2d;
    private static readonly RaycastHit[] LandHits = new RaycastHit[16];

    /// Distance to the nearest walkable ground (not a piece, not a character, not a wall) along a segment.
    private static float NearestGround(Vector3 from, Vector3 dir, float len, out Vector3 point)
    {
        int cnt = Physics.RaycastNonAlloc(from, dir, LandHits, len, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        point = Vector3.zero;
        for (int k = 0; k < cnt; k++)
        {
            RaycastHit h = LandHits[k];
            if (h.collider == null || h.distance >= best || h.normal.y < MinGroundNormalY)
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
            ModLog.Verbose($"StreamLanding.NearestGround: returns {best} at {point} (hits={cnt}, len={len})");
        }

        return best;
    }

    // ReSharper disable Unity.PerformanceAnalysis
    /// Follows the stream from the nozzle (exit speed NozzlePressure along dir, gravity) until it hits ground. `time` =
    /// flight time.
    internal static Vector3 Landing(Vector3 pos, Vector3 dir, out float time)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"StreamLanding.Landing(pos={pos}, dir={dir})");
        }

        Vector3 v = dir.normalized * Mathf.Max(0.5f, DrainTarPit.ModSettings.NozzlePressure.Value),
            p = pos,
            g = new(0f, -9.81f, 0f);
        const float dt = 0.02f;
        time = 0f;
        for (int i = 0; i < MaxSteps; i++)
        {
            Vector3 np = p + v * dt + g * (0.5f * dt * dt);
            Vector3 seg = np - p;
            float len = seg.magnitude;
            Vector3 hp = p;
            float best = len > MinSegmentLength ? NearestGround(p, seg / len, len, out hp) : float.MaxValue;
            if (best < float.MaxValue)
            {
                time += dt * (best / len);
                Vector3 landingResult = hp;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"StreamLanding.Landing: returns {landingResult} (line 595)");
                }

                return landingResult;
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
                ModLog.Verbose($"StreamLanding.Landing: returns {landingValue} (line 617)");
            }

            return landingValue;
        }
    }

    // highest ground around the landing point = the rim; the pool's origin sits there so its rays (MaxDepth up, 2 x
    // MaxDepth down) see the hole
    internal static float RimHeight(Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("StreamLanding.RimHeight", LogSeconds, $"StreamLanding.RimHeight(p={p})");
        }

        if (ZoneSystem.instance == null)
        {
            float rimHeight = p.y;
            if (RuleLog.IsOn())
            {
                ModLog.Every("StreamLanding.RimHeight:638", LogSeconds,
                    $"StreamLanding.RimHeight: returns {rimHeight} (line 638)");
            }

            return rimHeight;
        }

        float top = ZoneSystem.instance.GetGroundHeight(p);
        for (int i = 0; i < RimSamples; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            top = Mathf.Max(top,
                ZoneSystem.instance.GetGroundHeight(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * RimSampleRadius));
        }

        {
            float rimHeightResult = top + 0.2f;
            if (RuleLog.IsOn())
            {
                ModLog.Every("StreamLanding.RimHeight:656", LogSeconds,
                    $"StreamLanding.RimHeight: returns {rimHeightResult} (line 656)");
            }

            return rimHeightResult;
        }
    }
}
