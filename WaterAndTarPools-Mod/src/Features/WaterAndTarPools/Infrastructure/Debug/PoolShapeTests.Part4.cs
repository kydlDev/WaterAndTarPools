// PoolShapeTests.Part4.cs - more members of PoolShapeTests (class split: no class over 500 lines)

using System.Collections;
using System.Collections.Generic;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;
using static WaterAndTarPools.Debug.PoolObserver;
using static WaterAndTarPools.Debug.PoolSnapshot;
using static WaterAndTarPools.Debug.PoolTankTests;
using static WaterAndTarPools.Debug.PoolTestOut;
using static WaterAndTarPools.Debug.PoolTests;

namespace WaterAndTarPools.Debug;

internal static partial class PoolShapeTests
{
    /// True when every height of the pool is the tank's synthetic one.
    private static bool SyntheticApplied(LiquidVolume v, Tank tank)
    {
        int w = v.m_width, stride = w + 1, n = stride * stride, c = w / 2;
        bool ok;
        using (PoolDebug.Lock(v))
        {
            List<float> h = PoolDebug.HeightList(v);
            ok = h != null && h.Count >= n;
            for (int i = 0; ok && i < n; i++)
            {
                ok = !(Mathf.Abs(h[i] - PoolShapes.Height(tank, i % stride - c, i / stride - c)) > Number0p01);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.SyntheticApplied: returns {ok} (pool={v}, cells={n})");
        }

        return ok;
    }

    private static bool WallsKindKnown(string kind)
    {
        bool known = System.Array.IndexOf(new[] { "open", "thick", "submerged", "full", "real" }, kind) >= 0;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsKindKnown: returns {known} (kind={kind})");
        }

        return known;
    }

    /// One walls test: the tank, the pool, the synthetic piece and the numbers taken before it is put in.
    private sealed class WallsCtx
    {
        internal string Kind;
        internal Tank T;
        internal LiquidVolume V;
        internal Dictionary<int, float> Block;
        internal float Before, FirstPushed;
        internal double Wall0;
        internal TarPitStats.Budget B0;
    }

    /// Writes the header and injects four strokes evenly (about 0.87 m deep).
    private static WallsCtx WallsStart(string kind, Tank tank, LiquidVolume v)
    {
        string label = "walls " + kind;
        Out("=== " + label.ToUpperInvariant() + ": closed tank R " + tank.R +
            ", walls 2 m, 4 strokes injected evenly (about 0.87 m deep), then a synthetic piece is put into the " +
            "water; " + TarPoolDiagnostics.DescribeVolume(v));
        Out(EnvLine(v.transform.position));
        Out(ConfigLine());
        TarPitLedger.Of(v).LastDeposit = Time.time; // book the wall passes of this pool
        for (int k = 0; k < Number42; k++)
        {
            Inject(v, tank, DrainTarPit.ModSettings.VolumePerStroke.Value);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsStart: kind={kind}, pool={v}");
        }

        return new WallsCtx { Kind = kind, T = tank, V = v };
    }

    /// Takes the numbers before the piece and puts the piece into the water (the tank's `Block`).
    private static void WallsPlace(WallsCtx w)
    {
        LiquidVolume v = w.V;
        int cells = (v.m_width + 1) * (v.m_width + 1);
        w.Before = TarPits.TotalVolume(v);
        w.B0 = Copy(PoolDebug.BudgetFor(v));
        w.Wall0 = TarPitLedger.StageDelta(v, "wall");
        float top = TopFor(w.Kind, w.T.Floor, w.T.Top);
        w.Block = WallsBlock(w.Kind, v.m_width, cells, top);
        w.T.Block = w.Block;
        Out("piece: " +
            (w.Kind == "real"
                ? "none (real colliders around the tank are walls)"
                : w.Block.Count + " cells, top " + F2(v.transform.position.y + top)) + "; total before " +
            F(w.Before) + " m3");
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsPlace: kind={w.Kind}, block={w.Block.Count}, before={w.Before}");
        }
    }

    /// The synthetic piece: every cell for `full`, a square (1 or 4 cells from the centre) otherwise, none for `real`.
    private static Dictionary<int, float> WallsBlock(string kind, int width, int cells, float top)
    {
        int stride = width + 1, c = width / 2, half = kind == "open" ? 1 : 4;
        var block = new Dictionary<int, float>();
        if (kind == "full")
        {
            for (int i = 0; i < cells; i++)
            {
                block[i] = top;
            }
        }
        else if (kind != "real")
        {
            for (int y = c - half; y <= c + half; y++)
            {
                for (int x = c - half; x <= c + half; x++)
                {
                    block[y * stride + x] = top;
                }
            }
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsBlock: returns {block.Count} cells (kind={kind}, top={top})");
        }

        return block;
    }

    /// The water standing on the piece's cells, in m3.
    private static float OnBlock(WallsCtx w)
    {
        LiquidVolume v = w.V;
        int cells = (v.m_width + 1) * (v.m_width + 1);
        float onBlock = 0f;
        using (PoolDebug.Lock(v))
        {
            List<float> d = PoolDebug.DepthList(v);
            foreach (KeyValuePair<int, float> kv in w.Block)
            {
                if (kv.Key < cells)
                {
                    onBlock += d[kv.Key];
                }
            }
        }

        onBlock *= v.m_scale * v.m_scale;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.OnBlock: returns {onBlock} (pool={v})");
        }

        return onBlock;
    }

    private static string DriftNote(string kind)
    {
        string note = kind == "full" ? "; the rest is the game's drift of a film with no basin, info only" : "";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.DriftNote: returns '{note}' (kind={kind})");
        }

        return note;
    }

    private static string WallsSummary(WallsCtx w, float t0)
    {
        LiquidVolume v = w.V;
        string label = "walls " + w.Kind;
        float after = TarPits.TotalVolume(v);
        TarPitStats.Budget b = Diff(PoolDebug.BudgetFor(v), w.B0);
        float later = b.WallPushed - w.FirstPushed, onBlock = OnBlock(w);
        foreach (string l in TarPitLedger.LinesSince(v, t0))
        {
            Out("LEDGER " + l);
        }

        float wallDelta = (float)(TarPitLedger.StageDelta(v, "wall") - w.Wall0);
        List<string> why = WallsWhy(w, b, new KeyValuePair<float, float>(wallDelta, after),
            new KeyValuePair<float, float>(later, onBlock));
        string summary = label + ": " + VerdictWord(why) +
                         " - total " + F(w.Before) + " -> " + F(after) + " m3 (wall pass " + F(wallDelta) +
                         DriftNote(w.Kind) +
                         "), displaced at the first pass " + F2(w.FirstPushed) +
                         ", later " + F2(later) + ", repeat " + F2(b.WallRepeat) + ", no open cell (stayed) " +
                         F2(b.WallLost) + ", standing on the piece " + F2(onBlock) + ", wall passes " + b.WallPasses;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsSummary: returns {summary}");
        }

        return summary;
    }

    /// What the piece itself must do: a full grid reports cells that stay, a submerged piece keeps its water, an open
    /// or thick piece displaces water.
    private static List<string> PieceWhy(WallsCtx w, TarPitStats.Budget b, float onBlock)
    {
        string kind = w.Kind;
        var why = new List<string>();
        if (kind == "full" && b.WallLost <= 0f)
        {
            why.Add("no open cell anywhere, yet nothing was reported as staying");
        }

        if (kind == "submerged" && onBlock <= Number0p01)
        {
            why.Add("the water above the submerged piece was pushed away");
        }

        if ((kind == "open" || kind == "thick") && w.FirstPushed <= Number0p01)
        {
            why.Add("the piece displaced nothing");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.PieceWhy: returns {why.Count} reason(s) (kind={kind})");
        }

        return why;
    }

    /// Why a walls run failed (empty = PASS). `a` = (wall pass delta, total after), `m` = (moved later, on the piece).
    private static List<string> WallsWhy(WallsCtx w, TarPitStats.Budget b, KeyValuePair<float, float> a,
        KeyValuePair<float, float> m)
    {
        string kind = w.Kind;
        var why = new List<string>();
        if (Mathf.Abs(a.Key) > Number0p02)
        {
            why.Add("the wall pass changed the total by " + F(a.Key) + " m3");
        }

        // full: the whole grid is a piece and a 4 cm film lies on it - no basin anywhere. The game's own simulation
        // of that film drifts after the pass (T-17R: -0.21 m3 in 6 s, the only DRIFT in a log with a 60 s real-pool
        // hold and 20 enclosed runs), so only the wall pass is judged (user, D-026).
        if (kind != "full" && Mathf.Abs(a.Value - w.Before) > Number0p02)
        {
            why.Add("total changed " + F(a.Value - w.Before) + " m3");
        }

        if (m.Key > Number0p02)
        {
            why.Add(F2(m.Key) + " m3 moved again after the first pass (should settle)");
        }

        if (b.WallRepeat > Number0p02)
        {
            why.Add(F2(b.WallRepeat) + " m3 moved again from the same cells");
        }

        why.AddRange(PieceWhy(w, b, m.Value));

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolShapeTests.WallsWhy: returns {why.Count} reason(s) (kind={kind})");
        }

        return why;
    }
}
