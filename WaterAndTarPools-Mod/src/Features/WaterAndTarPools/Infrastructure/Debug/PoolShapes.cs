// PoolShapes.cs - Heights of the synthetic test pools (dtp ptest tank / shape / walls, steps 8 and 14), ...

using System;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Debug;

/// <summary>
///     Heights of the synthetic test pools (dtp ptest tank / shape / walls, steps 8 and 14), relative to the pool
///     origin, by offset (dx, dy) from the grid centre. Every shape is plain height (user spec W-4: an obstacle is not
///     a special wall). H = Top - Floor. closed square tank, ring 3 cells wide at Top, outside ground 0.5 m below the
///     floor. gap closed, with a notch 3 cells wide on the +x side down to Floor + 0.4 H: the liquid leaves there
///     before the tank is full. mixed closed ring whose four sides have different heights (Top, 0.85 H, 0.7 H, 0.5 H):
///     the lowest side (-y) is the rim. pillars the ring is a row of 2-cell pillars with 1-cell gaps down to the floor:
///     not a basin (only height decides, Q16). island no ring; open ground sloping down to +x, one 3x3 pillar 5 cells
///     downhill of the landing point: the liquid goes around it. inside closed, with a tall 3x3 obstacle (Top) at +4
///     and a submerged 5x5 step (Floor + 0.2) at -4 inside the tank.
/// </summary>
internal static class PoolShapes
{
    private const int Number22 = 2;
    private const int Number5 = 5;
    private const int Number4 = 4;

    private const double Number2 = 2d;
    private const int Number6 = 6;
    private const int Number3 = 3;

    internal static readonly string[] All = { "closed", "gap", "mixed", "pillars", "island", "inside" };

    internal static bool Known(string s)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapes.Known(s={s})");
        }

        return Array.IndexOf(All, s) >= 0;
    }

    internal static float Height(PoolTankTests.Tank t, int dx, int dy)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolShapes.Height", Number2, $"PoolShapes.Height(t={t}, dx={dx}, dy={dy})");
        }

        float outside = t.Floor - 0.5f;
        int ax = Mathf.Abs(dx), ay = Mathf.Abs(dy), cheb = Mathf.Max(ax, ay);
        bool inTank = cheb <= t.R, inRing = !inTank && cheb <= t.R + t.Ring;
        float? special = ShapeHeight(t, dx, dy, inTank, inRing);
        float height = special ?? (inTank ? t.Floor : RingOrOutside(inRing, t.Top, outside));
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolShapes.Height:done", Number2,
                $"PoolShapes.Height: returns {height} (shape={t.Shape}, special={special}, inTank={inTank})");
        }

        return height;
    }

    /// The height a shape sets for this cell, or null when the cell is plain tank / ring / outside ground.
    private static float? ShapeHeight(PoolTankTests.Tank t, int dx, int dy, bool inTank, bool inRing)
    {
        int ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
        float? height = null;
        switch (t.Shape)
        {
            case "gap":
                height = GapHeight(t, dx, ay, inRing);
                break;
            case "mixed":
                height = inRing ? MixedRingHeight(t, dx, dy) : (float?)null;
                break;
            case "pillars":
                height = inRing ? PillarHeight(t, dx, dy) : (float?)null;
                break;
            case "island":
                height = IslandHeight(t, dx, ay);
                break;
            case "inside":
                height = InsideHeight(t, dx, ay, inTank);
                break;
            default:
                break; // closed (and unknown names): plain tank
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolShapes.ShapeHeight", Number2,
                $"PoolShapes.ShapeHeight: returns {height} (shape={t.Shape}, dx={dx}, dy={dy}, ax={ax})");
        }

        return height;
    }

    private static float? GapHeight(PoolTankTests.Tank t, int dx, int ay, bool inRing)
    {
        const float gapFraction = 0.4f;
        float? gap = inRing && dx > t.R && ay <= 1 ? t.Floor + gapFraction * (t.Top - t.Floor) : (float?)null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolShapes.GapHeight", Number2, $"PoolShapes.GapHeight: returns {gap} (dx={dx}, ay={ay})");
        }

        return gap;
    }

    private static float IslandHeight(PoolTankTests.Tank t, int dx, int ay)
    {
        const float perCell = 0.02f; // 2 cm per cell down
        float island = dx >= Number4 && dx <= Number6 && ay <= 1 ? t.Top : t.Floor - perCell * dx;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolShapes.IslandHeight", Number2,
                $"PoolShapes.IslandHeight: returns {island} (dx={dx}, ay={ay})");
        }

        return island;
    }

    /// Closed ring whose four sides differ (Top, 0.85 H, 0.7 H, 0.5 H); a corner belongs to the lower of its sides.
    private static float MixedRingHeight(PoolTankTests.Tank t, int dx, int dy)
    {
        float H = t.Top - t.Floor;
        int ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
        float sx = dx > 0 ? t.Top : t.Floor + 0.85f * H, sy = dy > 0 ? t.Floor + 0.7f * H : t.Floor + 0.5f * H;
        float height = sy;
        if (ax > t.R)
        {
            height = ay > t.R ? Mathf.Min(sx, sy) : sx;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolShapes.MixedRingHeight", Number2,
                $"PoolShapes.MixedRingHeight: returns {height} (dx={dx}, dy={dy}, sx={sx}, sy={sy})");
        }

        return height;
    }

    /// Two cells of pillar, one cell of gap at floor height, along the side.
    private static float PillarHeight(PoolTankTests.Tank t, int dx, int dy)
    {
        int along = Mathf.Abs(dx) >= Mathf.Abs(dy) ? dy + 1000 : dx + 1000; // position along the side
        float height = along % Number3 == Number22 ? t.Floor : t.Top;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolShapes.PillarHeight", Number2,
                $"PoolShapes.PillarHeight: returns {height} (dx={dx}, dy={dy}, along={along})");
        }

        return height;
    }

    /// A tall 3x3 obstacle at +4 and a submerged 5x5 step (Floor + 0.2) at -4 inside the tank.
    private static float? InsideHeight(PoolTankTests.Tank t, int dx, int ay, bool inTank)
    {
        float? height = null;
        if (inTank && dx >= Number3 && dx <= Number5 && ay <= 1)
        {
            height = t.Top;
        }
        else if (inTank && dx >= -Number6 && dx <= -Number22 && ay <= Number22)
        {
            const float stepUp = 0.2f;
            height = t.Floor + stepUp;
        }
        else
        {
            // plain tank floor
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolShapes.InsideHeight", Number2,
                $"PoolShapes.InsideHeight: returns {height} (dx={dx}, ay={ay}, inTank={inTank})");
        }

        return height;
    }

    /// The level the liquid should stand at in the tank when it is full (relative to the pool origin), by construction.
    /// NaN = no basin.
    internal static float ExpectedRim(PoolTankTests.Tank t)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapes.ExpectedRim(t={t})");
        }

        float H = t.Top - t.Floor;
        switch (t.Shape)
        {
            case "gap":
            {
                float expectedRim = t.Floor + 0.4f * H;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolShapes.ExpectedRim: returns {expectedRim} (line 174)");
                }

                return expectedRim;
            }
            case "mixed":
            {
                float expectedRimResult = t.Floor + 0.5f * H;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolShapes.ExpectedRim: returns {expectedRimResult} (line 184)");
                }

                return expectedRimResult;
            }
            case "pillars":
            case "island":
            {
                const float expectedRimValue = float.NaN;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolShapes.ExpectedRim: returns {expectedRimValue} (line 195)");
                }

                return expectedRimValue;
            }
            default:
            {
                float expectedRim2 = t.Top;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolShapes.ExpectedRim: returns {expectedRim2} (line 205)");
                }

                return expectedRim2;
            }
        }
    }

    /// Capacity (m3) of the tank up to ExpectedRim, from the shape's heights; 0 when there is no basin.
    internal static float Capacity(PoolTankTests.Tank t, float cellArea)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapes.Capacity(t={t}, cellArea={cellArea})");
        }

        float rim = ExpectedRim(t);
        if (float.IsNaN(rim))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolShapes.Capacity: returns 0f (line 226) - inputs (t={t}, cellArea={cellArea})");
            }

            return 0f;
        }

        double sum = 0d;
        for (int dy = -t.R; dy <= t.R; dy++)
        {
            for (int dx = -t.R; dx <= t.R; dx++)
            {
                sum += Mathf.Max(0f, rim - Height(t, dx, dy));
            }
        }

        {
            float capacity = (float)sum * cellArea;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolShapes.Capacity: returns {capacity} (line 245)");
            }

            return capacity;
        }
    }

    /// Cells of the tall obstacle (island pillar / inside obstacle): no liquid may stand on them (W-4: it goes around
    /// them).
    internal static bool IsObstacle(PoolTankTests.Tank t, int dx, int dy)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapes.IsObstacle(t={t}, dx={dx}, dy={dy})");
        }

        int ay = Mathf.Abs(dy);
        if (t.Shape == "island")
        {
            bool isObstacle = dx >= 4 && dx <= 6 && ay <= 1;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolShapes.IsObstacle: returns {isObstacle} (line 267)");
            }

            return isObstacle;
        }

        if (t.Shape == "inside")
        {
            bool isObstacleResult = dx >= 3 && dx <= 5 && ay <= 1;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolShapes.IsObstacle: returns {isObstacleResult} (line 278)");
            }

            return isObstacleResult;
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolShapes.IsObstacle: returns false (line 287) - inputs (t={t}, dx={dx}, dy={dy})");
            }

            return false;
        }
    }

    private static float RingOrOutside(bool inRing, float top, float outside)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapes.RingOrOutside(inRing={inRing}, top={top}, outside={outside})");
        }

        var ringOrOutside = inRing ? top : outside;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapes.RingOrOutside: returns {ringOrOutside}");
        }

        return ringOrOutside;
    }
}
