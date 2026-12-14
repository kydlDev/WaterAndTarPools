// PoolSign.cs - T-023 (user, 2026-10-20): the pool sign. Anyone in the world can name it (E opens ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using KydlCore.Common;
using TMPro;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Visuals;

namespace WaterAndTarPools.Signs;

/// <summary>
///     T-023 (user, 2026-10-20): the pool sign. Anyone in the world can name it (E opens PoolSignMenu); the name and
///     its look (SignStyle) are stored in the sign's ZDO, so every player sees the same sign. The pump pool it stands
///     on / next to is the pool it names (looked up within PoolReach of the post). Replaces the game's Sign component
///     on the cloned prefab (PoolSignPiece).
/// </summary>
[SuppressMessage("Major Code Smell", "S3898:Value types should implement \"IEquatable<T>\"",
    Justification = "Small value type used as a plain record; never compared or used as a key")]
[SuppressMessage("Major Code Smell", "S2223:Non-constant static fields should not be visible",
    Justification = "Config entries are assigned when the settings load (BepInEx Bind); they cannot be readonly")]
[SuppressMessage("Major Code Smell", "S1200:Classes should not be coupled to too many other classes",
    Justification = "Composition root of the feature; splitting would only move the same dependencies")]
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
public partial class PoolSign : MonoBehaviour, Hoverable, Interactable
{
    private const double Number2 = 2d;
    private const float Number22 = 2f;

    internal const string KeyName = "DTP_signName", KeyStyle = "DTP_signStyle";

    /// T-60: the sign's own key (written once, never changes) and the liquid of its pool ("tar" / "water").
    internal const string KeyId = "DTP_signKey", KeyLiquid = "DTP_signLiquid";

    internal const int MaxName = 40;
    private const float PoolReach = PoolFinder.Reach;

    private const int ItemsAccepted = 0; // nothing can be used on the sign

    internal static readonly List<PoolSign> Loaded = new();

    /// Bumped when a sign loads, unloads or gets another name: PoolStyles finds the pools' signs again, the pools
    /// redraw.
    internal static int Generation;

    private readonly List<BoardMat> _board = new();
    private TMP_FontAsset _defFont;
    private float _defMin = 1f, _defMax = 8f;
    private uint _lastRev = uint.MaxValue;

    private ZNetView _nview;

    // --- the pool it names (cached: found again when it unloads or was not found yet)
    // ----------------------------------------
    private LiquidVolume _pool;
    private float _poolDist = -1f, _nextPoolLook;
    private string _previewName; // set while the menu shows a not-yet-saved look on this sign
    private SignStyle _previewStyle;
    private TMP_Text _text;

    /// The sign's key for the players' personal pool styles. T-60 (user: "water style for users is not preserved after
    /// game restart"): the world id (ZDOID) is NOT kept across restarts (the log showed 1:127823 -> 1:127788 ->
    /// 1:127991 for the same sign), so the key is its own value in the ZDO (KeyId), written once by the owner; until
    /// then (and on the server) the same value is made from the position.
    internal string Id => _nview != null && _nview.GetZDO() != null ? KeyOf(_nview.GetZDO()) : "";

    internal string SignName { get; private set; } = "";
    internal SignStyle Style { get; private set; } = new();

    private void Awake()
    {
        _nview = GetComponent<ZNetView>();
        _text = GetComponentInChildren<TMP_Text>(true);
        if (_text != null)
        {
            _defFont = _text.font;
            _defMin = _text.fontSizeMin;
            _defMax = _text.fontSizeMax;
            _text.richText = true;
        }

        if (_nview == null || _nview.GetZDO() == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PoolSign.Awake: returns (line 77) - when _nview == null || _nview.GetZDO() == null: " +
                    $"_nview={_nview}");
            }

            return;
        } // the build ghost: no ZDO

        Loaded.Add(this);
        GrabBoard();
        Refresh();
        Changed("sign loaded");
        InvokeRepeating(nameof(Refresh), 1f, 1f);
        ModLog.Verbose("PoolSign: loaded at " + transform.position.ToString("0.0") + ", name '" + SignName +
                       "', text object " + (_text != null ? "found" : "MISSING"));
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSign.OnDestroy: sign '{SignName}' unloading");
        }

        foreach (BoardMat b in _board)
        {
            if (b.Mat != null)
            {
                Destroy(b.Mat);
            }
        }

        if (Loaded.Remove(this))
        {
            Changed("sign unloaded");
        }
    }

    // --- Hoverable / Interactable
    // --------------------------------------------------------------------------------------
    public string GetHoverName()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSign.GetHoverName(): tick={Environment.TickCount}");
        }

        return Loc.T("wtp_piece_sign");
    }

    public float GetHoverOffset()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSign.GetHoverOffset(): tick={Environment.TickCount}");
        }

        return 0f;
    }

    public string GetHoverText()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSign.GetHoverText: sign '{SignName}'");
        }

        string title = string.IsNullOrEmpty(SignName) ? Loc.T("wtp_sign_unnamed") : "\"" + SignName + "\"";
        string pool = Pool() != null ? Loc.T("wtp_sign_pool_ok") : Loc.T("wtp_sign_pool_none");
        string text = title + "\n" + pool + "\n[<color=yellow><b>$KEY_Use</b></color>] " + Loc.T("wtp_sign_edit");
        {
            string getHoverText = Localization.instance != null ? Localization.instance.Localize(text) : text;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"BoardMat.GetHoverText: returns {getHoverText} (line 142)");
            }

            return getHoverText;
        } // the game only fills $KEY_Use through Localize
    }

    /// E: opens the sign menu (holding E does nothing). Returns whether the menu is open now.
    public bool Interact(Humanoid user, bool hold, bool alt)
    {
        int open = 0;
        if (!ModSettings.PoolsOn)
        {
            ModLog.Verbose($"PoolSign.Interact: E ignored, [General] Enable Mod is off, returns {open == 1}");
            return open == 1;
        } // T-068: inert

        if (!hold)
        {
            ModLog.Verbose("PoolSign: E on '" + SignName + "' by " + (user != null ? user.GetHoverName() : "?") +
                           ", pool " + PoolLabel());
            open = PoolSignMenu.Open(this);
        }

        {
            bool interact = open == 1;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"BoardMat.Interact: returns {interact} (line 170)");
            }

            return interact;
        }
    }

    public bool UseItem(Humanoid user, ItemDrop.ItemData item)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSign.UseItem(user={user}, item={item})");
        }

        return item != null && ItemsAccepted > 0;
    }

    private static void Changed(string why)
    {
        Generation++;
        PoolWater.RequestRefresh();
        ModLog.Verbose("PoolSign: " + why + " -> pools look for their sign again");
    }

    internal static string KeyOf(ZDO z)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSign.KeyOf", Number2, $"PoolSign.KeyOf(z={z})");
        }

        if (z == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolSign.KeyOf:201", Number2,
                    $"PoolSign.KeyOf: returns \"\" (line 201) - inputs (z={z})");
            }

            return "";
        }

        string k = z.GetString(KeyId);
        {
            string keyOf = k.Length > 0 ? k : PosKey(z.GetPosition());
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolSign.KeyOf:212", Number2, $"PoolSign.KeyOf: returns {keyOf} (line 212)");
            }

            return keyOf;
        }
    }

    private static string PosKey(Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSign.PosKey", Number2, $"PoolSign.PosKey(p={p})");
        }

        CultureInfo c = CultureInfo.InvariantCulture;
        {
            string posKey = "p" + p.x.ToString("0.0", c) + "_" + p.y.ToString("0.0", c) + "_" + p.z.ToString("0.0", c);
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolSign.PosKey:231", Number2, $"PoolSign.PosKey: returns {posKey} (line 231)");
            }

            return posKey;
        }
    }

    /// The owner writes the key (once) and the liquid of the pool (when it changed) into the ZDO. Returns the number of
    /// values written.
    private int Stamp()
    {
        if (_nview == null || !_nview.IsValid() || !_nview.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolSign.Stamp:56", Number2,
                    $"PoolSign.Stamp: returns 0 (line 247) - when _nview == null || !_nview.IsValid() || " +
                    $"!_nview.IsOwner(): _nview={_nview}");
            }

            return 0;
        }

        ZDO zdo = _nview.GetZDO();
        int n = 0;
        if (zdo.GetString(KeyId).Length == 0)
        {
            zdo.Set(KeyId, PosKey(zdo.GetPosition()));
            n++;
            ModLog.Verbose("PoolSign: key " + zdo.GetString(KeyId) + " written for '" + SignName + "'");
        }

        string liquid = PoolFinder.LiquidName(_pool);
        if (_pool != null && zdo.GetString(KeyLiquid) != liquid)
        {
            zdo.Set(KeyLiquid, liquid);
            n++;
            ModLog.Verbose("PoolSign: '" + SignName + "' names a " + liquid + " pool (written to the sign)");
        }

        return n;
    }

    /// Looks for the pool when none is known (not loaded yet when the sign loaded, or unloaded since). Returns 1 when
    /// the pool changed.
    private int LookForPool()
    {
        if (_pool != null || Time.time < _nextPoolLook)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolSign.LookForPool:72", Number2,
                    $"PoolSign.LookForPool: returns 0 (line 283) - when _pool != null || Time.time < _nextPoolLook: " +
                    $"_pool={_pool}, Time.time={Time.time}, _nextPoolLook={_nextPoolLook}");
            }

            return 0;
        }

        _nextPoolLook = Time.time + Number22;
        LiquidVolume v = PoolFinder.Find(transform.position, PoolReach, out _poolDist);
        if (v == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolSign.LookForPool:75", Number2,
                    $"PoolSign.LookForPool: returns 0 (line 297) - when v == null: v={v}");
            }

            return 0;
        }

        _pool = v;
        ModLog.Verbose("PoolSign: '" + SignName + "' names " + PoolLabel());
        Stamp();
        Changed("sign '" + SignName + "' found its pool");
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolSign.LookForPool:80", Number2,
                    $"PoolSign.LookForPool: returns 1 (line 311), sign '{SignName}'");
            }

            return 1;
        }
    }

    /// The board's (not the post's) materials as this sign's own copies, remembering their colours.
    private void GrabBoard()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSign.GrabBoard: sign '{SignName}'");
        }

        foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r.transform.parent != null && r.transform.parent.name.StartsWith("post"))
            {
                continue;
            }

            if (r.name.StartsWith("post"))
            {
                continue;
            }

            foreach (Material m in r.materials) // .materials = instances for this renderer only
            {
                if (m != null && m.HasProperty("_Color"))
                {
                    _board.Add(new BoardMat { Mat = m, Orig = m.color });
                }
            }
        }

        Brighten();
    }

    private void Brighten()
    {
        float b = ModSettings.SignBoardBrightness != null ? ModSettings.SignBoardBrightness.Value : 1f;
        foreach (BoardMat x in _board)
        {
            x.Mat.color = new Color(x.Orig.r * b, x.Orig.g * b, x.Orig.b * b, x.Orig.a);
        }

        ModLog.Verbose("PoolSign: board x" + b.ToString("0.00") + " (" + _board.Count + " material(s)), text x" +
                       (ModSettings.SignTextBrightness != null
                           ? ModSettings.SignTextBrightness.Value.ToString("0.00")
                           : "1"));
    }

    /// A brightness setting changed: every loaded sign redraws its board and text.
    internal static int BrightnessChanged()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSign.BrightnessChanged: loaded signs={Loaded.Count}");
        }

        foreach (PoolSign s in Loaded)
        {
            if (s == null)
            {
                continue;
            }

            s.Brighten();
            s.Draw(s._previewName ?? s.SignName, s._previewStyle ?? s.Style);
        }

        {
            int brightnessChanged = Loaded.Count;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"BoardMat.BrightnessChanged: returns {brightnessChanged} (line 387)");
            }

            return brightnessChanged;
        }
    }

    /// Reads name + style from the ZDO when it changed (another player saved it) and redraws.
    private void Refresh()
    {
        if (_nview == null || !_nview.IsValid())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("BoardMat.Refresh:151", Number2,
                    $"BoardMat.Refresh: returns (line 402) - when _nview == null || !_nview.IsValid(): " +
                    $"_nview={_nview}");
            }

            return;
        }

        LookForPool();
        ZDO zdo = _nview.GetZDO();
        if (zdo.DataRevision == _lastRev)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("BoardMat.Refresh:154", Number2,
                    $"BoardMat.Refresh: returns (line 416) - when zdo.DataRevision == _lastRev: " +
                    $"zdo.DataRevision={zdo.DataRevision}, _lastRev={_lastRev}");
            }

            return;
        }

        _lastRev = zdo.DataRevision;
        string before = SignName;
        SignName = zdo.GetString(KeyName);
        if (before != SignName)
        {
            Changed("sign renamed '" + before + "' -> '" + SignName + "'");
        }

        var problems = new List<string>();
        Style = SignStyle.Parse(zdo.GetString(KeyStyle), problems);
        if (problems.Count > 0 && RuleLog.IsOn())
        {
            ModLog.Warn("PoolSign '" + SignName + "': style read with problems: " + string.Join("; ", problems));
        }

        if (_previewStyle == null)
        {
            Draw(SignName, Style);
        }

        Stamp();
        ModLog.Verbose("PoolSign: '" + SignName + "' updated from the world (revision " + _lastRev + ", style " +
                       Style + ")");
    }

    // --- brightness (T-59b, user: "adjust the color of the sign to be a bit more brighter")
    // -----------------------------
    private struct BoardMat
    {
        public Material Mat;
        public Color Orig;
    }
}
