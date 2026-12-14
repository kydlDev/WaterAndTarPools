using System;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>The priority queue of HeightField (split out so the file stays under the class-size limit).</summary>
internal static partial class HeightField
{
    /// Binary min-heap of (key, cell); System.Collections.Generic.PriorityQueue does not exist in net48.
    private sealed class MinHeap
    {
        private float[] _k;
        private int[] _v;

        public MinHeap(int cap)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("MinHeap.MinHeap", 2d, $"MinHeap.MinHeap(cap={cap})");
            }

            _k = new float[cap];
            _v = new int[cap];
        }

        public int Count { get; private set; }

        public void Push(float k, int v)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("MinHeap.Push", 2d, $"MinHeap.Push(k={k}, v={v})");
            }

            if (Count == _k.Length)
            {
                Array.Resize(ref _k, Count * 2);
                Array.Resize(ref _v, Count * 2);
            }

            int i = Count++;
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (_k[p] <= k)
                {
                    break;
                }

                _k[i] = _k[p];
                _v[i] = _v[p];
                i = p;
            }

            _k[i] = k;
            _v[i] = v;
        }

        public int Pop(out float key)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("MinHeap.Pop", 2d, $"MinHeap.Pop: entries before the pop={Count}");
            }

            key = _k[0];
            int top = _v[0];
            float k = _k[--Count];
            int v = _v[Count];
            int i = 0;
            while (true)
            {
                int l = 2 * i + 1;
                if (l >= Count)
                {
                    break;
                }

                int c = l + 1 < Count && _k[l + 1] < _k[l] ? l + 1 : l;
                if (_k[c] >= k)
                {
                    break;
                }

                _k[i] = _k[c];
                _v[i] = _v[c];
                i = c;
            }

            if (Count > 0)
            {
                _k[i] = k;
                _v[i] = v;
            }

            {
                int popResult = top;
                if (RuleLog.IsOn())
                {
                    RuleLog.Every("MinHeap.Pop:96", 2d, $"MinHeap.Pop: returns {popResult} (line 96)");
                }

                return popResult;
            }
        }
    }
}
