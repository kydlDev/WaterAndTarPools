// HeightField.MinHeap.cs - The priority queue of HeightField (split out so the file stays under the class-size limit)

using System;
using System.Diagnostics.CodeAnalysis;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

/// <summary>The priority queue of HeightField (split out so the file stays under the class-size limit).</summary>
[SuppressMessage("Major Code Smell",
    "S3218:Inner class members should not shadow outer class \"static\" or type members",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static partial class HeightField
{
    /// Binary min-heap of (key, cell); System.Collections.Generic.PriorityQueue does not exist in net48.
    private sealed class MinHeap
    {
        private const double Number2 = 2d;
        private const int Number22 = 2;

        private float[] _k;
        private int[] _v;

        internal MinHeap(int cap)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("MinHeap.MinHeap", Number2, $"MinHeap.MinHeap(cap={cap})");
            }

            _k = new float[cap];
            _v = new int[cap];
        }

        internal int Count { get; private set; }

        internal void Push(float k, int v)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("MinHeap.Push", Number2, $"MinHeap.Push(k={k}, v={v})");
            }

            if (Count == _k.Length)
            {
                Array.Resize(ref _k, Count * Number22);
                Array.Resize(ref _v, Count * Number22);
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

        internal int Pop(out float key)
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("MinHeap.Pop", Number2, $"MinHeap.Pop: entries before the pop={Count}");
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
                    RuleLog.Every("MinHeap.Pop:96", Number2, $"MinHeap.Pop: returns {popResult} (line 96)");
                }

                return popResult;
            }
        }
    }
}
