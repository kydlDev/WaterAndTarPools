using DrainTarPit;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Signs;
using WaterAndTarPools.Ui;
using WaterAndTarPools.Visuals;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>
/// Where runoff (liquid that reached the border of a pool's grid) may still go on into the next pool (TarPool.Continue). User, 2026-10-20 (D-029):
/// overflow runs down to the low point and collects there, but only within MaxRunoffDistance of where the stroke was poured; further on it vanishes
/// at the ground. It never flows back towards where it was poured (two pools on a slope used to hand it back and forth until the hop limit, T-21),
/// and reaching the sea or a river (ground under the world's water level) ends it there.
/// </summary>
internal static class RunoffRules
{
    public const float MaxRunoffDistance = RunoffMath.MaxRunoffDistance;   // m, horizontal, from the landing point of the player's stroke

    static readonly System.Reflection.FieldInfo FWaterLevel = HarmonyLib.AccessTools.Field(typeof(ZoneSystem), "m_waterLevel");

    static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }

    static float SeaLevel()
    {
        if (RuleLog.IsOn()) ModLog.Every("RunoffRules.SeaLevel", 2d, $"RunoffRules.SeaLevel: world ready={(ZoneSystem.instance != null)}");
        var o = FWaterLevel != null && ZoneSystem.instance != null ? FWaterLevel.GetValue(ZoneSystem.instance) : null;
        { var returnedAt30 = o is float f ? f : 30f; if (RuleLog.IsOn()) ModLog.Every("RunoffRules.SeaLevel:30", 2d, $"RunoffRules.SeaLevel: returns {returnedAt30} (line 30)"); return returnedAt30; }
    }

    /// `into` = where the runoff would land in the next pool, `origin` = where the stroke was poured, `prevAt` = where it landed in the pool it leaves.
    internal static bool Allowed(Vector3 into, Vector3 origin, Vector3 prevAt, out string why)
    {
        if (RuleLog.IsOn()) ModLog.Every("RunoffRules.Allowed", 2d, $"RunoffRules.Allowed(into={into}, origin={origin}, prevAt={prevAt})");
        return RunoffMath.Decide(Flat(into - origin), Flat(prevAt - origin),
            () => ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(into) < SeaLevel(), out why);
    }
}
