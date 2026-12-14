// TarPitLedger.cs - Volume book of a pool (steps 5, 6 and 10 of ...

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPits;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Volume book of a pool (steps 5, 6 and 10 of _agent/DrainTarPit_Water_and_Tar_First_15_Steps.md): checkpoints of
///     the pool's total volume around every stage that may change it (deposit, wall pass, film shedding), the
///     per-stroke accounting line, and a total-volume time series while the pool is active (a deposit in the last
///     ActiveSeconds). A change of the total that no checkpoint explains is logged as DRIFT: that is the game's own
///     simulation / save-reload cycle, or something this mod does not book yet. Owner only (where deposits run). Lines
///     go to the BepInEx log with [General] DebugLog on, and the pour test copies them into its report (LinesSince).
/// </summary>
[SuppressMessage("Major Code Smell", "S3898:Value types should implement \"IEquatable<T>\"",
    Justification = "Small value type used as a plain record; never compared or used as a key")]
[SuppressMessage("Major Code Smell",
    "S3218:Inner class members should not shadow outer class \"static\" or type members",
    Justification = "Nested type field deliberately mirrors the outer name")]
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class TarPitLedger
{
    private const double Number22 = 2d;

    internal const float
        Tolerance = 0.001f; // m3: per-stroke accounting must balance to this (float rounding of ~10^4 cells)

    internal const float DriftThreshold = 0.01f; // m3 between two series samples with no booked stage
    private const float ActiveSeconds = 120f, SeriesSeconds = 2f;
    private const int MaxLines = 600;
    internal static readonly Dictionary<LiquidVolume, Book> Books = new();

    internal static Book Of(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Book.Of", Number22, $"Book.Of(v={v})");
        }

        Book b;
        if (!Books.TryGetValue(v, out b))
        {
            Books[v] = b = new Book();
        }

        {
            Book ofResult = b;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Book.Of:45", Number22, $"Book.Of: returns {ofResult} (line 45)");
            }

            return ofResult;
        }
    }

    internal static bool Active(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Book.Active", Number22, $"Book.Active(v={v})");
        }

        Book b;
        {
            bool activeResult = v != null && Books.TryGetValue(v, out b) && Time.time - b.LastDeposit < ActiveSeconds;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Book.Active:64", Number22, $"Book.Active: returns {activeResult} (line 64)");
            }

            return activeResult;
        }
    }

    private static string F(float x)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitLedger.F", Number22, $"TarPitLedger.F(x={x})");
        }

        return x.ToString("0.000", CultureInfo.InvariantCulture);
    }

    private static string Id(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitLedger.Id", Number22, $"TarPitLedger.Id(v={v})");
        }

        return "poolId=" + v.GetInstanceID() + " @ " + v.transform.position.ToString("0.0");
    }

    internal static void Add(LiquidVolume v, string line)
    {
        Book b = Of(v);
        b.Lines.Add(new KeyValuePair<float, string>(Time.time, line));
        if (b.Lines.Count > MaxLines)
        {
            b.Lines.RemoveRange(0, b.Lines.Count - MaxLines);
        }

        if (DrainTarPit.ModSettings.DebugLog.Value)
        {
            ModLog.Info("Ledger " + Id(v) + " t=" + Time.time.ToString("0.00", CultureInfo.InvariantCulture) + ": " +
                        line);
        }
    }

    /// A stage that may change the volume: `before` / `after` are the pool totals (m3) measured around it.
    internal static void Checkpoint(LiquidVolume v, string stage, float before, float after, string note = "")
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Book.Checkpoint", Number22,
                $"Book.Checkpoint(v={v}, stage={stage}, before={before}, after={after}, note={note})");
        }

        Book b = Of(v);
        b.LastTotal = after;
        double d;
        b.StageDelta.TryGetValue(stage, out d);
        b.StageDelta[stage] = d + (after - before);
        Add(v,
            "CHECKPOINT " + stage + " total " + F(before) + " -> " + F(after) + " (delta " + F(after - before) + ")" +
            (string.IsNullOrEmpty(note) ? "" : " " + note));
    }

    /// One stroke (DepositLocal): the accounting equation (step 6). `poured` and every part in m3; `measured` = the
    /// pool's total after - before.
    internal static void Stroke(LiquidVolume v, StrokeAmounts s, HeightField.FillResult r)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("StrokeAmounts.Stroke", Number22, $"StrokeAmounts.Stroke(v={v}, s={s}, r={r})");
        }

        int hop = s.Hop;
        float poured = s.Poured,
            cell2 = s.Cell2,
            nextPool = s.NextPool,
            edgeDiscarded = s.EdgeDiscarded,
            measured = s.Measured;
        Book b = Of(v);
        b.LastDeposit = Time.time;
        float retained = r.Retained * cell2,
            inner = r.OtherBasins * cell2,
            outside = r.Outside * cell2,
            rim = r.RimRemoved * cell2,
            over = r.OverflowRemoved * cell2,
            unpl = r.Unplaced * cell2,
            num = r.Numeric * cell2;
        float sum = retained + inner + outside + nextPool + edgeDiscarded + rim + over + unpl + num,
            residual = poured - sum;
        float kept = retained + inner + outside, diff = measured - kept;
        bool ok = Mathf.Abs(residual) <= Tolerance && Mathf.Abs(diff) <= Mathf.Max(Tolerance, poured * 1e-4f);
        b.Strokes++;
        b.Poured += poured;
        b.Kept += kept;
        if (Mathf.Abs(residual) > b.MaxAbsResidual)
        {
            b.MaxAbsResidual = Mathf.Abs(residual);
        }

        if (!ok)
        {
            b.Unbalanced++;
        }

        Add(v, "STROKE hop " + hop + ": poured " + F(poured) + " = basin " + F(retained) + " + innerBasins " +
               F(inner) + " + outsideRim " + F(outside) +
               " + nextPool " + F(nextPool) + " + edgeDiscarded " + F(edgeDiscarded) + " + rimRemoved " + F(rim) +
               " + overflowRemoved " + F(over) +
               " + unplaced " + F(unpl) + " + numeric " + F(num) + " | residual " + F(residual) + " (tolerance " +
               F(Tolerance) + ") | measured pool delta " + F(measured) +
               " vs kept " + F(kept) + " (diff " + F(diff) + ") | " + (ok ? "BALANCED" : "UNBALANCED") +
               " | pool rim " + (r.Pool != null
                   ? (float.IsInfinity(r.Pool.Rim) ? "closed" : F(r.Pool.Rim)) +
                     (r.Pool.Enclosed ? " enclosed" : " not-enclosed")
                   : "?") +
               ", passes " + r.Passes + ", rim crossings " + r.RimCrossings);
    }

    /// Patch_Update: the total of an active pool every SeriesSeconds (step 10, the planned TotalVolume time series).
    /// Sum of the volume changes booked by one stage ("wall", "shed", ...) so far; 0 when the stage never ran.
    internal static double StageDelta(LiquidVolume v, string stage)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"StrokeAmounts.StageDelta(v={v}, stage={stage})");
        }

        Book b;
        double d;
        {
            double stageDelta = v != null && Books.TryGetValue(v, out b) && b.StageDelta.TryGetValue(stage, out d)
                ? d
                : 0.0;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"StrokeAmounts.StageDelta: returns {stageDelta} (line 190)");
            }

            return stageDelta;
        }
    }

    internal static void Tick(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("StrokeAmounts.Tick", Number22, $"StrokeAmounts.Tick(v={v})");
        }

        Book b;
        if (v == null || !Books.TryGetValue(v, out b) || Time.time - b.LastDeposit >= ActiveSeconds ||
            Time.time < b.NextSeries)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("StrokeAmounts.Tick:210", Number22,
                    $"StrokeAmounts.Tick: returns (line 210) - inputs (v={v})");
            }

            return;
        }

        b.NextSeries = Time.time + SeriesSeconds;
        float t = TotalVolume(v);
        float delta = float.IsNaN(b.LastTotal) ? 0f : t - b.LastTotal;
        bool drift = Mathf.Abs(delta) > DriftThreshold;
        if (drift)
        {
            b.Drift += delta;
        }

        Add(v,
            "SERIES total " + F(t) + " delta since the last booked point " + F(delta) +
            (drift ? " DRIFT (no deposit / wall pass / film shed booked it)" : ""));
        b.LastTotal = t;
    }

    internal static string Summary(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"StrokeAmounts.Summary(v={v})");
        }

        Book b;
        if (v == null || !Books.TryGetValue(v, out b))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"StrokeAmounts.Summary: returns \"ledger: nothing booked for this pool\" (line 244) - inputs " +
                    $"(v={v})");
            }

            return "ledger: nothing booked for this pool";
        }

        return "ledger: strokes " + b.Strokes + ", poured " + b.Poured.ToString("0.000", CultureInfo.InvariantCulture) +
               ", kept " + b.Kept.ToString("0.000", CultureInfo.InvariantCulture) +
               ", unbalanced strokes " + b.Unbalanced + ", max |residual| " +
               b.MaxAbsResidual.ToString("0.0000", CultureInfo.InvariantCulture) +
               ", unexplained drift " + b.Drift.ToString("0.000", CultureInfo.InvariantCulture) + " m3";
    }

    internal static List<string> LinesSince(LiquidVolume v, float since)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"StrokeAmounts.LinesSince(v={v}, since={since})");
        }

        var list = new List<string>();
        Book b;
        if (v == null || !Books.TryGetValue(v, out b))
        {
            List<string> linesSince = list;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"StrokeAmounts.LinesSince: returns {linesSince} (line 272)");
            }

            return linesSince;
        }

        foreach (KeyValuePair<float, string> kv in b.Lines)
        {
            if (kv.Key >= since)
            {
                list.Add("t=" + kv.Key.ToString("0.00", CultureInfo.InvariantCulture) + " " + kv.Value);
            }
        }

        {
            List<string> linesSinceResult = list;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"StrokeAmounts.LinesSince: returns {linesSinceResult} (line 290)");
            }

            return linesSinceResult;
        }
    }

    /// Patch_OnDestroy: a pool that disappears while it is being measured is a stage of its own (pool replacement /
    /// unload, step 10).
    internal static void Destroyed(LiquidVolume v)
    {
        Book b;
        if (v == null || !Books.TryGetValue(v, out b))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"StrokeAmounts.Destroyed: returns (line 306) - inputs (v={v})");
            }

            return;
        }

        if (Time.time - b.LastDeposit < ActiveSeconds)
        {
            ModLog.Verbose("Ledger " + Id(v) + ": pool destroyed / unloaded while active; " + Summary(v));
        }

        Books.Remove(v);
    }

    internal sealed class Book
    {
        private const double Number2 = 2d;

        internal readonly List<KeyValuePair<float, string>> Lines = new();
        internal readonly Dictionary<string, double> StageDelta = new(); // sum of (after - before) per checkpoint stage
        internal float LastDeposit = -999f, NextSeries, LastTotal = float.NaN;
        internal double Poured, Kept, MaxAbsResidual, Drift;
        internal int Strokes, Unbalanced;
    }

    /// <summary>
    ///     The amounts of one stroke (m3, except Cell2 = the area of one grid cell): what was poured, what ran on, and
    ///     the pool total measured around it.
    /// </summary>
    internal readonly struct StrokeAmounts
    {
        private const double Number2 = 2d;

        internal StrokeAmounts(int hop, float poured, float cell2, float nextPool, float edgeDiscarded, float measured)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("StrokeAmounts.StrokeAmounts", Number2,
                    $"StrokeAmounts.StrokeAmounts(hop={hop}, poured={poured}, cell2={cell2}, nextPool={nextPool}, " +
                    $"edgeDiscarded={edgeDiscarded}, measured={measured})");
            }

            Hop = hop;
            Poured = poured;
            Cell2 = cell2;
            NextPool = nextPool;
            EdgeDiscarded = edgeDiscarded;
            Measured = measured;
        }

        internal int Hop { get; }
        internal float Poured { get; }
        internal float Cell2 { get; }
        internal float NextPool { get; }
        internal float EdgeDiscarded { get; }
        internal float Measured { get; }
    }
}
