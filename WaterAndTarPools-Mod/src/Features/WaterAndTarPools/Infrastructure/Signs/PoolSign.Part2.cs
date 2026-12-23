// PoolSign.Part2.cs - more members of PoolSign (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using System.Text;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

public partial class PoolSign : MonoBehaviour, Hoverable, Interactable
{
    private void Draw(string name, SignStyle style)
    {
        if (_text == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("BoardMat.Draw:169", LogSeconds,
                    $"BoardMat.Draw: returns (line 455) - inputs (name={name}, style={style})");
            }

            return;
        }

        string how = SignFonts.Apply(_text, style, _defFont, _defMin, _defMax);
        _text.text = style.Render(name, SignFonts.EmojiFont);
        ModLog.Verbose("PoolSign: drawn '" + name + "' (" + how + ")");
    }

    // --- preview while the menu is open (only on this PC, nothing is sent)
    // --------------------------------------------
    internal void Preview(string name, SignStyle style)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSign.Preview", LogSeconds, $"PoolSign.Preview(name={name}, style={style})");
        }

        _previewName = name;
        _previewStyle = style.Clone();
        Draw(_previewName, _previewStyle);
    }

    internal void EndPreview()
    {
        if (_previewStyle == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("BoardMat.EndPreview:180", LogSeconds,
                    $"BoardMat.EndPreview: returns (line 483) - when _previewStyle == null: " +
                    $"_previewStyle={_previewStyle}");
            }

            return;
        }

        _previewName = null;
        _previewStyle = null;
        Draw(SignName, Style);
        ModLog.Verbose("PoolSign: preview ended, '" + SignName + "' shown as stored");
    }

    /// Saves name + style into the world (every player sees it). Returns the stored name.
    internal string Save(string name, SignStyle style)
    {
        name = Clean(name);
        if (_nview == null || !_nview.IsValid())
        {
            ModLog.Warn(
                $"PoolSign.Save: save of '{name}' refused, the sign has no network object (view " +
                $"present={_nview != null}), it keeps '{SignName}'");
            return SignName;
        }

        _nview.ClaimOwnership();
        ZDO zdo = _nview.GetZDO();
        zdo.Set(KeyName, name);
        zdo.Set(KeyStyle, style.Serialize());
        Stamp();
        _previewName = null;
        _previewStyle = null;
        _lastRev = uint.MaxValue;
        Refresh();
        ModLog.Info("PoolSign: saved '" + name + "' at " + transform.position.ToString("0.0") + " (pool " +
                    PoolLabel() + ")");
        return SignName;
    }

    /// Line breaks and control characters out, at most MaxName letters.
    internal static string Clean(string name)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("BoardMat.Clean", LogSeconds, $"BoardMat.Clean(name={name})");
        }

        if (string.IsNullOrEmpty(name))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("BoardMat.Clean:207", LogSeconds,
                    $"BoardMat.Clean: returns \"\" (line 535) - inputs (name={name})");
            }

            return "";
        }

        var sb = new StringBuilder();
        foreach (char ch in name)
        {
            if (!char.IsControl(ch))
            {
                sb.Append(ch);
            }
        }

        var letters = new List<string>(SignStyle.SplitLetters(sb.ToString().Trim()));
        if (letters.Count > MaxName)
        {
            letters.RemoveRange(MaxName, letters.Count - MaxName);
        }

        {
            string concat = string.Concat(letters);
            if (RuleLog.IsOn())
            {
                ModLog.Every("BoardMat.Clean:560", LogSeconds, $"BoardMat.Clean: returns {concat} (line 560)");
            }

            return concat;
        }
    }

    /// T-62: the loaded pool sign that names pool `v` (null = none): one sign per pool.
    internal static PoolSign SignOn(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"BoardMat.SignOn(v={v})");
        }

        if (v == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"BoardMat.SignOn: returns null (line 579) - inputs (v={v})");
            }

            return null;
        }

        foreach (PoolSign s in Loaded)
        {
            if (s != null && s.Pool() == v)
            {
                PoolSign signOn = s;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"BoardMat.SignOn: returns {signOn} (line 592)");
                }

                return signOn;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"BoardMat.SignOn: returns null (line 602) - inputs (v={v})");
            }

            return null;
        }
    }

    /// The pool under / next to the sign: a pump pool (water or tar) or a tar pit (PoolFinder; null = none within
    /// PoolReach).
    internal LiquidVolume Pool()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSign.Pool", LogSeconds, $"PoolSign.Pool(): tick={Environment.TickCount}");
        }

        LookForPool();
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSign.Pool:615", LogSeconds, $"PoolSign.Pool: returns {_pool} (line 615)");
        }

        return _pool;
    }

    private static string DistanceNote(float dist)
    {
        string note = dist > 0f ? ", " + dist.ToString("0.0") + " m away" : ", under the sign";
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSign.DistanceNote", LogSeconds, $"PoolSign.DistanceNote: returns {note} (dist={dist})");
        }

        return note;
    }

    internal string PoolLabel()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("BoardMat.PoolLabel", LogSeconds, $"PoolSign.PoolLabel: pool known={_pool != null}");
        }

        LiquidVolume v = _pool;
        {
            string poolLabel = v == null
                ? "none within " + PoolReach + " m"
                : v.name + " (" + PoolFinder.LiquidName(v) + ") at " + v.transform.position.ToString("0.0") +
                  DistanceNote(_poolDist);
            if (RuleLog.IsOn())
            {
                ModLog.Every("BoardMat.PoolLabel:633", LogSeconds, $"BoardMat.PoolLabel: returns {poolLabel} (line " +
                                                                   $"633)");
            }

            return poolLabel;
        }
    }
}
