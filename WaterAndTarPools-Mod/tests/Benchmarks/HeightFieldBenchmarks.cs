using BenchmarkDotNet.Attributes;
using WaterAndTarPools.Drain;

namespace WaterAndTarPools.Benchmarks
{
    /// <summary>The pour / flood fill on a water volume's height grid (runs when a pool is filled or drained; comparison axis: grid width). Ground is a round bowl.</summary>
    [MemoryDiagnoser]
    public class HeightFieldBenchmarks
    {
        float[] _h, _d;
        int _start, _stride;
        HeightField.FillOptions _opts;

        [Params(16, 64)]
        public int W { get; set; }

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
                    _h[y * _stride + x] = (float)System.Math.Sqrt(dx * dx + dy * dy) * 0.25f;   // 0 m in the middle, rising to the rim
                }
            }

            _start = (W / 2) * _stride + W / 2;
            _opts = new HeightField.FillOptions { Buried = -5f, MaxDepth = 12f };
        }

        [Benchmark]
        public float FillSmall()
        {
            System.Array.Clear(_d, 0, _d.Length);   // Fill writes the water depth into d: start every call from an empty basin (the clear is part of the cost)
            return HeightField.Fill(_d, _h, W, _start, 1f, _opts).Poured;
        }

        [Benchmark]
        public int DescendToLowest() => HeightField.Descend(_d, _h, W, 1 * _stride + 1, -5f);
    }
}
