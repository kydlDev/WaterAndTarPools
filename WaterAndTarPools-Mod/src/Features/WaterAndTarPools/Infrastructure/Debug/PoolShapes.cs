// PoolShapes.cs - Heights of the synthetic test pools (dtp ptest tank / shape / walls, steps 8 and 14), ...

using System;
using System.Diagnostics.CodeAnalysis;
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
[SuppressMessage("Major Code Smell",
    "S134:Control flow statements \"if\", \"for\", \"while\", \"switch\" and \"try\" should not be nested too deeply",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S3353:Unchanged local variables should be \"const\"",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S2197:Modulus results should not be checked for direct equality",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S131:\"switch/Select\" statements should have \"default/Case Else\" clauses",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1151:\"switch case\" clauses should not have too many lines of code",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S109",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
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

        float H = t.Top - t.Floor, outside = t.Floor - 0.5f;
        int ax = Mathf.Abs(dx), ay = Mathf.Abs(dy), cheb = Mathf.Max(ax, ay);
        bool inTank = cheb <= t.R, inRing = !inTank && cheb <= t.R + t.Ring;
        switch (t.Shape)
        {
            case "gap":
                if (inRing && dx > t.R && ay <= 1)
                {
                    float heightResult = t.Floor + 0.4f * H;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("PoolShapes.Height:38", Number2,
                            $"PoolShapes.Height: returns {heightResult} (line 48)");
                    }

                    return heightResult;
                }

                break;
            case "mixed":
                if (inRing)
                {
                    // which side: the larger offset decides; a corner belongs to the lower of its two sides
                    float sx = dx > 0 ? t.Top : t.Floor + 0.85f * H,
                        sy = dy > 0 ? t.Floor + 0.7f * H : t.Floor + 0.5f * H;
                    if (ax > t.R && ay > t.R)
                    {
                        float heightValue = Mathf.Min(sx, sy);
                        if (RuleLog.IsOn())
                        {
                            ModLog.Every("PoolShapes.Height:45", Number2,
                                $"PoolShapes.Height: returns {heightValue} (line 67)");
                        }

                        return heightValue;
                    }

                    {
                        float height2 = ax > t.R ? sx : sy;
                        if (RuleLog.IsOn())
                        {
                            ModLog.Every("PoolShapes.Height:77", Number2,
                                $"PoolShapes.Height: returns {height2} (line 77)");
                        }

                        return height2;
                    }
                }

                break;
            case "pillars":
                if (inRing)
                {
                    int along = ax >= ay ? dy + 1000 : dx + 1000; // position along the side
                    {
                        float height3 = along % 3 == 2 ? t.Floor : t.Top;
                        if (RuleLog.IsOn())
                        {
                            ModLog.Every("PoolShapes.Height:93", Number2,
                                $"PoolShapes.Height: returns {height3} (line 93)");
                        }

                        return height3;
                    } // two cells of pillar, one cell of gap at floor height
                }

                break;
            case "island":
                if (dx >= Number4 && dx <= Number6 && ay <= 1)
                {
                    float height4 = t.Top;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("PoolShapes.Height:107", Number2,
                            $"PoolShapes.Height: returns {height4} (line 107)");
                    }

                    return height4;
                }

                float height5 = t.Floor - 0.02f * dx; // 2 cm per cell downhill to +x
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PoolShapes.Height:116", Number2, $"PoolShapes.Height: returns {height5} (line 116)");
                }

                return height5;
            case "inside":
                if (inTank && dx >= Number3 && dx <= Number5 && ay <= 1)
                {
                    float height6 = t.Top;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("PoolShapes.Height:126", Number2,
                            $"PoolShapes.Height: returns {height6} (line 126)");
                    }

                    return height6;
                }

                if (inTank && dx >= -Number6 && dx <= -Number22 && ay <= 2)
                {
                    float height7 = t.Floor + 0.2f;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("PoolShapes.Height:137", Number2,
                            $"PoolShapes.Height: returns {height7} (line 137)");
                    }

                    return height7;
                }

                break;
        }

        {
            float height8 = inTank ? t.Floor : inRing ? t.Top : outside;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolShapes.Height:150", Number2, $"PoolShapes.Height: returns {height8} (line 150)");
            }

            return height8;
        }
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
                float expectedRimValue = float.NaN;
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
}
