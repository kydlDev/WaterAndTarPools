// TarPitWalls.Part2.cs - more members of TarPitWalls (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPits;
using static WaterAndTarPools.Drain.TarPitStats;

namespace WaterAndTarPools.Drain;

internal static partial class TarPitWalls
{
    private static void FindWalls(List<float> h, WallGrid grid, int cnt, Dictionary<int, float> live)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WallGrid.FindWalls", Number22,
                $"WallGrid.FindWalls(h={h}, grid={grid}, cnt={cnt}, live={live})");
        }

        int w = grid.W, stride = grid.Stride, n = grid.N;
        Vector3 o = grid.Origin;
        float sc = grid.Scale, maxDepth = grid.MaxDepth, x0 = grid.X0, z0 = grid.Z0;
        WallOk.Clear();
        if (_wallCand.Length < n)
        {
            _wallCand = new bool[n];
        }
        else
        {
            Array.Clear(_wallCand, 0, _wallCand.Length);
        }

        bool any = false;
        for (int k = 0; k < cnt; k++)
        {
            Collider c = WallCols[k];
            if (c == null || !IsWallCollider(c))
            {
                continue;
            }

            Bounds b = c.bounds;
            int ax = Mathf.Max(0, Mathf.FloorToInt((b.min.x - x0) / sc) - 1),
                bx = Mathf.Min(w, Mathf.CeilToInt((b.max.x - x0) / sc) + 1);
            int az = Mathf.Max(0, Mathf.FloorToInt((b.min.z - z0) / sc) - 1),
                bz = Mathf.Min(w, Mathf.CeilToInt((b.max.z - z0) / sc) + 1);
            for (int z = az; z <= bz; z++)
            {
                for (int x = ax; x <= bx; x++)
                {
                    _wallCand[z * stride + x] = true;
                    any = true;
                }
            }
        }

        if (!any)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("WallGrid.FindWalls:220", Number22,
                    $"WallGrid.FindWalls: returns (line 435) - inputs (h={h}, grid={grid}, cnt={cnt}, live={live})");
            }

            return;
        }

        float r = Mathf.Min(0.2f, sc * 0.6f), startY = o.y + WallReach;
        {
            for (int i = 0; i < n; i++)
            {
                if (!_wallCand[i])
                {
                    continue;
                }

                var p = new Vector3(x0 + i % stride * sc, startY, z0 + i / stride * sc);
                int hc = Physics.SphereCastNonAlloc(p, r, Vector3.down, WallHits, WallReach + maxDepth, _wallMask,
                    QueryTriggerInteraction.Ignore);
                if (hc <= 0)
                {
                    continue;
                }

                Array.Sort(WallHits, 0, hc,
                    ByHeight); // lowest first: a piece counts when it stands on the ground / on a piece below
                float support = o.y + h[i], top = float.NegativeInfinity;
                for (int j = 0; j < hc; j++)
                {
                    Collider col = WallHits[j].collider;
                    if (col == null || !IsWallCollider(col))
                    {
                        continue;
                    }

                    if (col.bounds.min.y > support + Number0p6)
                    {
                        continue; // floats above (a roof): not a wall
                    }

                    float y = WallHits[j].point.y;
                    if (y > support)
                    {
                        support = y;
                        top = y;
                    }
                }

                if (float.IsNegativeInfinity(top))
                {
                    continue;
                }

                float nh = Mathf.Clamp(top - o.y, -maxDepth, maxDepth);
                if (nh <= h[i] + Number0p02)
                {
                    continue;
                }

                live[i] = nh;
            }
        }
    }

    /// Test harness (synthetic wall-correction tests, Debug/PoolTankTests): one wall pass with a given set of raised
    /// cells (cell -> top above the pool origin) instead of the colliders found around the pool. Called with the pool's
    /// lock held.
    internal static void ApplyWallCells(LiquidVolume v, Dictionary<int, float> live)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WallGrid.ApplyWallCells", Number22, $"WallGrid.ApplyWallCells(v={v}, live={live})");
        }

        List<float> h = Heights(v);
        List<float> d = Depths(v);
        int w = v.m_width, stride = w + 1, n = stride * stride;
        if (h == null || d == null || h.Count < n || d.Count < n)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("WallGrid.ApplyWallCells:255", Number22,
                    $"WallGrid.ApplyWallCells: returns (line 516) - inputs (v={v}, live={live})");
            }

            return;
        }

        ApplyWallHeights(v, h, d, w, stride, n, new Dictionary<int, float>(live));
    }

    // Raises the cells of the walls (found now + remembered ones while the grace time runs) in the ground heights and
    // saves the set. The liquid rules are HeightField.RaiseCells (unit tested): only the liquid a piece really
    // displaces moves, a submerged piece keeps the liquid above it, a cell that was already raised to the same top at
    // the last pass moves nothing again (step 9), and nothing is deleted (W-5).
    private static void ApplyWallHeights(LiquidVolume v, List<float> h, List<float> d, int w, int stride, int n,
        Dictionary<int, float> live)
    {
        WallMemo memo = MemoOf(v);
        Dictionary<int, float>
            prev = memo.Cells; // the wall cells of the last pass (UpdateMemo below replaces memo.Cells)
        Dictionary<int, float> eff = live;
        if (Time.time < memo.GraceUntil)
        {
            foreach (KeyValuePair<int, float> kv in memo.Cells)
            {
                float c;
                if (!eff.TryGetValue(kv.Key, out c) || kv.Value > c)
                {
                    eff[kv.Key] = kv.Value;
                }
            }
        }

        UpdateMemo(v, memo, eff);
        if (memo.Logged != eff.Count)
        {
            memo.Logged = eff.Count;
            ModLog.Verbose("Pit " + v.name + ": " + eff.Count + " cells raised by built pieces");
        } // only when the number changes (it was one line per pool per second)

        if (eff.Count == 0)
        {
            memo.LastMoved.Clear();
            return;
        }

        bool book = TarPitLedger.Active(v);
        using (Hold(v))
        {
            float c2 = v.m_scale * v.m_scale;
            double before = book ? HeightWalls.Sum(d, n) : 0d;
            HeightField.RaiseResult r = HeightField.RaiseCells(h, d, w, eff, prev, memo.LastMoved);
            memo.LastMoved = new HashSet<int>(r.Moved);
            if (r.Raised > 0)
            {
                FDirty.SetValue(v, true);
            }

            if (r.KeptCells > 0 || BudgetOf(v).WallKept > 0f)
            {
                BudgetOf(v).WallKept = r.KeptDepth * c2; // m3 standing on pieces (not moved), of the last pass
            }

            if (r.DisplacedCells == 0)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("WallGrid.ApplyWallHeights:285", Number22,
                        $"WallGrid.ApplyWallHeights: returns (line 583) - inputs (v={v}, h={h}, d={d}, w={w}, " +
                        $"stride={stride}, n={n}, live={live})");
                }

                return;
            }

            FNeedsSaving.SetValue(v, true);
            Budget wb = BudgetOf(v);
            wb.WallPasses++;
            wb.WallPushed += r.Displaced * c2;
            wb.WallLost += r.Unplaced * c2;
            wb.WallRepeat += r.RepeatDepth * c2;
            string line = "wall pass: " + r.DisplacedCells + " of " + r.Raised +
                          " raised cells displaced liquid, moved " + (r.Displaced * c2).ToString("0.000") +
                          " m3 to open cells (of it " +
                          (r.Far * c2).ToString("0.000") + " m3 from " + r.NoOpenNeighbour +
                          " cells with no open neighbour, moved outwards), no open cell anywhere (stayed) " +
                          (r.Unplaced * c2).ToString("0.000") +
                          " m3, liquid left standing on submerged pieces " + (r.KeptDepth * c2).ToString("0.000") +
                          " m3 on " + r.KeptCells + " cells, cells that also moved liquid at the last pass " +
                          r.RepeatCells +
                          " (" + (r.RepeatDepth * c2).ToString("0.000") + " m3) (DESTROYED: 0, nothing is deleted)";
            ModLog.Verbose("Pit " + v.name + ": " + line);
            if (book)
            {
                double after = HeightWalls.Sum(d, n);
                TarPitLedger.Checkpoint(v, "wall", (float)(before * c2), (float)(after * c2), line);
            }
        }
    }
}
