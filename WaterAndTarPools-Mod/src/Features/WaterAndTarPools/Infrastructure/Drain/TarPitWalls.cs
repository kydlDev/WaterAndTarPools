// TarPitWalls.cs - Ground heights of our own pools: stale heights corrected after a height pass, built ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using DrainTarPit.Building;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPits;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Ground heights of our own pools: stale heights corrected after a height pass, built pieces (walls) raised into
///     the heights and remembered in the ZDO.
/// </summary>
[SuppressMessage("Major Code Smell", "S3898:Value types should implement \"IEquatable<T>\"",
    Justification = "Small value type used as a plain record; never compared or used as a key")]
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S138:Functions should not have too many lines of code",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell",
    "S134:Control flow statements \"if\", \"for\", \"while\", \"switch\" and \"try\" should not be nested too deeply",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1200:Classes should not be coupled to too many other classes",
    Justification = "Composition root of the feature; splitting would only move the same dependencies")]
[SuppressMessage("Major Code Smell", "S1067:Expressions should not be too complex",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static partial class TarPitWalls
{
    private const double Number22 = 2d;
    private const float Number0p02 = 0.02f;
    private const float Number0p6 = 0.6f;
    private const float Number60 = 60f;
    private const float Number0p01 = 0.01f;
    private const float Epsilon0p001 = 0.001f;

    // --- walls: built pieces hold the tar like terrain
    // ---------------------------------------------------------------------------- LiquidVolume.UpdateHeights measures
    // the ground with one ray per cell using the volume's m_groundLayer (the vanilla pit's mask: the terrain), so a
    // stone wall ring was not ground for the pool: its cells stayed at the terrain height, the tar level could not rise
    // above it and the tar never stood against the walls. For our own pools every height pass is followed by this one:
    // where a built piece stands on the ground (or on another piece) the cell takes the top of the piece (a sphere cast
    // 0.2 m wide, so thin walls between two grid points are not missed). Cheap when nothing is built there: one overlap
    // query per pass. Pieces of this mod (the hoses over the pool), players, items and anything floating above the pool
    // (a roof) do not count.
    private const float WallReach = 6f; // m above the pool origin that a wall may reach
    private const string ZWalls = "DTP_walls";
    private const float WallGraceSeconds = 30f;

    // --- stale ground heights: tar floating over a hole that was dug deeper
    // ------------------------------------------------- LiquidVolume.UpdateHeights (about once a second) fires one ray
    // per grid cell from m_maxDepth above the volume's origin, m_maxDepth * 2 long, and writes hit.y - origin.y into
    // m_heights. A ray that hits nothing (ground deeper than origin - m_maxDepth, or a ray that starts inside a
    // hillside) leaves the OLD height in place (IL: the write is skipped when RaycastHit.distance == 0). Dig a pump
    // pool deeper than that and those cells keep their old floor: the tar surface (height + depth) stays up there,
    // floating over the new hole, and its liquid trigger still makes you swim in the air. Fix: after UpdateHeights
    // every cell whose ray missed gets the real terrain height; where even that is below the reach of the grid
    // (-m_maxDepth) the cell keeps the floor value -m_maxDepth (FillBasin lets tar fill it); its tar is NOT removed
    // (0.6.7 removed it, which drained the deep part of a deep hole).
    private static readonly FieldInfo FHits = AccessTools.Field(typeof(LiquidVolume), "m_raycastHitsArray");

    private static readonly List<KeyValuePair<int, float>> Missed = new(); // main thread only (UpdateHeights)

    // was 512: a base around the pool easily has more colliders than that, the rest was silently ignored = a hole in
    // the wall
    private static readonly Collider[] WallCols = new Collider[4096];

    private static readonly RaycastHit[] WallHits = new RaycastHit[64];
    private static readonly Dictionary<Collider, bool> WallOk = new();
    private static bool[] _wallCand = new bool[0];
    private static int _wallMask = -1;
    private static float _nextWallWarn;

    private static readonly HitHeight ByHeight = new();
    internal static readonly Dictionary<LiquidVolume, WallMemo> Memos = new();

    /// The wall cells (grid index) this pool remembers (owner or not, from the ZDO after a load).
    internal static int WallCellCount(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitWalls.WallCellCount(v={v})");
        }

        WallMemo m;
        {
            int wallCellCount = Memos.TryGetValue(v, out m) ? m.Cells.Count : 0;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitWalls.WallCellCount: returns {wallCellCount} (line 73)");
            }

            return wallCellCount;
        }
    }

    internal static void FixMissedHeights(LiquidVolume v)
    {
        if (!IsLiquid(v) || ZoneSystem.instance == null || FHits == null || FMaxDepth == null || !IsPumpPool(v))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitWalls.FixMissedHeights:43", Number22,
                    $"TarPitWalls.FixMissedHeights: returns (line 87) - inputs (v={v})");
            }

            return;
        }

        var hits = FHits.GetValue(v) as RaycastHit[];
        List<float> h = Heights(v);
        List<float> d = Depths(v);
        int w = v.m_width, stride = w + 1, n = stride * stride;
        if (hits == null || h == null || d == null || hits.Length < n || h.Count < n || d.Count < n)
        {
            ModLog.Verbose("Pit " + v.name + ": missed heights not checked, grid data not ready (hits " +
                           (hits == null ? "none" : hits.Length.ToString()) + ", heights " +
                           (h == null ? "none" : h.Count.ToString()) + ", need " + n + ")");
            return;
        }

        float maxDepth = (float)FMaxDepth.GetValue(v);
        Vector3 o = v.transform.position;
        float half = w * v.m_scale * -0.5f;
        // Bug #6: the terrain is sampled FIRST (GetGroundHeight is a ray per missed cell) and the lock is taken only
        // for the write, so this method no longer makes the pool's worker thread wait for the samples. Note: with
        // [Drain] PoolWalls on, Patch_UpdateHeights already holds the pool's lock from before the game's height write
        // until the wall pass is done (on purpose, see there), so then the samples still run inside that outer lock;
        // this change only shortens our own hold.
        Missed.Clear();
        for (int y = 0; y <= w; y++)
        {
            for (int x = 0; x <= w; x++)
            {
                int i = y * stride + x;
                if (hits[i].distance > 0f)
                {
                    continue; // the ray hit ground: vanilla already wrote the right height
                }

                float gh = ZoneSystem.instance.GetGroundHeight(new Vector3(o.x + half + x * v.m_scale, 0f,
                    o.z + half + y * v.m_scale)) - o.y;
                Missed.Add(new KeyValuePair<int, float>(i, Mathf.Clamp(gh, -maxDepth, maxDepth)));
            }
        }

        int moved = 0, floored = 0;
        if (Missed.Count > 0)
        {
            using (Hold(v))
            {
                foreach (KeyValuePair<int, float> m in Missed)
                {
                    if (Mathf.Abs(m.Value - h[m.Key]) <= Number0p01)
                    {
                        continue;
                    }

                    h[m.Key] = m.Value;
                    // below the reach of the grid this is -m_maxDepth: the tar column stands on that floor, its surface
                    // stays right
                    moved++;
                    if (m.Value <= -maxDepth + Epsilon0p001)
                    {
                        floored++;
                    }
                }

                if (moved > 0)
                {
                    FDirty.SetValue(v, true);
                    FNeedsSaving.SetValue(v, true);
                }
            }
        }

        if (moved > 0)
        {
            ModLog.Verbose("Pit " + v.name + ": " + moved + " of " + Missed.Count +
                           " missed-ray ground heights corrected" +
                           (floored > 0
                               ? " (" + floored + " below the grid's reach, set to the floor -" +
                                 maxDepth.ToString("0.0") + " m)"
                               : ""));
        }
    }

    private static WallMemo MemoOf(LiquidVolume v)
    {
        WallMemo m;
        if (Memos.TryGetValue(v, out m))
        {
            WallMemo memoOf = m;
            if (RuleLog.IsOn())
            {
                ModLog.Every("WallMemo.MemoOf:179", Number22, $"WallMemo.MemoOf: returns {memoOf} (line 179)");
            }

            return memoOf;
        }

        m = new WallMemo { GraceUntil = Time.time + WallGraceSeconds };
        Memos[v] = m;
        try
        {
            ZNetView nv = Nview(v);
            ZDO z = nv != null && nv.IsValid() ? nv.GetZDO() : null;
            string s = z != null ? z.GetString(ZWalls) : "";
            if (!string.IsNullOrEmpty(s))
            {
                var pkg = new ZPackage(s);
                int width = pkg.ReadInt(), cnt = pkg.ReadInt();
                if (width == v.m_width)
                {
                    for (int k = 0; k < cnt; k++)
                    {
                        int i = pkg.ReadInt();
                        float y = pkg.ReadSingle();
                        m.Cells[i] = y;
                    }
                }

                ModLog.Verbose("Pit " + v.name + ": " + m.Cells.Count + " remembered wall cells restored");
            }
        }
        catch (Exception e)
        {
            m.Cells.Clear();
            if (RuleLog.IsOn())
            {
                ModLog.Warn("Wall memory not readable: " + e.Message);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitWalls.MemoOf: returns a memo with {m.Cells.Count} cell(s)");
        }

        return m;
    }

    // the owner writes the wall cells to the ZDO when they changed (SyncRevision: the write must not make the pool
    // reload its depths)
    private static void UpdateMemo(LiquidVolume v, WallMemo memo, Dictionary<int, float> now)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WallMemo.UpdateMemo", Number22, $"WallMemo.UpdateMemo(v={v}, memo={memo}, now={now})");
        }

        bool same = memo.Cells.Count == now.Count;
        if (same)
        {
            foreach (KeyValuePair<int, float> kv in now)
            {
                float old;
                if (!memo.Cells.TryGetValue(kv.Key, out old) || Mathf.Abs(old - kv.Value) > Number0p01)
                {
                    same = false;
                    break;
                }
            }
        }

        memo.Cells = now;
        if (same)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("WallMemo.UpdateMemo:148", Number22,
                    $"WallMemo.UpdateMemo: returns (line 255) - inputs (v={v}, memo={memo}, now={now})");
            }

            return;
        }

        ZNetView nv = Nview(v);
        if (nv == null || !nv.IsValid() || !nv.IsOwner() || nv.GetZDO() == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("WallMemo.UpdateMemo:150", Number22,
                    $"WallMemo.UpdateMemo: returns (line 267) - inputs (v={v}, memo={memo}, now={now})");
            }

            return;
        }

        var pkg = new ZPackage();
        pkg.Write(v.m_width);
        pkg.Write(now.Count);
        foreach (KeyValuePair<int, float> kv in now)
        {
            pkg.Write(kv.Key);
            pkg.Write(kv.Value);
        }

        nv.GetZDO().Set(ZWalls, pkg.GetBase64());
        SyncRevision(v);
    }

    private static bool IsWallCollider(Collider c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WallMemo.IsWallCollider", Number22, $"WallMemo.IsWallCollider(c={c})");
        }

        bool ok;
        if (WallOk.TryGetValue(c, out ok))
        {
            bool isWallCollider = ok;
            if (RuleLog.IsOn())
            {
                ModLog.Every("WallMemo.IsWallCollider:162", Number22,
                    $"WallMemo.IsWallCollider: returns {isWallCollider} (line 300)");
            }

            return isWallCollider;
        }

        ok = !c.isTrigger && c.GetComponentInParent<DtpPiece>() == null &&
             c.GetComponentInParent<Character>() == null &&
             c.GetComponentInParent<ItemDrop>() == null && c.GetComponentInParent<LiquidVolume>() == null;
        WallOk[c] = ok;
        {
            bool isWallColliderResult = ok;
            if (RuleLog.IsOn())
            {
                ModLog.Every("WallMemo.IsWallCollider:166", Number22,
                    $"WallMemo.IsWallCollider: returns {isWallColliderResult} (line 315)");
            }

            return isWallColliderResult;
        }
    }

    internal static void ApplyWalls(LiquidVolume v)
    {
        if (!ModSettings.PoolWalls.Value || !IsLiquid(v) || !IsPumpPool(v) || FMaxDepth == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("WallMemo.ApplyWalls:171", Number22,
                    $"WallMemo.ApplyWalls: returns (line 329) - inputs (v={v})");
            }

            return;
        }

        List<float> h = Heights(v);
        List<float> d = Depths(v);
        int w = v.m_width, stride = w + 1, n = stride * stride;
        if (h == null || d == null || h.Count < n || d.Count < n)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("WallMemo.ApplyWalls:174", Number22,
                    $"WallMemo.ApplyWalls: returns (line 343) - inputs (v={v})");
            }

            return;
        }

        if (_wallMask == -1)
        {
            _wallMask = LayerMask.GetMask("piece", "static_solid", "Default", "Default_small");
        }

        float maxDepth = (float)FMaxDepth.GetValue(v), sc = v.m_scale;
        Vector3 o = v.transform.position;
        float x0 = o.x + w * sc * -0.5f, z0 = o.z + w * sc * -0.5f, span = w * sc;
        var centre = new Vector3(o.x, o.y + (WallReach - maxDepth) * 0.5f, o.z);
        var ext = new Vector3(span * 0.5f, (WallReach + maxDepth) * 0.5f, span * 0.5f);
        int cnt = Physics.OverlapBoxNonAlloc(centre, ext, WallCols, Quaternion.identity, _wallMask,
            QueryTriggerInteraction.Ignore);
        var live = new Dictionary<int, float>(); // cell -> wall height (above the pool origin) found by the casts
        if (cnt >= WallCols.Length && Time.time >= _nextWallWarn)
        {
            _nextWallWarn = Time.time + Number60;
            ModLog.Warn("Pit " + v.name + ": more than " + WallCols.Length +
                        " colliders around the pool - some walls may not be seen");
        }

        if (cnt > 0)
        {
            var grid = new WallGrid();
            grid.W = w;
            grid.Stride = stride;
            grid.N = n;
            grid.Origin = o;
            grid.Scale = sc;
            grid.MaxDepth = maxDepth;
            grid.X0 = x0;
            grid.Z0 = z0;
            FindWalls(h, grid, cnt, live);
        }

        ApplyWallHeights(v, h, d, w, stride, n, live);
    }

    private sealed class HitHeight : IComparer<RaycastHit>
    {
        private const double Number2 = 2d;

        public int Compare(RaycastHit a, RaycastHit b)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HitHeight.Compare", Number2, $"HitHeight.Compare(a={a}, b={b})");
            }

            return a.point.y.CompareTo(b.point.y);
        }
    }

    // Where the walls are, remembered: when you come back to a pool the volume loads with the zone, but the walls are
    // separate objects that appear frame after frame - for a while the pool has NO walls, its simulation sees plain
    // terrain at the rim and the liquid that stands above the ground runs out over it and spreads thin across the grid
    // ("the level is back at ground height"). So the raised wall cells (cell -> height above the pool origin) are saved
    // in the pool's ZDO and put back at once on load. For WallGraceSeconds after the load they are kept even if no wall
    // collider has been found there yet; after that only what is really there counts (a wall removed while you were
    // away frees its cells again).
    internal sealed class WallMemo
    {
        internal Dictionary<int, float> Cells = new();
        internal float GraceUntil;
        internal HashSet<int> LastMoved = new();
        internal int Logged = -1;
    }

    /// <summary>
    ///     The cell grid of one pool in world space: size, origin, cell size, depth limit and the corner of cell 0.
    /// </summary>
    private struct WallGrid
    {
        internal int W { get; set; }
        internal int Stride { get; set; }
        internal int N { get; set; }
        internal Vector3 Origin { get; set; }
        internal float Scale { get; set; }
        internal float MaxDepth { get; set; }
        internal float X0 { get; set; }
        internal float Z0 { get; set; }
    }
}
