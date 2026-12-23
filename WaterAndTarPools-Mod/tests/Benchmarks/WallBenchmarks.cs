using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using WaterAndTarPools.Drain;

namespace WaterAndTarPools.Benchmarks;

/// <summary>
///     A square stone tank is put into the height grid of a full pool: once when a wall is built or torn down. The tank
///     is as wide as the grid allows and its walls are 1 m thick. Grid widths as in HeightFieldBenchmarks.
/// </summary>
// Runs: key press
[MemoryDiagnoser]
public class WallBenchmarks
{
    private const float WallTop = 4f;
    private const float LiquidDepth = 2f;
    private const int Inset = 4;
    private float[] _h, _d;
    private int _stride;
    private Dictionary<int, float> _walls;

    [Params(96, 320)] public int W { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _stride = W + 1;
        _h = new float[_stride * _stride];
        _d = new float[_stride * _stride];
        _walls = new Dictionary<int, float>();
        int thick = W == 96 ? 4 : 7; // 1 m in cells of 0.25 m or 0.15 m
        int last = W - Inset;
        for (int y = Inset; y <= last; y++)
        {
            for (int x = Inset; x <= last; x++)
            {
                bool wall = x < Inset + thick || y < Inset + thick || x > last - thick || y > last - thick;
                if (wall)
                {
                    _walls[y * _stride + x] = WallTop;
                }
            }
        }
    }

    [Benchmark]
    public int RaiseTheWallsOfATank()
    {
        // the walls change both lists: every call starts from flat ground under liquid (that is part of the cost)
        for (int i = 0; i < _h.Length; i++)
        {
            _h[i] = 0f;
            _d[i] = LiquidDepth;
        }

        return HeightField.RaiseCells(_h, _d, W, _walls, null, null).Raised;
    }
}
