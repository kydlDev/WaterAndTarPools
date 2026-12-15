// TankGrid.cs - the height rules of the synthetic test tanks, one named method per shape (no nested ternaries in tests)

using System;

namespace WaterAndTarPools.Tests.Unit;

/// <summary>
///     Height rules of the synthetic tanks used by HeightFieldTests and HeightFieldPathTests. Every shape is a named
///     method so the test lambdas stay one line.
/// </summary>
internal static class TankGrid
{
    private const int RingWidth = 3;
    private const float OutsideDrop = -0.5f;
    private const int InnerLipRadius = 12;
    private const int MoatInner = 12;
    private const int MoatOuter = 14;
    private const int PillarPeriod = 3;
    private const int PillarGapPhase = 2;
    private const int RingStart = 8;

    /// Floor 0 inside the radius, the ring `top` high for 3 cells, 0.5 m lower outside.
    internal static float Height(int cheb, int radius, float top)
    {
        if (cheb <= radius)
        {
            return 0f;
        }

        return cheb <= radius + RingWidth ? top : OutsideDrop;
    }

    /// A flat floor split by a 3 cm lip at dx = 0; the right half is 1 cm lower.
    internal static float? InnerLip(int dx, int dy)
    {
        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) > InnerLipRadius)
        {
            return null;
        }

        if (dx == 0)
        {
            return 0.03f;
        }

        return dx > 0 ? -0.01f : 0f;
    }

    /// A moat 1 m deep between the cells 12 and 14, the ground beyond it 0.2 m below the ring.
    internal static float? Moat(int cheb)
    {
        if (cheb >= MoatInner && cheb <= MoatOuter)
        {
            return -1f;
        }

        return cheb > MoatOuter ? -0.2f : null;
    }

    /// The rim height of a ring whose four sides differ: the corners take the lower of the two sides.
    internal static float MixedRing(int ax, int ay, float sx, float sy)
    {
        if (ax > RingStart && ay > RingStart)
        {
            return Math.Min(sx, sy);
        }

        return ax > RingStart ? sx : sy;
    }

    /// Pillars every third cell with floor-level gaps between them.
    internal static float PillarGap(int along)
    {
        return Math.Abs(along % PillarPeriod) == PillarGapPhase ? 0f : 1f;
    }

    /// A one-cell staircase wall: the wall at s = 0, floor on one side, lower ground on the other.
    internal static float Diagonal(int s)
    {
        if (s == 0)
        {
            return 1f;
        }

        return s < 0 ? 0f : -0.3f;
    }

    /// Liquid that ended up beyond the diagonal wall (the side that must stay dry).
    internal static double OutsideDiagonal(float[] depth, int width, int stride, int centre)
    {
        double outside = 0;
        for (int y = 0; y <= width; y++)
        {
            for (int x = 0; x <= width; x++)
            {
                outside += x - centre + (y - centre) > 0 ? depth[y * stride + x] : 0f;
            }
        }

        return outside;
    }

    /// True when the cell (ex, ey) lies on the grid border the slope (sx, sy) falls towards.
    internal static bool FarEdge(int sx, int sy, int ex, int ey, int width)
    {
        if (sx != 0)
        {
            return sx > 0 ? ex == width : ex == 0;
        }

        return sy > 0 ? ey == width : ey == 0;
    }
}
