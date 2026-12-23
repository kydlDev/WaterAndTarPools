// PoolTests.cs - In-game test harness for "the water does not stay in the pool" (console: dtp ptest ...

using System;
using System.Collections;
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
///     use `dtp cleanpools` to request removal of empty stale ones before a test. Split by responsibility (T-016): this
///     class = command entry; PoolTestOut = report + environment helpers; PoolSnapshot = pool snapshot + spill level;
///     PoolObserver = one observed pool; PoolRunTests = watch / pour; PoolTankTests = tank / matrix; PoolShapeTests +
///     PoolShapes = shape / walls / suite; PoolProbe = rim / fields.
/// </summary>
internal static class PoolTests
{
    private const int SecondArgument = 2;

    private const float DefaultWallHeight = 6f;
    private const float DefaultSteps = 6f;
    private const float DefaultPours = 10f;
    private const float DefaultTankRadius = 10f;
    private const float DefaultWatchSeconds = 60f;

    internal const float SampleSeconds = 0.25f;
    internal const float DefaultPourInterval = 0.5f;

    private const string Help =
        "dtp ptest watch [sec] | pour [n] [interval] | tank [R] [wallH] [n] [flood|inject] | matrix | shape " +
        "<closed|gap|mixed|pillars|island|inside> [water|tar] [rim0|rim1] [n] | walls " +
        "<open|thick|submerged|full|real> | suite | rim | fields | out [folder] | stop   (report: " +
        "DrainTarPit.PoolTests.txt; use dtp cleanpools for empty stale water pools)";

    // --- command entry -----------------------------------------------------------------------------------------------
    internal static bool _busy { get; set; }
    internal static bool Cancel { get; set; }

    internal static void Run(string[] args)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.Run(args={args})");
        }

        string sub = args.Length > 0 ? args[0].ToLowerInvariant() : "help";
        bool handled = Handle(sub, args);
        if (!handled)
        {
            Dispatch(sub, args);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.Run: sub={sub}, handled={handled}");
        }
    }

    /// The commands that need no world (stop, out, help) and the refusals (busy, no world). True = dealt with.
    private static bool Handle(string sub, string[] args)
    {
        string message = null;
        switch (sub)
        {
            case "stop":
                Cancel = true;
                message = "ptest: stopping the running test.";
                break;
            case "out":
                if (args.Length > 1)
                {
                    DrainTarPit.ModSettings.TestOutDir.Value = CleanPath(string.Join(" ", args, 1, args.Length - 1));
                }

                message = "ptest: report file = " + Path.Combine(OutDir(), ReportFile);
                break;
            case "help":
                message = Help;
                break;
            default:
                message = Refusal();
                break;
        }

        if (message != null)
        {
            Say(message);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.Handle: returns {message != null} (sub={sub})");
        }

        return message != null;
    }

    private static string Refusal()
    {
        string refusal = null;
        if (_busy)
        {
            refusal = "ptest: a test is already running (dtp ptest stop).";
        }
        else if (Player.m_localPlayer == null || ZNetScene.instance == null)
        {
            refusal = "ptest: no world loaded.";
        }
        else
        {
            // a test can start
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.Refusal: returns {refusal ?? "none"} (busy={_busy})");
        }

        return refusal;
    }

    private static void Dispatch(string sub, string[] args)
    {
        switch (sub)
        {
            case "fields":
                Fields();
                break;
            case "rim":
                Rim();
                break;
            case "matrix":
                Start(Matrix());
                break;
            case "suite":
                Start(PoolShapeTests.Suite());
                break;
            default:
                DispatchWithArgs(sub, args);
                break;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.Dispatch: sub={sub}, args={args.Length}");
        }
    }

    private static void DispatchWithArgs(string sub, string[] args)
    {
        switch (sub)
        {
            case "watch":
                Start(Watch(Arg(args, 1, DefaultWatchSeconds)));
                break;
            case "pour":
                Start(Pour((int)Arg(args, 1, DefaultPours), Arg(args, SecondArgument, DefaultPourInterval)));
                break;
            case "tank":
                StartTank(args);
                break;
            case "shape":
                StartShape(args);
                break;
            case "walls":
                Start(PoolShapeTests.WallsTest(args.Length > 1 ? args[1].ToLowerInvariant() : "open"));
                break;
            default:
                Say(Help);
                break;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.DispatchWithArgs: sub={sub}, args={args.Length}");
        }
    }

    private static void StartTank(string[] args)
    {
        const int volumeArg = 3, injectArg = 4;
        const float volumeDefault = 8f;
        bool inject = args.Length > injectArg && args[injectArg].ToLowerInvariant() == "inject";
        Start(TankTest((int)Arg(args, 1, DefaultTankRadius), Arg(args, SecondArgument, DefaultWallHeight),
            (int)Arg(args, volumeArg, volumeDefault), inject));
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.StartTank: inject={inject}, args={args.Length}");
        }
    }

    private static void StartShape(string[] args)
    {
        const int rimArg = 3, stepsArg = 4;
        string shape = args.Length > 1 ? args[1].ToLowerInvariant() : "closed";
        bool tar = args.Length > SecondArgument && args[SecondArgument].ToLowerInvariant() == "tar";
        bool rim1 = args.Length > rimArg && args[rimArg].ToLowerInvariant() == "rim1";
        Start(PoolShapeTests.ShapeTest(shape, tar ? PumpLiquid.Tar : PumpLiquid.Water, rim1,
            (int)Arg(args, stepsArg, DefaultSteps)));
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolTests.StartShape: shape={shape}, tar={tar}, rim1={rim1}");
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
