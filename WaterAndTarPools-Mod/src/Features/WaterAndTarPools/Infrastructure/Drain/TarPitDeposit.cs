// TarPitDeposit.cs - Depositing pumped liquid into a volume: the RPC to the owner and DepositLocal, which ...

using System.Collections;
using System.Collections.Generic;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPitFlow;
using static DrainTarPit.Drain.TarPits;
using static WaterAndTarPools.Drain.TarPitFlood;
using static WaterAndTarPools.Drain.TarPitStats;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Depositing pumped liquid into a volume: the RPC to the owner and DepositLocal, which raises the liquid in the
///     basin around the landing point (queued until the ground heights are known).
/// </summary>
internal static class TarPitDeposit
{
    private const float Number1p01 = 1.01f;

    private const double Number2 = 2d;
    private const float Number0p01 = 0.01f;
    private const float Epsilon0p001 = 0.001f;

    private const float RegisterWaitSeconds = 3f;
    // --- depositing (the pumped tar arrives)
    // ---------------------------------------------------------------------------- The pumped tar is poured into a real
    // vanilla tar LiquidVolume (see TarPool): either an existing one whose grid contains the landing point, or a new
    // one spawned there. The owner of that volume raises the liquid in the BASIN around the landing point (steepest
    // descent to the lowest reachable cell, then a priority flood: the level rises over the connected low cells until
    // the volume is used up; whatever would go over the rim of the grid runs off). The game's own simulation then
    // spreads it, builds the mesh and the liquid surface (players are slowed like in a vanilla pit), and it is saved
    // with the volume.

    internal static readonly Dictionary<LiquidVolume, List<Dep>>
        PendingDeposits = new(); // waits for the ground heights

    private static readonly SenderThrottle
        DepositThrottle = new(0.2f); // bug #9: pruned, was a dictionary that only grew

    /// `hop` = how many pools in a row the liquid has already run on through (0 = poured by a player, see
    /// TarPool.Continue). `origin` = where the player's stroke landed (hop 0); runoff may not go further than
    /// RunoffRules.MaxRunoffDistance from it.
    internal static void RequestDeposit(LiquidVolume v, Vector3 at, float volume, int hop = 0, Vector3? origin = null)
    {
        ZNetView nv = Nview(v);
        if (nv == null || !nv.IsValid())
        {
            ModLog.Verbose("Deposit of " + volume.ToString("0.000") + " m3 not sent: the pool has no valid ZNetView");
            return;
        }

        // Bug #2: a pool spawned in this frame may not have its RPCs yet (LiquidVolume.Awake ran before the ZDO
        // existed). An RPC sent to it now is dropped by the game ("Failed to find rpc method"), so that stroke was
        // lost. Wait until it is registered instead.
        if (!TarPitHooks.TryRegister(v))
        {
            if (Plugin.Instance == null)
            {
                ModLog.Warn("Deposit of " + volume.ToString("0.000") +
                            " m3 lost: pool RPCs not registered and no plugin to wait with");
                return;
            }

            ModLog.Verbose("Pit " + v.name + ": RPCs not registered yet, deposit of " + volume.ToString("0.000") +
                           " m3 waits for them");
            Plugin.Instance.RunCoroutine(SendWhenRegistered(v, at, volume, hop, origin ?? at));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Dep.RequestDeposit:46", Number2,
                        $"Dep.RequestDeposit: returns (line 46) - inputs (v={v}, at={at}, volume={volume}, " +
                        $"hop={hop}, origin={origin})");
                }

                return;
            }
        }

        Send(nv, at, volume, hop, origin ?? at);
    }

    private static IEnumerator SendWhenRegistered(LiquidVolume v, Vector3 at, float volume, int hop, Vector3 origin)
    {
        float until = Time.time + RegisterWaitSeconds;
        int frames = 0;
        while (v != null && !TarPitHooks.TryRegister(v) && Time.time < until)
        {
            frames++;
            yield return null;
        }

        ZNetView nv = v != null ? Nview(v) : null;
        bool ready = v != null && TarPitHooks.TryRegister(v) && nv != null && nv.IsValid();
        if (!ready)
        {
            ModLog.Warn("Deposit of " + volume.ToString("0.000") + " m3 lost: the pool " +
                        (v == null ? "was destroyed" : "never registered its RPCs") + " within " + RegisterWaitSeconds +
                        " s");
            yield break;
        }

        ModLog.Verbose("Pit " + v.name + ": RPCs registered after " + frames + " frames, deposit of " +
                       volume.ToString("0.000") + " m3 sent");
        Send(nv, at, volume, hop, origin);
    }

    private static void Send(ZNetView nv, Vector3 at, float volume, int hop, Vector3 origin)
    {
        var pkg = new ZPackage();
        pkg.Write(at);
        pkg.Write(volume);
        pkg.Write(hop);
        pkg.Write(origin);
        nv.InvokeRPC(RpcDeposit, pkg);
        ModLog.Verbose("Deposit of " + volume.ToString("0.000") + " m3 (hop " + hop +
                       ") sent to the pool owner, landing " + at.ToString("0.0"));
    }

    // runs on the owner of the volume; the request comes from another machine, so it is checked like a drain request
    internal static void OnDepositRequest(LiquidVolume v, long sender, ZPackage pkg)
    {
        Vector3 at = pkg.ReadVector3();
        float volume = pkg.ReadSingle();
        int hop = pkg.ReadInt();
        Vector3 origin = pkg.ReadVector3();
        string refusal = RequestRefusal(v, sender, new KeyValuePair<float, int>(volume, hop), at);
        if (refusal != null)
        {
            ModLog.Verbose("Pit " + v.name + ": deposit request from " + sender + " (hop " + hop + ") refused, " +
                           refusal);
            return;
        }

        if (float.IsNaN(origin.x) || float.IsNaN(origin.z) || hop == 0)
        {
            origin = at;
        }

        volume = Mathf.Min(volume, DrainTarPit.ModSettings.VolumePerStroke.Value * Number1p01 + Epsilon0p001);

        // a pool that runs over into the next one sends its request in the same moment as the player's (and chains of
        // them in one frame): only the player's own pours are rate limited
        bool allowed = hop != 0 || DepositThrottle.Allow(sender, Time.unscaledTime);
        if (hop == 0)
        {
            ModLog.Verbose("Pit " + v.name + ": deposit request, " + DepositThrottle.LastReason + " (" +
                           DepositThrottle.Count + " senders remembered)");
        }

        if (!allowed)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDeposit.OnDepositRequest:175", Number2,
                    $"TarPitDeposit.OnDepositRequest: returns, throttled (v={v}, sender={sender}, pkg={pkg})");
            }

            return;
        }

        DepositLocal(v, at, volume, hop, origin);
    }

    /// Why a deposit request is refused (null = accepted); `vh` = volume and hop.
    private static string RequestRefusal(LiquidVolume v, long sender, KeyValuePair<float, int> vh, Vector3 at)
    {
        float volume = vh.Key;
        int hop = vh.Value;
        string reason = InputRefusal(volume, hop, at);
        if (reason == null && !InGrid(v, ToGrid(v, at)))
        {
            reason = at.ToString("0.0") + " is outside the grid";
        }

        if (reason == null && !(ZDOMan.instance != null && sender == ZDOMan.GetSessionID()))
        {
            reason = PeerRefusal(sender, at);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDeposit.RequestRefusal: returns {reason ?? "accepted"} (sender={sender}, hop={hop})");
        }

        return reason;
    }

    /// A volume, hop count or landing point that cannot be right; null when they are fine.
    private static string InputRefusal(float volume, int hop, Vector3 at)
    {
        string reason = null;
        if (float.IsNaN(volume) || float.IsInfinity(volume) || volume <= 0f)
        {
            reason = "bad volume " + volume;
        }
        else if (hop < 0 || hop > TarPool.MaxRunoffHops + 1)
        {
            reason = "hop out of range";
        }
        else if (float.IsNaN(at.x) || float.IsNaN(at.y) || float.IsNaN(at.z))
        {
            reason = "landing point is NaN";
        }
        else
        {
            // the numbers are usable
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDeposit.InputRefusal: returns {reason ?? "ok"} (volume={volume}, hop={hop})");
        }

        return reason;
    }

    private static string PeerRefusal(long sender, Vector3 at)
    {
        ZNetPeer peer = ZNet.instance != null ? ZNet.instance.GetPeer(sender) : null;
        float reach = DrainTarPit.ModSettings.MaxChainPieces.Value * 2.5f + 25f;
        string reason = null;
        if (peer == null)
        {
            reason = "unknown peer";
        }
        else if ((peer.m_refPos - at).sqrMagnitude > reach * reach)
        {
            reason = "sender farther than " + reach.ToString("0") + " m";
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDeposit.PeerRefusal: returns {reason ?? "ok"} (sender={sender}, reach={reach})");
        }

        return reason;
    }

    private sealed class DepositNumbers
    {
        internal readonly float Volume, C2, Kept, Runoff, RimRemoved, Overflow, Unplaced;
        internal readonly int Hop;

        internal DepositNumbers(HeightField.FillResult r, float c2, float volume, int hop)
        {
            Volume = volume;
            C2 = c2;
            Hop = hop;
            Kept = r.Kept * c2;
            Runoff = r.ToEdge * c2;
            RimRemoved = r.RimRemoved * c2;
            Overflow = r.OverflowRemoved * c2;
            Unplaced = r.Unplaced * c2;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"DepositNumbers.DepositNumbers: kept={Kept}, runoff={Runoff}, volume={volume}, hop={hop}");
            }
        }
    }

    /// Runs on the owner. Raises the liquid in the basin around `at` by `volume` m3. Queued until the volume knows the
    /// ground heights (a freshly spawned one). What reaches the edge of the grid while the ground goes on downhill
    /// continues into the next pool
    /// (TarPool.Continue);
    /// `hop` counts those pools.
    internal static void DepositLocal(LiquidVolume v, Vector3 at, float volume, int hop = 0, Vector3? origin = null)
    {
        ZNetView nv = Nview(v);
        bool notMine = nv == null || !nv.IsValid() || !nv.IsOwner();
        bool usable = v != null && !notMine && volume > 0f;
        bool queued = false;
        if (usable)
        {
            queued = !HeightsReady(v);
            if (queued)
            {
                QueueDeposit(v, new Dep { At = at, Origin = origin ?? at, Volume = volume, Hop = hop });
            }
            else
            {
                PourNow(v, new Dep { At = at, Origin = origin ?? at, Volume = volume, Hop = hop });
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Dep.DepositLocal:106", Number2,
                $"Dep.DepositLocal: usable={usable}, queued={queued} (v={v}, volume={volume}, hop={hop})");
        }
    }

    /// The volume does not know its ground heights yet: the deposit waits.
    private static void QueueDeposit(LiquidVolume v, Dep dep)
    {
        List<Dep> q;
        if (!PendingDeposits.TryGetValue(v, out q))
        {
            PendingDeposits[v] = q = new List<Dep>();
        }

        q.Add(dep);
        if (RuleLog.IsOn())
        {
            ModLog.Every("Dep.DepositLocal:112", Number2,
                $"Dep.QueueDeposit: queued until the heights are ready (v={v}, volume={dep.Volume}, " +
                $"queued={q.Count})");
        }
    }

    /// Volume checkpoints (step 5) and the per-stroke accounting equation (step 6): every part of the stroke has
    /// exactly one destination.
    private static void PourNow(LiquidVolume v, Dep dep)
    {
        float before, after;
        HeightField.FillResult r;
        using (Hold(v))
        {
            before = TotalVolume(v);
            r = FillBasin(v, dep.At, dep.Volume);
            after = TotalVolume(v);
        }

        RunoffCleanup.Touched(v);
        if (r == null)
        {
            ModLog.Warn("Pit " + v.name + ": deposit of " + dep.Volume.ToString("0.00") +
                        " m3 skipped, the grid is not usable");
        }
        else
        {
            Settle(v, r, new DepositNumbers(r, v.m_scale * v.m_scale, dep.Volume, dep.Hop),
                new Vector3[] { dep.At, dep.Origin }, new KeyValuePair<float, float>(before, after));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Dep.PourNow", Number2, $"Dep.PourNow: {dep.Volume} m3 at {dep.At}, grid usable={r != null}");
        }
    }

    /// Books one finished deposit: continues the runoff, fills the budget and the ledger, writes the log lines.
    /// `points` = landing point, origin; `ba` = volume before / after.
    private static void Settle(LiquidVolume v, HeightField.FillResult r, DepositNumbers nb, Vector3[] points,
        KeyValuePair<float, float> ba)
    {
        Vector3 at = points[0], origin = points[1];
        Vector3 runoffAt = r.EdgeCell >= 0 ? CellWorld(v, r.EdgeCell) : at;
        bool continued = nb.Runoff > 0.05f && TarPool.Continue(v, runoffAt, nb.Runoff, nb.Hop + 1, origin, at);
        float nextPool = continued ? nb.Runoff : 0f, edgeDiscarded = continued ? 0f : nb.Runoff;
        UpdateBudget(BudgetOf(v), r, nb);
        if (nb.Kept > 0f)
        {
            FDirty.SetValue(v, true);
            FNeedsSaving.SetValue(v, true);
            BoostFlow(v);
        } // the freshly poured liquid spreads out quickly

        TarPitLedger.Checkpoint(v, "deposit", ba.Key, ba.Value,
            "(poured " + nb.Volume.ToString("0.000") + " m3, hop " + nb.Hop + ")");
        TarPitLedger.Stroke(v,
            new TarPitLedger.StrokeAmounts(nb.Hop, nb.Volume, nb.C2, nextPool, edgeDiscarded, ba.Value - ba.Key), r);
        ModLog.Verbose("Pit " + v.name + ": " + nb.Kept.ToString("0.00") + " of " + nb.Volume.ToString("0.00") +
                       " m3 stayed" + RunoffText(nb.Runoff, continued) + RimNote(nb) + OverflowNote(nb));
        LastDeposit = Time.time.ToString("0") + "s: " + nb.Kept.ToString("0.00") + " of " +
                      nb.Volume.ToString("0.00") + " m3 stayed (landing basin " + (r.Retained * nb.C2).ToString("0.00") +
                      ", inner dips " + (r.OtherBasins * nb.C2).ToString("0.00") +
                      ", outside the rim " + (r.Outside * nb.C2).ToString("0.00") + "), " +
                      nb.Runoff.ToString("0.00") + " m3 reached the grid edge, " + nb.RimRemoved.ToString("0.00") +
                      " m3 removed at the rim, " + nb.Overflow.ToString("0.00") +
                      " m3 ran over the rim (thin, not tracked), " + nb.Unplaced.ToString("0.00") +
                      " m3 unplaced (hop " + nb.Hop + ")";
        LastDiag = Diag;
        if (DrainTarPit.ModSettings.DebugLog.Value)
        {
            ModLog.Info("Pit " + v.name + " deposit: " + LastDeposit + " | " + Diag);
        }
    }

    private static void UpdateBudget(Budget bg, HeightField.FillResult r, DepositNumbers nb)
    {
        bg.Poured += nb.Volume;
        bg.Stayed += nb.Kept;
        bg.Inner += r.OtherBasins * nb.C2;
        bg.OutsideRim += r.Outside * nb.C2;
        bg.Edge += nb.Runoff;
        bg.Thin += nb.Overflow;
        bg.RimRemoved += nb.RimRemoved;
        bg.Lost += nb.Unplaced;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDeposit.UpdateBudget: poured={bg.Poured}, stayed={bg.Stayed}, lost={bg.Lost}");
        }
    }

    private static string RimNote(DepositNumbers nb)
    {
        string note = nb.RimRemoved > Number0p01
            ? ", " + nb.RimRemoved.ToString("0.00") + " m3 removed at the rim"
            : "";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDeposit.RimNote: returns '{note}' (rimRemoved={nb.RimRemoved})");
        }

        return note;
    }

    private static string OverflowNote(DepositNumbers nb)
    {
        string note = nb.Overflow > Number0p01
            ? ", " + nb.Overflow.ToString("0.00") + " m3 ran over the rim (not tracked)"
            : "";
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDeposit.OverflowNote: returns '{note}' (overflow={nb.Overflow})");
        }

        return note;
    }

    internal static void FlushDeposits(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Dep.FlushDeposits", Number2, $"Dep.FlushDeposits(v={v})");
        }

        List<Dep> q;
        if (PendingDeposits.Count == 0 || !PendingDeposits.TryGetValue(v, out q) || !HeightsReady(v))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Dep.FlushDeposits:148", Number2,
                    $"Dep.FlushDeposits: returns (line 148) - inputs (v={v})");
            }

            return;
        }

        ZNetView nv = Nview(v);
        if (nv == null || !nv.IsValid() || !nv.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Dep.FlushDeposits:150", Number2,
                    $"Dep.FlushDeposits: returns (line 150) - inputs (v={v})");
            }

            return;
        }

        PendingDeposits.Remove(v);
        foreach (Dep p in q)
        {
            DepositLocal(v, p.At, p.Volume, p.Hop, p.Origin);
        }
    }

    internal record struct Dep
    {
        internal Vector3 At, Origin;
        internal float Volume;
        internal int Hop;
    }

    private static string RunoffText(float runoff, bool continued)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDeposit.RunoffText(runoff={runoff}, continued={continued})");
        }

        if (runoff <= Number0p01)
        {
            const string runoffText = "";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitDeposit.RunoffText: returns {runoffText}");
            }

            return runoffText;
        }

        string where = continued ? " (continues into the next pool)" : " (discarded)";
        var runoffText2 = ", " + runoff.ToString("0.00") + " m3 reached the edge of the grid" + where;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDeposit.RunoffText: returns {runoffText2}");
        }

        return runoffText2;
    }
}
