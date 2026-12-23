using System;
using BenchmarkDotNet.Attributes;
using WaterAndTarPools.Drain;

namespace WaterAndTarPools.Benchmarks;

/// <summary>
///     The pour / flood fill on a water volume's height grid: once per pump stroke. Ground is a round bowl. Grid widths
///     from the settings: 96 cells = the default pool (24 m, cells of 0.25 m), 320 = the biggest one (48 m, 0.15 m).
/// </summary>
// Runs: key press
[MemoryDiagnoser]
public class HeightFieldBenchmarks
{
    private const float BiggestStroke = 30f / (0.15f * 0.15f);
    private float[] _h, _d;
    private HeightField.FillOptions _opts;
    private int _start, _stride;

    [Params(96, 320)] public int W { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _stride = W + 1;
        _h = new float[_stride * _stride];
        _d = new float[_stride * _stride];
        float c = W / 2f;
        for (int y = 0; y < _stride; y++)
        {
            for (int x = 0; x < _stride; x++)
            {
                float dx = x - c, dy = y - c;
                _h[y * _stride + x] =
                    (float)Math.Sqrt(dx * dx + dy * dy) * 0.25f; // 0 m in the middle, rising to the rim
            }
        }

        _start = W / 2 * _stride + W / 2;
        _opts = new HeightField.FillOptions { Buried = -5f, MaxDepth = 12f };
    }

    [Benchmark]
    public float FillSmall()
    {
        // Fill writes the water depth into d: start every call from an empty basin (the clear is part of the cost)
        Array.Clear(_d, 0, _d.Length);
        return HeightField.Fill(_d, _h, W, _start, 1f, _opts).Poured;
    }

    [Benchmark]
    public float FillBiggestStroke()
    {
        // 30 m3 (the most one stroke moves) in cells of 0.15 m x 0.15 m
        Array.Clear(_d, 0, _d.Length);
        return HeightField.Fill(_d, _h, W, _start, BiggestStroke, _opts).Poured;
    }

    [Benchmark]
    public int DescendToLowest()
    {
        return HeightField.Descend(_d, _h, W, 1 * _stride + 1, -5f);
    }
}
