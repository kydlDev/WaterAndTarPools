// HeightFieldLimitTests.cs - exact limits of the flood, long spill chains and the search for the rim.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;

namespace WaterAndTarPools.Tests.Unit;

/// <summary>
///     What the mutation test showed nobody checked (per-file limit 85 %, user 2026-12-22): amounts that end exactly at
///     a lip or a cap, ground exactly at the buried level, more basins than one stroke may run through, and the rim of
///     random ground compared with a slow, simple search.
/// </summary>
[TestFixture]
public class HeightFieldLimitTests
{
    private const float Wall = 10f;
    private const float Tol = 1e-4f;
    private const float Uncapped = float.PositiveInfinity;

    private static float[] Ground(int w, float height)
    {
        float[] h = new float[(w + 1) * (w + 1)];
        for (int i = 0; i < h.Length; i++)
        {
            h[i] = height;
        }

        return h;
    }

    private static HeightField.Pass Flood(float[] h, float[] d, int w, int start, float amount,
        HeightField.FloodStep step, bool overflow = true, float buried = float.NegativeInfinity)
    {
        var o = new HeightField.FillOptions { Overflow = overflow, Buried = buried };
        return HeightField.FloodPass(d, h, w, start, o, ref amount, step);
    }

    private static HeightField.FloodStep First(float cap = Uncapped)
    {
        return new HeightField.FloodStep(false, false, cap);
    }

    [TestCase(1f, 2, 0f, Description = "the level just reaches the lip: the lip cell belongs to the pool")]
    [TestCase(2f, 3, 1f, Description = "just enough to fill the dip behind the lip as well")]
    public void AmountThatEndsExactlyAtALip_TakesTheCell(float amount, int cells, float behind)
    {
        const int w = 6;
        float[] h = Ground(w, Wall), d = new float[h.Length];
        h[3 * 7 + 2] = 0f;
        h[3 * 7 + 3] = 1f;
        h[3 * 7 + 4] = 0f;

        HeightField.Pass p = Flood(h, d, w, 3 * 7 + 2, amount, First(), false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(p.Region, Is.EqualTo(cells));
            Assert.That(d[3 * 7 + 2], Is.EqualTo(1f).Within(Tol));
            Assert.That(d[3 * 7 + 4], Is.EqualTo(behind).Within(Tol));
        }
    }

    [Test]
    public void CapAtTheSameHeightAsTheBorderLip_CountsAsCapped()
    {
        float[] h = Ground(4, 0f), d = new float[h.Length];

        HeightField.Pass p = Flood(h, d, 4, 12, 1f, First(HeightField.MinSpillDepth));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(p.Capped, Is.EqualTo(1f - HeightField.MinSpillDepth).Within(Tol));
            Assert.That(p.EdgeLeft, Is.EqualTo(0f));
        }
    }

    [Test]
    public void FlatGround_LeavesAtTheFirstOfTheEquallyLowBorderCells()
    {
        float[] h = Ground(4, 0f), d = new float[h.Length];

        Assert.That(Flood(h, d, 4, 12, 1f, First()).EdgeCell, Is.EqualTo(13));
    }

    [Test]
    public void CellExactlyAsHighAsTheBorderLip_IsNotFlooded()
    {
        const int w = 5;
        float[] h = Ground(w, Wall), d = new float[h.Length];
        h[2 * 6 + 2] = 0f;
        h[2 * 6 + 1] = 0f;
        h[2 * 6 + 3] = HeightField.MinSpillDepth;

        HeightField.Pass p = Flood(h, d, w, 2 * 6 + 2, 1f, First());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(p.Region, Is.EqualTo(1));
            Assert.That(p.EdgeCell, Is.EqualTo(2 * 6 + 1));
        }
    }

    [Test]
    public void GroundExactlyAtTheBuriedLevel_IsSolid()
    {
        float[] h = Ground(6, -5f), d = new float[h.Length];
        h[24] = 0f;

        HeightField.Pass p = Flood(h, d, 6, 24, 1f, First(), true, -5f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(p.Region, Is.EqualTo(1));
            Assert.That(d[24], Is.EqualTo(1f).Within(Tol));
        }
    }

    [Test]
    public void ThinFilmOutsideTheRim_NamesNoCell()
    {
        float[] h = Ground(6, -5f), d = new float[h.Length];
        h[24] = 0f;

        HeightField.Pass p = Flood(h, d, 6, 24, 0.01f, new HeightField.FloodStep(true, true, Uncapped), true, -5f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(p.Thin, Is.EqualTo(0.01f).Within(1e-6f));
            Assert.That(p.EdgeCell, Is.EqualTo(-1));
            Assert.That(p.Spill, Is.EqualTo(-1));
            Assert.That(d[24], Is.EqualTo(0f));
        }
    }

    [Test]
    public void FloodLog_CountsTheStepsThatWentOn()
    {
        Action<string> old = RuleLog.Sink;
        var lines = new List<string>();
        // the pacing of RuleLog is shared by the whole run: a line another test wrote a moment ago would be left out
        ((IDictionary)typeof(RuleLog).GetField("LastWritten", BindingFlags.NonPublic | BindingFlags.Static)
            .GetValue(null)).Clear();
        RuleLog.Sink = lines.Add;
        try
        {
            float[] h = Ground(4, 0f), d = new float[h.Length];
            Flood(h, d, 4, 12, 1f, First());
        }
        finally
        {
            RuleLog.Sink = old;
        }

        Assert.That(lines, Has.Some.StartsWith("Pass.RunFlood: steps=4,"), "the four border cells around the start");
    }

    [Test]
    public void ClosedPitDeeperThanTheVolumeTakes_CountsTheRestAsUnplaced()
    {
        float[] h = Ground(6, -5f), d = new float[h.Length];
        h[24] = 0f;
        var o = new HeightField.FillOptions { Buried = -1f, MaxDepth = 1f };

        HeightField.FillResult r = HeightField.Fill(d, h, 6, 24, 5f, o);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.Path, Does.StartWith("pool: floor 0.000, rim closed, 1 cells, enclosed"));
            Assert.That(r.Retained, Is.EqualTo(2f).Within(Tol));
            Assert.That(r.Unplaced, Is.EqualTo(3f).Within(Tol));
        }
    }

    [Test]
    public void MoreBasinsThanOneStrokeMayRunThrough_StopsAndSaysWhatIsLeft()
    {
        // a walled channel down a staircase: every second cell is a dip, the lip after it 0.2 m higher
        const int w = 120, stride = w + 1, basins = 55;
        float[] h = Ground(w, 100f), d = new float[h.Length];
        for (int b = 0; b < basins; b++)
        {
            h[60 * stride + 2 + 2 * b] = -0.5f * b;
            h[60 * stride + 3 + 2 * b] = -0.5f * b + 0.2f;
        }

        HeightField.FillResult r = HeightField.Fill(d, h, w, 60 * stride + 2, 100f, new HeightField.FillOptions());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.Passes, Is.EqualTo(HeightField.MaxSpillPasses));
            Assert.That(r.Unplaced, Is.GreaterThan(80f));
            Assert.That(r.Residual, Is.EqualTo(0f).Within(0.01f));
            Assert.That(r.Path, Does.Contain("| basin 8").And.Not.Contain("| basin 9"));
            Assert.That(r.Path, Does.Match(@" \| \d+\.\d{3} left after 48 basins$"));
            Assert.That(r.Path.Split(new[] { "runs over" }, StringSplitOptions.None), Has.Length.EqualTo(9),
                "the first eight basins are described");
        }
    }

    // the lowest level at which liquid at `low` reaches the border: every cell relaxed until nothing changes
    private static float SlowRim(float[] h, float[] d, int w, int low, out int inside)
    {
        int stride = w + 1;
        float[] key = Ground(w, float.PositiveInfinity);
        key[low] = h[low] + d[low];
        bool again = true;
        while (again)
        {
            again = false;
            for (int i = 0; i < h.Length; i++)
            {
                int x = i % stride, y = i / stride;
                float own = h[i] + d[i] + (Border(x, y, w) ? HeightField.MinSpillDepth : 0f);
                int left = x > 0 ? i - 1 : i, right = x < w ? i + 1 : i;
                int up = y > 0 ? i - stride : i, down = y < w ? i + stride : i;
                foreach (int n in new[] { left, right, up, down })
                {
                    float through = Math.Max(key[n], own);
                    if (n != i && through < key[i])
                    {
                        key[i] = through;
                        again = true;
                    }
                }
            }
        }

        float rim = float.PositiveInfinity;
        for (int i = 0; i < h.Length; i++)
        {
            rim = Border(i % stride, i / stride, w) ? Math.Min(rim, key[i]) : rim;
        }

        inside = 0;
        for (int i = 0; i < h.Length; i++)
        {
            inside += key[i] < rim - 1e-4f ? 1 : 0;
        }

        return rim;
    }

    private static bool Border(int x, int y, int w)
    {
        return x <= 1 || y <= 1 || x >= w - 1 || y >= w - 1;
    }

    [Test]
    public void RimOfRandomGround_IsTheSameAsTheSlowSearchFinds()
    {
        const int w = 24, low = 12 * 25 + 12;
        for (int seed = 0; seed < 60; seed++)
        {
            var random = new Random(seed);
            float[] h = Ground(w, 0f), d = new float[h.Length];
            for (int i = 0; i < h.Length; i++)
            {
                h[i] = random.Next(0, 1000) * 0.01f;
                d[i] = random.Next(0, 3) == 0 ? 0.5f : 0f;
            }

            h[low] = 0f;
            HeightField.Basin b = HeightField.FindBasin(d, h, w, low, float.NegativeInfinity);
            float rim = SlowRim(h, d, w, low, out int inside);

            Assert.That(b.Rim, Is.EqualTo(rim), "seed " + seed);
            Assert.That(b.Cells, Is.EqualTo(inside), "seed " + seed);
        }
    }

    [Test]
    public void EquallyHighWaysOut_AlwaysGiveTheSameRimCell()
    {
        // every player's game works the pool out for itself: ground with many equal heights must not depend on luck
        const int w = 12, low = 6 * 13 + 6;
        var cells = new List<int>();
        for (int seed = 0; seed < 12; seed++)
        {
            var random = new Random(seed);
            float[] h = Ground(w, 0f);
            for (int i = 0; i < h.Length; i++)
            {
                h[i] = random.Next(0, 3);
            }

            cells.Add(HeightField.FindBasin(new float[h.Length], h, w, low, float.NegativeInfinity).RimCell);
        }

        Assert.That(string.Join(",", cells), Is.EqualTo("19,63,102,19,147,151,19,19,118,20,63,79"));
    }
}
