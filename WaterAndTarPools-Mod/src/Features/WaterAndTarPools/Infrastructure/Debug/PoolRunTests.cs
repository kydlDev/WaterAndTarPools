// PoolRunTests.cs - Pool Run Tests

using System.Collections;
using System.IO;
using System.Text;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;
using static WaterAndTarPools.Debug.PoolObserver;
using static WaterAndTarPools.Debug.PoolSnapshot;
using static WaterAndTarPools.Debug.PoolTestOut;
using static WaterAndTarPools.Debug.PoolTests;

namespace WaterAndTarPools.Debug;

/// The tests that run on a real pool: watch it, pour into it (PoolTests).
internal static class PoolRunTests
{
    private const float PoolHoldAfterPour = 60f; // pour test in a real pool

    // --- watch ------------------------------------------------------------------------------------------------------
    internal static IEnumerator Watch(float seconds)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.Watch(seconds={seconds})");
        }

        Vector3 p = Player.m_localPlayer.transform.position;
        LiquidVolume v = NearestPool(p);
        if (v == null)
        {
            Say("ptest watch: no water pool is loaded.");
            yield break;
        }

        Out("=== WATCH " + F2(seconds) + " s of the selected water pool (" +
            F2(Vector3.Distance(v.transform.position, p)) + " m from player): " + TarPoolDiagnostics.DescribeVolume(v));
        Out(EnvLine(p));
        Out(ConfigLine());
        var r = new Obs { Label = "W", V = v, T0 = Time.time };
        float end = Time.time + seconds;
        Snap first = null;
        while (Time.time < end && !Cancel && v != null)
        {
            Snap s = Sample(r);
            if (first == null && s.Valid)
            {
                first = s;
            }

            yield return new WaitForSeconds(SampleSeconds);
        }

        if (v == null)
        {
            yield break;
        }

        Say(WatchText(r, first, v));
    }

    private static string WatchText(Obs r, Snap first, LiquidVolume v)
    {
        Snap last = r.Last;
        string text;
        if (first == null || last == null || !last.Valid)
        {
            text = "WATCH INVALID: no valid baseline or the final snapshot has an invalid grid; first=" +
                   (first != null ? "valid" : "no valid sample") + ", last=" +
                   (last != null ? last.InvalidReason : "missing") + "; invalid samples=" + r.InvalidSnapshots +
                   ". See " + Path.Combine(OutDir(), ReportFile);
        }
        else
        {
            text = "WATCH done: pool " + TarPoolDiagnostics.DescribeVolume(v) + "; total " + F2(first.Total) + " -> " +
                   F2(last.Total) + " m3, level " + F(first.Level) + " -> " + F(last.Level) + ", " + r.Reloads +
                   " reload(s) of the game revision, " +
                   r.Saves + " save(s), " + r.Drops + " drop(s) without a pour, " + r.InvalidSnapshots +
                   " invalid snapshot(s). Details: " + Path.Combine(OutDir(), ReportFile);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.WatchText: returns {text}");
        }

        return text;
    }

    // --- pour into a real pool --------------------------------------------------------------------------------------
    internal static IEnumerator Pour(int strokes, float interval)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.Pour(strokes={strokes}, interval={interval})");
        }

        Vector3 land;
        if (!Crosshair(out land))
        {
            Say("ptest pour: the crosshair points at nothing within 80 m.");
            yield break;
        }

        PourRun run = StartPour(land, strokes, interval);
        yield return null;
        if (run.V == null)
        {
            Say("ptest pour: no valid receiving pool after the first stroke; result=" + run.First);
            yield break;
        }

        BeginObserving(run);
        while (run.Done < strokes && !Cancel)
        {
            ObservePour(run);
            if (Time.time >= run.Next && !PourStroke(run))
            {
                break;
            }

            yield return new WaitForSeconds(SampleSeconds);
        }

        Snap endPour = Sample(run.R);
        float tPourEnd = Time.time;
        while (Time.time < tPourEnd + PoolHoldAfterPour && !Cancel)
        {
            Sample(run.R);
            yield return new WaitForSeconds(SampleSeconds);
        }

        PourReport(run, endPour);
    }

    /// Writes the test header and pours the first stroke; `V` = the receiving pool (null when there is none).
    private static PourRun StartPour(Vector3 land, int strokes, float interval)
    {
        var run = new PourRun { Land = land, Interval = interval, Vol = DrainTarPit.ModSettings.VolumePerStroke.Value };
        Out("=== POUR " + strokes + " strokes of " + F2(run.Vol) + " m3 every " + F2(interval) +
            " s at the crosshair " + land.ToString("0.00") + " (the real deposit path), then " +
            F2(PoolHoldAfterPour) + " s of watching");
        Out(EnvLine(land));
        Out(ConfigLine());
        // Record all overlapping pools, then observe the exact instance returned by DebugPour. Do not re-select a
        // nearby pool after the pour.
        Out("pools whose grid covers the landing point / target-selection decisions (before): " + PoolsAt(land));
        LiquidVolume expectedTarget = TarPool.FindVolume(land, PumpLiquid.Water);
        run.Before = VolumeBefore(expectedTarget);
        LiquidVolume v;
        run.First = TarPoolDebug.DebugPour(land, run.Vol, PumpLiquid.Water, out v);
        run.V = v;
        Out("first stroke result: " + run.First);
        Out("first stroke receiver: " + TarPoolDiagnostics.DescribeVolume(v));
        run.TargetChanged = expectedTarget != null && expectedTarget != v;
        if (run.TargetChanged)
        {
            run.Before = float.NaN;
            Out("ERROR: pre-selection was " + TarPoolDiagnostics.DescribeVolume(expectedTarget) +
                "; actual first-stroke receiver was " + TarPoolDiagnostics.DescribeVolume(v) +
                "; baseline invalidated");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.StartPour: receiver={v}, changed={run.TargetChanged}, before={run.Before}");
        }

        return run;
    }

    private static void BeginObserving(PourRun run)
    {
        run.R = new Obs { Label = "P", V = run.V, T0 = Time.time, Poured = run.Vol, HasLand = true, Land = run.Land };
        const float lookBack = 5f; // the ledger lines of the last 5 s belong to this pour
        run.LedgerFrom = Time.time - lookBack;
        Out("observer pinned to receiver: " + TarPoolDiagnostics.DescribeVolume(run.V) + "; volume before=" +
            (float.IsNaN(run.Before) ? "INVALID (grid not ready)" : F2(run.Before)) + " m3");
        run.Next = Time.time + run.Interval;
        run.Done = 1;
        run.RequestedTotal = run.Vol;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.BeginObserving: receiver={run.V}, next={run.Next}");
        }
    }

    private static void ObservePour(PourRun run)
    {
        Snap s = Sample(run.R);
        if (s.Valid && float.IsNaN(run.LevelStart) && s.Wet > 0)
        {
            run.LevelStart = s.Level;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.ObservePour: valid={s.Valid}, wet={s.Wet}, levelStart={run.LevelStart}");
        }
    }

    /// One more stroke at the same spot. False = the receiver changed (no more strokes: volumes cannot be attributed).
    private static bool PourStroke(PourRun run)
    {
        LiquidVolume strokeTarget;
        string strokeResult = TarPoolDebug.DebugPour(run.Land, run.Vol, PumpLiquid.Water, out strokeTarget);
        run.RequestedTotal += run.Vol;
        Out("stroke " + (run.Done + 1) + " result: " + strokeResult + "; receiver=" +
            TarPoolDiagnostics.DescribeVolume(strokeTarget));
        bool same = strokeTarget == run.V;
        if (same)
        {
            run.R.Poured += run.Vol;
            run.Done++;
            run.Next = Time.time + run.Interval;
        }
        else
        {
            run.TargetChanged = true;
            Out("ERROR: pour receiver changed from observed " + TarPoolDiagnostics.DescribeVolume(run.V) + " to " +
                TarPoolDiagnostics.DescribeVolume(strokeTarget) +
                "; stopping additional strokes so volumes cannot be misattributed");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.PourStroke: returns {same} (done={run.Done}, result={strokeResult})");
        }

        return same;
    }

    private static string Kept(Snap endPour, PourRun run)
    {
        bool known = endPour.Valid && !float.IsNaN(run.Before);
        float gained = endPour.Total - run.Before;
        string kept = known
            ? F2(gained) + " m3 / " + F2(gained / Mathf.Max(0.01f, run.R.Poured) * 100f) + " %"
            : "not calculable";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.Kept: returns {kept} (known={known})");
        }

        return kept;
    }

    private static string NaOr(bool valid, float value)
    {
        string text = valid ? F(value) : "n/a";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.NaOr: returns {text} (valid={valid}, value={value})");
        }

        return text;
    }

    /// "level a -> b -> c (max m)": the water level at the pour's start, end and the final sample.
    private static string LevelsText(PourRun run, Snap endPour, Snap fin)
    {
        bool finOk = fin != null && fin.Valid;
        string text = NaOr(!float.IsNaN(run.LevelStart), run.LevelStart) + " -> " + NaOr(endPour.Valid, endPour.Level) +
                      " -> " + NaOr(finOk, finOk ? fin.Level : 0f) + " (max " +
                      NaOr(run.R.MaxLevel > float.MinValue, run.R.MaxLevel) + ")";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.LevelsText: returns {text}");
        }

        return text;
    }

    private static string BasinText(PourRun run, Snap endPour)
    {
        float area = endPour.Valid ? endPour.Region * run.V.m_scale * run.V.m_scale : 0f;
        string text = (endPour.Valid ? endPour.Region.ToString(Inv) : "n/a") + " cells = " +
                      (endPour.Valid ? F2(area) : "n/a") + " m2, spill level " + NaOr(endPour.Valid, endPour.Spill4);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.BasinText: returns {text}");
        }

        return text;
    }

    private static void PourReport(PourRun run, Snap endPour)
    {
        Snap fin = run.R.Last;
        string endVolume = endPour.Valid ? F2(endPour.Total) : "INVALID(" + endPour.InvalidReason + ")";
        string finalVolume = fin != null && fin.Valid ? F2(fin.Total) : "INVALID(" + InvalidText(fin) + ")";
        string beforeText = float.IsNaN(run.Before) ? "INVALID" : F2(run.Before);
        Say("POUR " + (run.TargetChanged ? "INVALID (receiver changed)" : "done") + ": requested overall " +
            F2(run.RequestedTotal) + " m3; " + F2(run.R.Poured) + " m3 requested in " + run.Done +
            " stroke(s) whose receiver matched the observed pool; receiver " +
            TarPoolDiagnostics.DescribeVolume(run.V) + "; pool total " + beforeText + " -> " + endVolume +
            " right after the last observed stroke (retained " + Kept(endPour, run) + "), " + finalVolume + " after " +
            F2(PoolHoldAfterPour) + " s more; level " + LevelsText(run, endPour, fin) + ", basin " +
            BasinText(run, endPour) + "; " + run.R.Reloads + " reload(s), " + run.R.Saves + " save(s), " +
            run.R.Drops + " drop(s), " + run.R.InvalidSnapshots + " invalid snapshot(s)");
        Out("pools whose grid covers the landing point / target-selection decisions (after " + F2(PoolHoldAfterPour) +
            " s): " + PoolsAt(run.Land));
        if (run.V == null)
        {
            Out("mod budget unavailable: observed pool was destroyed during the test");
        }
        else
        {
            PourBudget(run.V, run.LedgerFrom);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.PourReport: receiver={run.V}, done={run.Done}, changed={run.TargetChanged}");
        }
    }

    private static void PourBudget(LiquidVolume v, float ledgerFrom)
    {
        TarPitStats.Budget bud = TarPitStats.BudgetOf(v);
        Out("mod budget of the measured pool: poured " + F2(bud.Poured) + " stayed " + F2(bud.Stayed) + " edge " +
            F2(bud.Edge) + " thin " + F2(bud.Thin) + " lost " + F2(bud.Lost) + " shedEdge " + F2(bud.ShedEdge) +
            " wallPushed " + F2(bud.WallPushed) + " wallStayed(no room) " + F2(bud.WallLost) +
            " wallKeptOnPieces(last pass) " + F2(bud.WallKept) + " wallRepeat " + F2(bud.WallRepeat) + " wallPasses " +
            bud.WallPasses +
            " innerDips " + F2(bud.Inner) + " outsideRim " + F2(bud.OutsideRim) + " rimRemoved " + F2(bud.RimRemoved));
        // steps 5 / 6 / 10: every checkpoint (deposit, wall pass, film shed), stroke accounting line and volume-series
        // sample of the measured pool
        foreach (string l in TarPitLedger.LinesSince(v, ledgerFrom))
        {
            Out("LEDGER " + l);
        }

        Out("LEDGER SUMMARY " + TarPitLedger.Summary(v));


        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.PourBudget: pool={v}, ledgerFrom={ledgerFrom}");
        }
    }

    /// Reports each loaded water-volume candidate, whether its grid actually covers the landing point, whether it
    /// passes the 1.5 m selection margin, whether it is a flagged pump pool, and why it was selected or rejected. This
    /// makes stale unflagged pools visible in the raw test report.
    private static string PoolsAt(Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.PoolsAt(p={p})");
        }

        LiquidVolume target = TarPool.FindVolume(p, PumpLiquid.Water);
        foreach (string line in TarPoolDiagnostics.DescribeWaterSelection(p, target))
        {
            Out(line);
        }

        var sb = new StringBuilder();
        int n = 0;
        foreach (LiquidVolume pv in TarPits.All)
        {
            if (pv == null || TarPits.LiquidOf(pv) != PumpLiquid.Water || !TarPoolDiagnostics.GridCoversPoint(pv, p))
            {
                continue;
            }

            n++;
            sb.Append("[").Append(TarPoolDiagnostics.DescribeVolume(pv)).Append(" vol=")
                .Append(TarPoolDiagnostics.GridIsValid(pv) ? F2(TarPits.TotalVolume(pv)) : "INVALID")
                .Append(" walls=").Append(TarPitWalls.WallCellCount(pv)).Append("] ");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.PoolsAt: returns the overlap report (overlaps={n}, point {p})");
        }

        return "actual-grid overlaps=" + n + "; overlapping-pool details=" + sb + "; deposit target = " +
               DescribeTarget(p);
    }

    private static string DescribeTarget(Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.DescribeTarget(p={p})");
        }

        LiquidVolume t = TarPool.FindVolume(p, PumpLiquid.Water);
        {
            string describeTarget =
                t == null ? "none (a new pool would be spawned)" : TarPoolDiagnostics.DescribeVolume(t);
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolRunTests.DescribeTarget: returns {describeTarget} (line 154)");
            }

            return describeTarget;
        }
    }

    private static float VolumeBefore(LiquidVolume expectedTarget)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.VolumeBefore(target present={expectedTarget != null})");
        }

        if (expectedTarget == null)
        {
            const float volumeBefore = 0f;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolRunTests.VolumeBefore: returns {volumeBefore}");
            }

            return volumeBefore;
        }

        float volumeBefore2 = TarPoolDiagnostics.GridIsValid(expectedTarget)
            ? TarPits.TotalVolume(expectedTarget)
            : float.NaN;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.VolumeBefore: returns {volumeBefore2}");
        }

        return volumeBefore2;
    }

    private static string InvalidText(Snap fin)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.InvalidText(snapshot present={fin != null})");
        }

        string invalidText = fin != null ? fin.InvalidReason : "missing snapshot";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolRunTests.InvalidText: returns {invalidText}");
        }

        return invalidText;
    }

    /// The state of one pour test.
    private sealed class PourRun
    {
        internal int Done;
        internal string First;
        internal Vector3 Land;
        internal float LevelStart = float.NaN;
        internal Obs R;
        internal bool TargetChanged;
        internal LiquidVolume V;
        internal float Vol, Interval, Before, RequestedTotal, Next, LedgerFrom;
    }
}
