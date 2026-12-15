// HeightFieldFloodPassTests.cs - One flood pass on small synthetic grids: closed basin, open flat grid, capped level.

using WaterAndTarPools.Drain;

namespace WaterAndTarPools.Tests.Unit;

/// <summary>
///     One flood pass (HeightField.FloodPass) on small grids: a closed pit that fills evenly, a pit capped at a level,
///     a pit whose columns are deeper than the volume takes, and a flat grid that runs out to the border.
/// </summary>
[TestFixture]
public class HeightFieldFloodPassTests
{
    private const int W = 6;
    private const int Stride = W + 1, N = Stride * Stride;
    private const float Tol = 1e-4f;

    private static int Cell(int x, int y)
    {
        return y * Stride + x;
    }

    // a 3 x 3 pit (floor 0) in the middle, every other cell a solid wall (-5, below Buried)
    private static float[] ClosedPit()
    {
        float[] h = new float[N];
        for (int i = 0; i < N; i++)
        {
            h[i] = -5f;
        }

        for (int y = 2; y <= 4; y++)
        {
            for (int x = 2; x <= 4; x++)
            {
                h[Cell(x, y)] = 0f;
            }
        }

        return h;
    }

    private static HeightField.Pass Run(float[] h, float[] d, float amount, float maxDepth, float levelCap,
        out float left, bool overflow = true)
    {
        left = amount;
        var o = new HeightField.FillOptions { Buried = -1f, MaxDepth = maxDepth, Overflow = overflow };
        return HeightField.FloodPass(d, h, W, Cell(3, 3), o, ref left,
            new HeightField.FloodStep(false, false, levelCap));
    }

    [Test]
    public void ClosedPit_RisesEvenlyOverAllNineCells()
    {
        float[] h = ClosedPit(), d = new float[N];
        HeightField.Pass p = Run(h, d, 9f, 4f, float.MaxValue, out float left);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(p.Region, Is.EqualTo(9));
            Assert.That(p.Level, Is.EqualTo(1f).Within(Tol));
            Assert.That(p.Added, Is.EqualTo(9f).Within(Tol));
            Assert.That(p.Capped, Is.EqualTo(0f).Within(Tol));
            Assert.That(p.Clipped, Is.EqualTo(0f).Within(Tol));
            Assert.That(p.Numeric, Is.EqualTo(0f).Within(Tol));
            Assert.That(p.Spill, Is.EqualTo(-1));
            Assert.That(p.EdgeCell, Is.EqualTo(-1));
            Assert.That(left, Is.EqualTo(0f).Within(Tol));
            Assert.That(d[Cell(3, 3)], Is.EqualTo(1f).Within(Tol));
            Assert.That(d[Cell(2, 4)], Is.EqualTo(1f).Within(Tol));
            Assert.That(d[Cell(1, 1)], Is.EqualTo(0f));
        }
    }

    [Test]
    public void ClosedPit_WithALevelCap_KeepsTheRestAsCapped()
    {
        float[] h = ClosedPit(), d = new float[N];
        HeightField.Pass p = Run(h, d, 9f, 4f, 0.5f, out float left);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(p.Level, Is.EqualTo(0.5f).Within(Tol));
            Assert.That(p.Capped, Is.EqualTo(4.5f).Within(Tol));
            Assert.That(p.Added, Is.EqualTo(4.5f).Within(Tol));
            Assert.That(p.Numeric, Is.EqualTo(0f).Within(Tol));
            Assert.That(left, Is.EqualTo(0f).Within(Tol));
            Assert.That(d[Cell(3, 3)], Is.EqualTo(0.5f).Within(Tol));
        }
    }

    [Test]
    public void ClosedPit_ColumnsDeeperThanTheVolumeTakes_AreClipped()
    {
        float[] h = ClosedPit(), d = new float[N];
        // maxDepth 0.1: a column is written up to 0.2 only, the rest of the level (1.0) is clipped
        HeightField.Pass p = Run(h, d, 9f, 0.1f, float.MaxValue, out float left);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(p.Added, Is.EqualTo(1.8f).Within(Tol));
            Assert.That(p.Clipped, Is.EqualTo(7.2f).Within(Tol));
            Assert.That(p.Numeric, Is.EqualTo(0f).Within(Tol));
            Assert.That(d[Cell(3, 3)], Is.EqualTo(0.2f).Within(Tol));
            Assert.That(p.Level, Is.EqualTo(1f).Within(Tol));
        }
    }

    [Test]
    public void ClosedPit_ColumnsAlreadyDeeperThanTheNewLevel_AreNotLowered()
    {
        float[] h = ClosedPit(), d = new float[N];
        d[Cell(3, 3)] = 3f;
        HeightField.Pass p = Run(h, d, 1f, 4f, float.MaxValue, out float left);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(d[Cell(3, 3)], Is.GreaterThanOrEqualTo(3f));
            Assert.That(p.Added, Is.GreaterThanOrEqualTo(0f));
            Assert.That(p.Clipped, Is.GreaterThanOrEqualTo(0f));
            Assert.That(left, Is.EqualTo(0f).Within(Tol));
        }
    }

    [Test]
    public void FlatOpenGrid_SmallAmount_RaisesTheRegionEvenlyAndDoesNotReachTheEdge()
    {
        float[] h = new float[N], d = new float[N];
        HeightField.Pass p = Run(h, d, 0.2f, 4f, float.MaxValue, out float left);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(p.Region, Is.GreaterThan(0));
            Assert.That(p.Level, Is.EqualTo(0.2f / p.Region).Within(Tol));
            Assert.That(p.Added, Is.EqualTo(0.2f).Within(Tol));
            Assert.That(p.EdgeCell, Is.EqualTo(-1));
            Assert.That(p.EdgeLeft, Is.EqualTo(0f));
            Assert.That(p.Capped, Is.EqualTo(0f));
            Assert.That(p.Numeric, Is.EqualTo(0f).Within(Tol));
            Assert.That(left, Is.EqualTo(0f).Within(Tol));
        }
    }

    [Test]
    public void FlatOpenGrid_LargeAmount_RunsOutToTheBorder()
    {
        float[] h = new float[N], d = new float[N];
        HeightField.Pass p = Run(h, d, 100f, 4f, float.MaxValue, out float left);
        float lip = HeightField.MinSpillDepth;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(p.Region, Is.EqualTo(9));
            Assert.That(p.Level, Is.EqualTo(lip).Within(Tol));
            Assert.That(p.Added, Is.EqualTo(9 * lip).Within(Tol));
            Assert.That(p.EdgeCell, Is.GreaterThanOrEqualTo(0));
            Assert.That(p.EdgeLeft, Is.EqualTo(100f - 9 * lip).Within(Tol));
            Assert.That(p.Numeric, Is.EqualTo(0f).Within(Tol));
            Assert.That(left, Is.EqualTo(0f).Within(Tol));
        }
    }

    [Test]
    public void FlatOpenGrid_LevelCapBelowTheLip_CapsTheRest()
    {
        float[] h = new float[N], d = new float[N];
        HeightField.Pass p = Run(h, d, 100f, 4f, 0.01f, out float left);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(p.Level, Is.EqualTo(0.01f).Within(Tol));
            Assert.That(p.Capped, Is.EqualTo(100f - p.Region * 0.01f).Within(Tol));
            Assert.That(p.EdgeCell, Is.EqualTo(-1));
            Assert.That(p.Numeric, Is.EqualTo(0f).Within(Tol));
            Assert.That(left, Is.EqualTo(0f).Within(Tol));
        }
    }

    [Test]
    public void ClosedPit_FloorAboveZero_CapsAtTheAbsoluteLevel()
    {
        // 3 x 3 pit with its floor at height 1; the level cap 1.5 is an absolute level: room for 0.5 x 9 = 4.5, the
        // rest is capped
        float[] h = ClosedPit(), d = new float[N];
        for (int y = 2; y <= 4; y++)
        {
            for (int x = 2; x <= 4; x++)
            {
                h[Cell(x, y)] = 1f;
            }
        }

        HeightField.Pass p = Run(h, d, 9f, 4f, 1.5f, out float left);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(p.Level, Is.EqualTo(1.5f).Within(Tol));
            Assert.That(p.Capped, Is.EqualTo(4.5f).Within(Tol));
            Assert.That(left, Is.EqualTo(0f).Within(Tol));
            Assert.That(d[Cell(3, 3)], Is.EqualTo(0.5f).Within(Tol));
        }
    }

    [Test]
    public void DipBehindARidge_WithOverflow_IsASpillCell()
    {
        // the pool (start cell, height 0) rises to the ridge cell (height 0.5) and takes 0.5; the dip behind the ridge
        // is 0.9 below that level, so the pool spills over into it
        float[] h = new float[N], d = new float[N];
        for (int i = 0; i < N; i++)
        {
            h[i] = -5f;
        }

        h[Cell(3, 3)] = 0f;
        h[Cell(3, 2)] = 0.5f;
        h[Cell(2, 2)] = -0.4f;
        HeightField.Pass p = Run(h, d, 0.8f, 4f, float.MaxValue, out float left);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(d[Cell(3, 3)], Is.EqualTo(0.5f).Within(Tol));
            Assert.That(d[Cell(3, 2)], Is.EqualTo(0f).Within(Tol));
            Assert.That(p.Spill, Is.EqualTo(Cell(2, 2)));
            Assert.That(p.Added, Is.EqualTo(0.5f).Within(Tol));
            Assert.That(left, Is.EqualTo(0.3f).Within(Tol));
        }
    }

    [Test]
    public void DipBehindARidge_TakesTheRestAsAPartialCell()
    {
        // the pool (start cell, height 0) rises to the ridge cell (height 0.5) and takes 0.5; the dip behind the ridge
        // is 0.9 below that level, so the 0.3 that is left is all it gets (a partial cell) and it counts as added
        float[] h = new float[N], d = new float[N];
        for (int i = 0; i < N; i++)
        {
            h[i] = -5f;
        }

        h[Cell(3, 3)] = 0f;
        h[Cell(3, 2)] = 0.5f;
        h[Cell(2, 2)] = -0.4f;
        HeightField.Pass p = Run(h, d, 0.8f, 4f, float.MaxValue, out float left, false);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(d[Cell(3, 3)], Is.EqualTo(0.5f).Within(Tol));
            Assert.That(d[Cell(3, 2)], Is.EqualTo(0f).Within(Tol));
            Assert.That(d[Cell(2, 2)], Is.EqualTo(0.3f).Within(Tol));
            Assert.That(p.Added, Is.EqualTo(0.8f).Within(Tol));
            Assert.That(left, Is.EqualTo(0f).Within(Tol));
        }
    }
}
