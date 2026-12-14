// HeightFieldResultTests.cs - The plain data of a pour: what a new basin and a new fill result start with, and how ...

using WaterAndTarPools.Drain;

namespace WaterAndTarPools.Tests.Unit;

/// <summary>
///     The plain data of a pour: what a new basin and a new fill result start with, and how the totals of a fill result
///     add up (accounted = every place the liquid went, residual = poured - accounted, kept = what stays in the pool
///     and around it).
/// </summary>
[TestFixture]
public class HeightFieldResultTests
{
    [Test]
    public void NewBasin_StartsUnset()
    {
        var b = new HeightField.Basin();
        Assert.That(b.Low, Is.EqualTo(-1), "no low cell found yet");
        Assert.That(b.RimCell, Is.EqualTo(-1), "no rim cell found yet");
        Assert.That(b.Cells, Is.EqualTo(0));
        Assert.That(b.Enclosed, Is.False);
        Assert.That(b.Rim, Is.EqualTo(float.PositiveInfinity), "an open basin has no rim");
    }

    [Test]
    public void NewFillResult_StartsUnset()
    {
        var r = new HeightField.FillResult();
        Assert.That(r.Path, Is.EqualTo(""), "empty path text");
        Assert.That(r.EdgeCell, Is.EqualTo(-1));
        Assert.That(r.Start, Is.EqualTo(-1));
        Assert.That(r.Accounted, Is.EqualTo(0f));
        Assert.That(r.Residual, Is.EqualTo(0f));
        Assert.That(r.Kept, Is.EqualTo(0f));
    }

    [Test]
    public void FillResult_Accounted_IsTheSumOfEveryPlaceTheLiquidWent()
    {
        var r = new HeightField.FillResult
        {
            Retained = 1f,
            OtherBasins = 2f,
            Outside = 4f,
            ToEdge = 8f,
            RimRemoved = 16f,
            OverflowRemoved = 32f,
            Unplaced = 64f,
            Numeric = 128f
        };
        Assert.That(r.Accounted, Is.EqualTo(255f), "each place counted once, with its own weight");
    }

    [Test]
    public void FillResult_Residual_IsPouredMinusAccounted()
    {
        var r = new HeightField.FillResult { Poured = 10f, Retained = 3f, ToEdge = 2f };
        Assert.That(r.Residual, Is.EqualTo(5f).Within(1e-6f));
    }

    [Test]
    public void FillResult_Kept_IsRetainedPlusOtherBasinsPlusOutside_NotTheRest()
    {
        var r = new HeightField.FillResult
        {
            Retained = 1f,
            OtherBasins = 2f,
            Outside = 4f,
            ToEdge = 100f,
            RimRemoved = 200f,
            Unplaced = 400f
        };
        Assert.That(r.Kept, Is.EqualTo(7f), "only the three places where the liquid stays");
    }
}
