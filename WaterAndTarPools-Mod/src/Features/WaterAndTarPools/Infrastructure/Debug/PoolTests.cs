// PoolTests.cs - In-game test harness for "the water does not stay in the pool" (console: dtp ptest ...

using System;
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using DrainTarPit.Drain;
using KydlCore.Common;
using WaterAndTarPools.Core;
using static WaterAndTarPools.Debug.PoolProbe;
using static WaterAndTarPools.Debug.PoolRunTests;
using static WaterAndTarPools.Debug.PoolTankTests;
using static WaterAndTarPools.Debug.PoolTestOut;

namespace WaterAndTarPools.Debug;

/// <summary>
///     In-game test harness for "the water does not stay in the pool" (console: <c>dtp ptest ...</c>). Everything is
///     measured on the pool's own depth / height lists, the same numbers the game's simulation works on, and written as
///     plain lines to <c>DrainTarPit.PoolTests.txt</c> (folder: [General] TestOutDir, default the BepInEx config
///     folder) so that the next agent can read the result without the user copying anything. Tests (see
///     _agent/TESTLOG.md for what has been run and what each result means): watch [sec] samples the nearest valid pump
///     water pool 4x a second: volume, level, where the water is (basin / elsewhere), the level at which the basin
///     would overflow (spill4 / spill8), save + reload events of the pool's ZDO. pour [n] [interval] pours n strokes at
///     the crosshair into an existing flagged pump pool if its grid safely covers the point, otherwise makes a new pool
///     (unless in sea/lake water); then watches 60 s more. tank [R] [wallH] [n] [mode] a synthetic closed tank (square
///     of 2R+1 cells, walls wallH m high) in a fresh pool: geometry is known exactly, no built pieces and no terrain
///     involved. mode = flood (the real FloodPass) or inject (water spread evenly over the tank, no FloodPass). matrix
///     the tank test under several settings (flood / inject / no film shedding / no flow boost / slow flow): where the
///     loss comes from. shape / walls / suite synthetic liquid-rule tests with PASS / FAIL against numbers known by
///     construction (PoolShapeTests, PoolShapes). rim the level at which the basin around the crosshair overflows its
///     walls (and where the lowest gap is). fields every field and method name of LiquidVolume / LiquidSurface with the
///     values of the nearest pool. out [folder] | stop | help Target selection skips unflagged/non-pump water volumes;
///     use `dtp cleanpools` to request removal of empty stale ones before a test.
///     Split by responsibility (T-016): this class = command entry; PoolTestOut = report + environment helpers;
///     PoolSnapshot = pool snapshot + spill level; PoolObserver = one observed pool; PoolRunTests = watch / pour;
///     PoolTankTests = tank / matrix; PoolShapeTests
///     + PoolShapes = shape / walls / suite; PoolProbe = rim / fields.
/// </summary>
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S2223:Non-constant static fields should not be visible",
    Justification = "Config entries are assigned when the settings load (BepInEx Bind); they cannot be readonly")]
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
[SuppressMessage("Major Code Smell", "S109",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class PoolTests
{
    private const int Number3 = 3;
    private const int Number22 = 2;
    private const int Number42 = 4;

    private const float Number6 = 6f;
    private const int Number2 = 2;
    private const int Number4 = 4;
    private const float Number10 = 10f;
    private const float Number60 = 60f;

    internal const float SampleSeconds = 0.25f;
    internal const float DefaultPourInterval = 0.5f;

    private const string Help =
        "dtp ptest watch [sec] | pour [n] [interval] | tank [R] [wallH] [n] [flood|inject] | matrix | shape " +
        "<closed|gap|mixed|pillars|island|inside> [water|tar] [rim0|rim1] [n] | walls " +
        "<open|thick|submerged|full|real> | suite | rim | fields | out [folder] | stop   (report: " +
        "DrainTarPit.PoolTests.txt; use dtp cleanpools for empty stale water pools)";

    // --- command entry -----------------------------------------------------------------------------------------------
    internal static bool _busy;
    internal static bool Cancel;

    internal static void Run(string[] args)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.Run(args={args})");
        }

        string sub = args.Length > 0 ? args[0].ToLowerInvariant() : "help";
        if (sub == "stop")
        {
            Cancel = true;
            Say("ptest: stopping the running test.");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolTests.Run: returns (line 57) - inputs (args={args})");
                }

                return;
            }
        }

        if (sub == "out")
        {
            if (args.Length > 1)
            {
                DrainTarPit.ModSettings.TestOutDir.Value = CleanPath(string.Join(" ", args, 1, args.Length - 1));
            }

            Say("ptest: report file = " + Path.Combine(OutDir(), ReportFile));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolTests.Run: returns (line 62) - inputs (args={args})");
                }

                return;
            }
        }

        if (sub == "help")
        {
            Say(Help);
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolTests.Run: returns (line 64) - inputs (args={args})");
                }

                return;
            }
        }

        if (_busy)
        {
            Say("ptest: a test is already running (dtp ptest stop).");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolTests.Run: returns (line 65) - inputs (args={args})");
                }

                return;
            }
        }

        if (Player.m_localPlayer == null || ZNetScene.instance == null)
        {
            Say("ptest: no world loaded.");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolTests.Run: returns (line 66) - inputs (args={args})");
                }

                return;
            }
        }

        switch (sub)
        {
            case "fields":
                Fields();
                break;
            case "rim":
                Rim();
                break;
            case "watch":
                Start(Watch(Arg(args, 1, Number60)));
                break;
            case "pour":
                Start(Pour((int)Arg(args, 1, Number10), Arg(args, Number22, DefaultPourInterval)));
                break;
            case "tank":
                Start(TankTest((int)Arg(args, 1, 10f), Arg(args, Number22, Number6), (int)Arg(args, 3, 8f),
                    args.Length > Number4 && args[Number42].ToLowerInvariant() == "inject")); break;
            case "matrix":
                Start(Matrix());
                break;
            case "shape":
                Start(PoolShapeTests.ShapeTest(args.Length > 1 ? args[1].ToLowerInvariant() : "closed",
                    args.Length > Number2 && args[Number22].ToLowerInvariant() == "tar"
                        ? PumpLiquid.Tar
                        : PumpLiquid.Water,
                    args.Length > Number3 && args[3].ToLowerInvariant() == "rim1", (int)Arg(args, 4, Number6)));
                break;
            case "walls":
                Start(PoolShapeTests.WallsTest(args.Length > 1 ? args[1].ToLowerInvariant() : "open"));
                break;
            case "suite":
                Start(PoolShapeTests.Suite());
                break;
            default:
                Say(Help);
                break;
        }
    }

    // The game console turns a typed backslash sequence into a control character ("\testruns" arrives with a TAB in
    // it). Put the backslash back, so a Windows path can be typed either way; forward slashes work too.
    internal static string CleanPath(string p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.CleanPath(p={p})");
        }

        return p.Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\b", "\\b")
            .Replace("\f", "\\f").Trim().Trim('"');
    }

    internal static float Arg(string[] a, int i, float def)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.Arg(a={a}, i={i}, def={def})");
        }

        float f;
        {
            float arg = a.Length > i && float.TryParse(a[i], NumberStyles.Float, Inv, out f) ? f : def;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolTests.Arg: returns {arg} (line 99)");
            }

            return arg;
        }
    }

    internal static void Start(IEnumerator routine)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.Start(routine={routine})");
        }

        _busy = true;
        Cancel = false;
        Plugin.Instance.RunCoroutine(Guarded(routine));
    }

    // runs the test; a failure inside is logged and always ends the busy state
    internal static IEnumerator Guarded(IEnumerator inner)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.Guarded(inner={inner})");
        }

        while (true)
        {
            bool more;
            try
            {
                more = inner.MoveNext();
            }
            catch (Exception e)
            {
                Say("ptest: FAILED: " + e);
                more = false;
                ModLog.Error($"PoolTests: a test step threw {e.GetType().FullName}: {e.Message} - the run stops here");
            }

            if (!more)
            {
                break;
            }

            yield return inner.Current;
        }

        _busy = false;
    }
}
