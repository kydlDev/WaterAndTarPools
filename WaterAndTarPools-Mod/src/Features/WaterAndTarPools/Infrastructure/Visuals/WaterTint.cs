// WaterTint.cs - / T-053 / T-054 (user: hose water and the nozzle stream stayed blue next to a red ...

using System;
using DrainTarPit;
using DrainTarPit.Building;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Signs;

namespace WaterAndTarPools.Visuals;

/// T-053 / T-054 (user: hose water and the nozzle stream stayed blue next to a red Ashlands pool): the one colour every
/// water effect outside the pool uses (water in see-through hoses, the spurt, its splashes and puddle), taken from the
/// pool water style in use. Game style = the fixed blue the effects always had.
internal static class WaterTint
{
    private const double LogSeconds = 2d;
    private const float GlowFactor = 2f;
    private const float BodyBrightness = 0.6f;

    internal static readonly Color GameBody = new(0.30f, 0.55f, 0.72f, 1f);
    private static string _lastKey = "";

    /// The body colour (alpha 1) and glow (black = none) of the water in use. Returns the style the colour came from
    /// (Game = the fixed blue).
    internal static WaterStyleOption Current(out Color body, out Color glow)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterTint.Current", LogSeconds, $"WaterTint.Current(): tick={Environment.TickCount}");
        }

        return Current(PoolWater.StyleInUse, out body, out glow);
    }

    /// The same for one given style (T-60: the style of the pool a pump moves water from / to, StyleFor).
    internal static WaterStyleOption Current(WaterStyleOption wanted, out Color body, out Color glow)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterTint.Current", LogSeconds, $"WaterTint.Current(wanted={wanted})");
        }

        body = GameBody;
        glow = Color.black;
        Material style = PoolWater.StyleLook(wanted);
        if (style == null)
        {
            Note("Game", body, glow,
                "fixed blue (" + wanted + " style" +
                (wanted == WaterStyleOption.Game ? "" : ", its material is not usable") + ")");
            {
                const WaterStyleOption current = WaterStyleOption.Game;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("WaterTint.Current:47", LogSeconds, $"WaterTint.Current: returns {current} (line 47)");
                }

                return current;
            }
        }

        Derive(style, out body, out glow);
        {
            WaterStyleOption currentResult = wanted;
            if (RuleLog.IsOn())
            {
                ModLog.Every("WaterTint.Current:59", LogSeconds, $"WaterTint.Current: returns {currentResult} (line " +
                                                                 $"59)");
            }

            return currentResult;
        }
    }

    /// T-60 (user: "water in pipe does not follow the user's style"): the style of the water one pump moves, as THIS
    /// player sees the pools: the pump water pool the strainer is in (where the water comes from), else the pump water
    /// pool under the nozzle (where it goes), else the default (world style / this PC's config). Uses PoolStyles.For,
    /// so the player's own choice per pool counts.
    internal static WaterStyleOption StyleFor(Vector3? source, Vector3? dest)
    {
        LiquidVolume from = source.HasValue ? WaterPoolAt(source.Value) : null;
        LiquidVolume to = from == null && dest.HasValue ? WaterPoolAt(dest.Value) : null;
        LiquidVolume pool = from ?? to;
        WaterStyleOption style = pool != null ? PoolStyles.For(pool) : PoolWater.StyleInUse;
        ModLog.Verbose("WaterTint: pump water style " + style + " (" + StyleSource(from, to) + ")");
        return style;
    }

    private static string StyleSource(LiquidVolume from, LiquidVolume to)
    {
        string source = "no pump water pool at either end: default";
        if (from != null)
        {
            source = "from the pool the strainer is in, " + from.name;
        }
        else if (to != null)
        {
            source = "from the pool under the nozzle, " + to.name;
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"WaterTint.StyleSource: returns {source}");
        }

        return source;
    }

    /// T-069: DrainTarPit's PoolHooks.WaterColourFor: the colour of the water one pump moves, as this player sees the
    /// pools. The strainer tip is followed through the intake hoses when only the pump is known.
    internal static WaterColour ColourFor(DtpPiece pump, Vector3? source, Vector3? dest)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"WaterTint.ColourFor(pump={pump}, source={source}, dest={dest})");
        }

        WaterStyleOption style = source == null && pump != null && dest.HasValue
            ? ForPump(pump, dest.Value)
            : StyleFor(source, dest);
        Color body, glow;
        WaterStyleOption from = Current(style, out body, out glow);
        {
            var colourFor = new WaterColour { Key = from.ToString(), Body = body, Glow = glow };
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"WaterTint.ColourFor: returns {colourFor} (line 102)");
            }

            return colourFor;
        }
    }

    /// StyleFor a pump: its strainer tip (followed through the intake hoses) and the nozzle position.
    internal static WaterStyleOption ForPump(DtpPiece pump, Vector3 nozzle)
    {
        Vector3? src = null;
        try
        {
            HoseWalk w = pump != null ? HoseNetwork.Walk(pump, "intake", DtpKind.Strainer) : null;
            if (w != null && w.Ok && w.Terminal != null)
            {
                src = w.Terminal.StrainerTip;
            }
            else
            {
                ModLog.Verbose("WaterTint: pump intake chain " +
                               (w == null ? "unknown (no pump)" : "not complete (" + w.Reason + ")") +
                               ", only the nozzle end is used");
            }
        }
        catch (MissingReferenceException e)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn("WaterTint: a hose was removed while its chain was followed (" + e.Message +
                            "), only the nozzle end is used");
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterTint.ForPump:136", LogSeconds,
                $"WaterTint.ForPump: returns StyleFor(src, nozzle) (line 136) - inputs (pump={pump}, nozzle={nozzle})");
        }

        return StyleFor(src, nozzle);
    }

    /// The pump water pool at p (its grid, any depth), null = none.
    private static LiquidVolume WaterPoolAt(Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"WaterTint.WaterPoolAt(p={p})");
        }

        LiquidVolume v;
        float depth, surface;
        {
            LiquidVolume waterPoolAt =
                TarPits.TrySample(p, out v, out depth, out surface, LiquidType.Water) && TarPits.IsPumpPool(v)
                    ? v
                    : null;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"WaterTint.WaterPoolAt: returns {waterPoolAt} (line 156)");
            }

            return waterPoolAt;
        }
    }

    /// The colour a short look into the style's water gives: light that went through 1 m of it (absorption) plus its
    /// own scattered colour, scaled so the brightest channel is 0.6 (no sky reflection outside the pool). Glow = the
    /// style's emission x2.
    private static void Derive(Material style, out Color body, out Color glow)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterTint.Derive", LogSeconds, $"WaterTint.Derive(style={style})");
        }

        Color a = style.HasProperty("_Absorption") ? style.GetColor("_Absorption") : new Color(0.3f, 0.1f, 0.05f);
        Color s = style.HasProperty("_ScatterColor") ? style.GetColor("_ScatterColor") : new Color(0.05f, 0.3f, 0.33f);
        var through = new Color(Mathf.Exp(-a.r * 4f), Mathf.Exp(-a.g * 4f), Mathf.Exp(-a.b * 4f));
        Color c = through * 0.6f + s * 0.6f;
        float max = Mathf.Max(c.maxColorComponent, 0.001f);
        body = c * (BodyBrightness / max);
        body.a = 1f;
        glow = style.HasProperty("_Emission") ? style.GetColor("_Emission") * GlowFactor : Color.black;
        glow.a = 1f;
        Note(style.name, body, glow, "absorption " + a + ", scatter " + s + ", through 1 m " + through);
    }

    // debug: one line whenever the derived colour changes (style switched, F8 tuning, reset); the same colour again is
    // not repeated
    private static void Note(string from, Color body, Color glow, string how)
    {
        string key = from + body + glow;
        if (key == _lastKey)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("WaterTint.Note:104", LogSeconds,
                    $"WaterTint.Note: returns (line 195) - inputs (from={from}, body={body}, glow={glow}, how={how})");
            }

            return;
        }

        _lastKey = key;
        ModLog.Verbose("WaterTint: water effects colour from '" + from + "': body " + body + ", glow " + glow + " (" +
                       how + ")");
    }
}
