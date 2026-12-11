using DrainTarPit;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Drain;
using WaterAndTarPools.Signs;
using WaterAndTarPools.Ui;
using WaterAndTarPools.Visuals;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Debug;

/// <summary>
/// Heights of the synthetic test pools (dtp ptest tank / shape / walls, steps 8 and 14), relative to the pool origin, by offset (dx, dy)
/// from the grid centre. Every shape is plain height (user spec W-4: an obstacle is not a special wall). H = Top - Floor.
///   closed   square tank, ring 3 cells wide at Top, outside ground 0.5 m below the floor.
///   gap      closed, with a notch 3 cells wide on the +x side down to Floor + 0.4 H: the liquid leaves there before the tank is full.
///   mixed    closed ring whose four sides have different heights (Top, 0.85 H, 0.7 H, 0.5 H): the lowest side (-y) is the rim.
///   pillars  the ring is a row of 2-cell pillars with 1-cell gaps down to the floor: not a basin (only height decides, Q16).
///   island   no ring; open ground sloping down to +x, one 3x3 pillar 5 cells downhill of the landing point: the liquid goes around it.
///   inside   closed, with a tall 3x3 obstacle (Top) at +4 and a submerged 5x5 step (Floor + 0.2) at -4 inside the tank.
/// </summary>
internal static class PoolShapes
{
    internal static readonly string[] All = { "closed", "gap", "mixed", "pillars", "island", "inside" };

    internal static bool Known(string s) { return System.Array.IndexOf(All, s) >= 0; }

    internal static float Height(PoolTankTests.Tank t, int dx, int dy)
    {
        if (RuleLog.IsOn()) ModLog.Every("PoolShapes.Height", 2d, $"PoolShapes.Height(t={t}, dx={dx}, dy={dy})");
        float H = t.Top - t.Floor, outside = t.Floor - 0.5f;
        int ax = Mathf.Abs(dx), ay = Mathf.Abs(dy), cheb = Mathf.Max(ax, ay);
        bool inTank = cheb <= t.R, inRing = !inTank && cheb <= t.R + t.Ring;
        switch (t.Shape)
        {
            case "gap":
                if (inRing && dx > t.R && ay <= 1) { var heightResult = t.Floor + 0.4f * H; if (RuleLog.IsOn()) ModLog.Every("PoolShapes.Height:38", 2d, $"PoolShapes.Height: returns {heightResult} (line 38)"); return heightResult; }
                break;
            case "mixed":
                if (inRing)
                {
                    // which side: the larger offset decides; a corner belongs to the lower of its two sides
                    float sx = dx > 0 ? t.Top : t.Floor + 0.85f * H, sy = dy > 0 ? t.Floor + 0.7f * H : t.Floor + 0.5f * H;
                    if (ax > t.R && ay > t.R) { var heightValue = Mathf.Min(sx, sy); if (RuleLog.IsOn()) ModLog.Every("PoolShapes.Height:45", 2d, $"PoolShapes.Height: returns {heightValue} (line 45)"); return heightValue; }
                    { var height2 = ax > t.R ? sx : sy; if (RuleLog.IsOn()) ModLog.Every("PoolShapes.Height:46", 2d, $"PoolShapes.Height: returns {height2} (line 46)"); return height2; }
                }
                break;
            case "pillars":
                if (inRing)
                {
                    int along = ax >= ay ? dy + 1000 : dx + 1000;      // position along the side
                    { var height3 = along % 3 == 2 ? t.Floor : t.Top; if (RuleLog.IsOn()) ModLog.Every("PoolShapes.Height:53", 2d, $"PoolShapes.Height: returns {height3} (line 53)"); return height3; }          // two cells of pillar, one cell of gap at floor height
                }
                break;
            case "island":
                if (dx >= 4 && dx <= 6 && ay <= 1) { var height4 = t.Top; if (RuleLog.IsOn()) ModLog.Every("PoolShapes.Height:57", 2d, $"PoolShapes.Height: returns {height4} (line 57)"); return height4; }
                { var height5 = t.Floor - 0.02f * dx; if (RuleLog.IsOn()) ModLog.Every("PoolShapes.Height:58", 2d, $"PoolShapes.Height: returns {height5} (line 58)"); return height5; }                            // 2 cm per cell downhill to +x
            case "inside":
                if (inTank && dx >= 3 && dx <= 5 && ay <= 1) { var height6 = t.Top; if (RuleLog.IsOn()) ModLog.Every("PoolShapes.Height:60", 2d, $"PoolShapes.Height: returns {height6} (line 60)"); return height6; }
                if (inTank && dx >= -6 && dx <= -2 && ay <= 2) { var height7 = t.Floor + 0.2f; if (RuleLog.IsOn()) ModLog.Every("PoolShapes.Height:61", 2d, $"PoolShapes.Height: returns {height7} (line 61)"); return height7; }
                break;
        }
        { var height8 = inTank ? t.Floor : inRing ? t.Top : outside; if (RuleLog.IsOn()) ModLog.Every("PoolShapes.Height:64", 2d, $"PoolShapes.Height: returns {height8} (line 64)"); return height8; }
    }

    /// The level the liquid should stand at in the tank when it is full (relative to the pool origin), by construction. NaN = no basin.
    internal static float ExpectedRim(PoolTankTests.Tank t)
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"PoolShapes.ExpectedRim(t={t})");
        float H = t.Top - t.Floor;
        switch (t.Shape)
        {
            case "gap": { var expectedRim = t.Floor + 0.4f * H; if (RuleLog.IsOn()) ModLog.Verbose($"PoolShapes.ExpectedRim: returns {expectedRim} (line 74)"); return expectedRim; }
            case "mixed": { var expectedRimResult = t.Floor + 0.5f * H; if (RuleLog.IsOn()) ModLog.Verbose($"PoolShapes.ExpectedRim: returns {expectedRimResult} (line 75)"); return expectedRimResult; }
            case "pillars": case "island": { var expectedRimValue = float.NaN; if (RuleLog.IsOn()) ModLog.Verbose($"PoolShapes.ExpectedRim: returns {expectedRimValue} (line 76)"); return expectedRimValue; }
            default: { var expectedRim2 = t.Top; if (RuleLog.IsOn()) ModLog.Verbose($"PoolShapes.ExpectedRim: returns {expectedRim2} (line 77)"); return expectedRim2; }
        }
    }

    /// Capacity (m3) of the tank up to ExpectedRim, from the shape's heights; 0 when there is no basin.
    internal static float Capacity(PoolTankTests.Tank t, float cellArea)
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"PoolShapes.Capacity(t={t}, cellArea={cellArea})");
        float rim = ExpectedRim(t);
        if (float.IsNaN(rim)) { if (RuleLog.IsOn()) ModLog.Verbose($"PoolShapes.Capacity: returns 0f (line 86) - inputs (t={t}, cellArea={cellArea})"); return 0f; }
        double sum = 0d;
        for (int dy = -t.R; dy <= t.R; dy++)
            for (int dx = -t.R; dx <= t.R; dx++) sum += Mathf.Max(0f, rim - Height(t, dx, dy));
        { var capacity = (float)sum * cellArea; if (RuleLog.IsOn()) ModLog.Verbose($"PoolShapes.Capacity: returns {capacity} (line 90)"); return capacity; }
    }

    /// Cells of the tall obstacle (island pillar / inside obstacle): no liquid may stand on them (W-4: it goes around them).
    internal static bool IsObstacle(PoolTankTests.Tank t, int dx, int dy)
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"PoolShapes.IsObstacle(t={t}, dx={dx}, dy={dy})");
        int ay = Mathf.Abs(dy);
        if (t.Shape == "island") { var isObstacle = dx >= 4 && dx <= 6 && ay <= 1; if (RuleLog.IsOn()) ModLog.Verbose($"PoolShapes.IsObstacle: returns {isObstacle} (line 98)"); return isObstacle; }
        if (t.Shape == "inside") { var isObstacleResult = dx >= 3 && dx <= 5 && ay <= 1; if (RuleLog.IsOn()) ModLog.Verbose($"PoolShapes.IsObstacle: returns {isObstacleResult} (line 99)"); return isObstacleResult; }
        { if (RuleLog.IsOn()) ModLog.Verbose($"PoolShapes.IsObstacle: returns false (line 100) - inputs (t={t}, dx={dx}, dy={dy})"); return false; }
    }
}
