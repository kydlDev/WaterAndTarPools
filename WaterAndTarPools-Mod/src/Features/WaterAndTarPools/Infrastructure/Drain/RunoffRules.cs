// RunoffRules.cs - Where runoff (liquid that reached the border of a pool's grid) may still go on into ...

using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Where runoff (liquid that reached the border of a pool's grid) may still go on into the next pool
///     (TarPool.Continue). User, 2026-10-20 (D-029): overflow runs down to the low point and collects there, but only
///     within MaxRunoffDistance of where the stroke was poured; further on it vanishes at the ground. It never flows
///     back towards where it was poured (two pools on a slope used to hand it back and forth until the hop limit,
///     T-21), and reaching the sea or a river (ground under the world's water level) ends it there.
/// </summary>
internal static class RunoffRules
{
    private const double LogSeconds = 2d;

    internal const float
        MaxRunoffDistance =
            RunoffMath.MaxRunoffDistance; // m, horizontal, from the landing point of the player's stroke

    private static readonly FieldInfo FWaterLevel = AccessTools.Field(typeof(ZoneSystem), "m_waterLevel");

    private static float Flat(Vector3 v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RunoffRules.Flat", LogSeconds, $"RunoffRules.Flat(v={v})");
        }

        return new Vector2(v.x, v.z).magnitude;
    }

    private static float SeaLevel()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RunoffRules.SeaLevel", LogSeconds,
                $"RunoffRules.SeaLevel: world ready={ZoneSystem.instance != null}");
        }

        object o = FWaterLevel != null && ZoneSystem.instance != null
            ? FWaterLevel.GetValue(ZoneSystem.instance)
            : null;
        {
            float seaLevel = o is float f ? f : 30f;
            if (RuleLog.IsOn())
            {
                ModLog.Every("RunoffRules.SeaLevel:45", LogSeconds, $"RunoffRules.SeaLevel: returns {seaLevel} (line " +
                                                                    $"45)");
            }

            return seaLevel;
        }
    }

    /// `into` = where the runoff would land in the next pool, `origin` = where the stroke was poured, `prevAt` = where
    /// it landed in the pool it leaves.
    internal static bool Allowed(Vector3 into, Vector3 origin, Vector3 prevAt, out string why)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RunoffRules.Allowed", LogSeconds,
                $"RunoffRules.Allowed(into={into}, origin={origin}, prevAt={prevAt})");
        }

        return RunoffMath.Decide(Flat(into - origin), Flat(prevAt - origin),
            () => ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(into) < SeaLevel(), out why);
    }
}
