// TarLoadTestHooks.cs - TestLab hooks: does a lot of pumped tar slow the game down?

using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Drain;
using WaterAndTarPools.Core;
using Object = UnityEngine.Object;

namespace WaterAndTarPools.Testing;

/// <summary>
///     User 2026-12-23: "what happens if somebody drains a lot of tar? like 2k". Builds real stone tanks, pours the tar
///     through the mod's own pour path and compares the frame times before, during and after.
/// </summary>
internal static class TarLoadTestHooks
{
    private const string WallPrefab = "stone_wall_4x2";
    private const float TankSpacing = 14f; // farther than half a pool grid (12 m): every tank gets its own pool
    private const float TankHalf = 4f;
    private const float WallHalf = 2f;
    private const float WallRowHeight = 2f;
    private const float SunkInGround = 1f;
    private const float FirstTankDistance = 18f;
    private const float NozzleHeight = 6f;
    private const float StrokeSeconds = 0.25f; // a little more than the 0.2 s the mod allows per player
    private const float BigStroke = 30f; // the largest VolumePerStroke a server can set
    private const float SettleSeconds = 4f;
    private const float WatchSeconds = 5f;
    private const float MillisecondsPerSecond = 1000f;
    private const int TanksPerRow = 3;
    private const int WallRows = 3;
    private const int TankSides = 4;
    private const int QuarterTurn = 90;

    private static readonly List<GameObject> Walls = new();
    private static readonly List<Vector3> Tanks = new();
    private static Frames _before = new();
    private static Frames _during = new();
    private static Frames _after = new();
    private static bool _running;
    private static float _poured;

    /// Starts the test. Expected outcome: "started ..."; tarload.done turns true when it is over.
    [TestHook("waterandtarpools.tarload.start")]
    private static string Begin(int tanks, float volume)
    {
        string result = "no world or already running";
        if (!_running && Player.m_localPlayer != null && ZNetScene.instance != null)
        {
            _running = true;
            _poured = 0f;
            Plugin.Instance.RunCoroutine(Run(tanks, volume));
            result = $"started: {tanks} tank(s), {volume} m3";
        }

        ModLog.Info($"TarLoad: {result}");
        return result;
    }

    /// Is the test over?
    [TestHook("waterandtarpools.tarload.done")]
    private static bool Done()
    {
        bool done = !_running && _poured > 0f;
        ModLog.Verbose($"TarLoad.Done: returns {done} (poured {_poured})");
        return done;
    }

    /// The numbers: frame times before / during / after, pools and tar in the world.
    [TestHook("waterandtarpools.tarload.result")]
    private static string Result()
    {
        string result = $"poured {Number(_poured)} m3, {PoolCount()} pool(s) hold {Number(TarInWorld())} m3; frame " +
                        $"ms before {_before}, while pouring {_during}, after {_after}";
        ModLog.Info("TarLoad result: " + result);
        return result;
    }

    /// How many milliseconds a frame takes longer with the tar in the world than before it, in thousandths.
    [TestHook("waterandtarpools.tarload.extraMicroseconds")]
    private static int ExtraMicroseconds()
    {
        int extra = Mathf.RoundToInt((_after.Average - _before.Average) * MillisecondsPerSecond);
        ModLog.Info($"TarLoad: a frame takes {extra} us longer with the tar than before it");
        return extra;
    }

    /// Longest frame while pouring, in milliseconds.
    [TestHook("waterandtarpools.tarload.worstMs")]
    private static int WorstMs()
    {
        int worst = Mathf.RoundToInt(_during.Worst);
        ModLog.Info($"TarLoad: longest frame while pouring {worst} ms, before pouring {Number(_before.Worst)} ms");
        return worst;
    }

    /// How many pump pools there are now.
    [TestHook("waterandtarpools.tarload.pools")]
    private static int Pools()
    {
        int pools = PoolCount();
        ModLog.Info($"TarLoad: {pools} pump pool(s)");
        return pools;
    }

    /// Takes the tanks and the pump pools of the test out of the world again.
    [TestHook("waterandtarpools.tarload.clear")]
    private static string Clear()
    {
        int walls = 0;
        foreach (GameObject wall in Walls)
        {
            if (wall != null)
            {
                walls++;
                ZNetScene.instance.Destroy(wall);
            }
        }

        Walls.Clear();
        Tanks.Clear();
        int pools = 0;
        foreach (LiquidVolume v in new List<LiquidVolume>(TarPits.All))
        {
            if (v != null && TarPits.IsPumpPool(v))
            {
                pools++;
                ZNetScene.instance.Destroy(v.gameObject);
            }
        }

        string result = $"cleared {walls} wall(s), {pools} pool(s)";
        ModLog.Info("TarLoad: " + result);
        return result;
    }

    private static IEnumerator Run(int tanks, float volume)
    {
        float stroke = DrainTarPit.ModSettings.VolumePerStroke.Value;
        DrainTarPit.ModSettings.VolumePerStroke.Value = BigStroke;
        for (int i = 0; i < tanks; i++)
        {
            BuildTank(i);
            yield return null;
        }

        yield return new WaitForSeconds(SettleSeconds);
        _before = new Frames();
        yield return Watch(_before, WatchSeconds);
        _during = new Frames();
        int strokes = Mathf.CeilToInt(volume / BigStroke);
        for (int i = 0; i < strokes; i++)
        {
            TarPool.DepositAtNozzle(Tanks[i % tanks] + Vector3.up * NozzleHeight, Vector3.down, BigStroke);
            _poured += BigStroke;
            yield return Watch(_during, StrokeSeconds);
        }

        yield return new WaitForSeconds(SettleSeconds);
        _after = new Frames();
        yield return Watch(_after, WatchSeconds);
        DrainTarPit.ModSettings.VolumePerStroke.Value = stroke;
        _running = false;
        ModLog.Info($"TarLoad: over after {strokes} stroke(s) into {tanks} tank(s)");
    }

    private static IEnumerator Watch(Frames frames, float seconds)
    {
        float end = Time.unscaledTime + seconds;
        while (Time.unscaledTime < end)
        {
            yield return null;
            frames.Add(Time.unscaledDeltaTime * MillisecondsPerSecond);
        }
    }

    /// A square stone tank, 8 x 8 m from wall to wall, its lowest row in the ground.
    private static void BuildTank(int index)
    {
        Vector3 player = Player.m_localPlayer.transform.position;
        Vector3 centre = player + new Vector3((index % TanksPerRow - 1) * TankSpacing, 0f,
            FirstTankDistance + index / TanksPerRow * TankSpacing);
        centre.y = ZoneSystem.instance.GetGroundHeight(centre);
        Tanks.Add(centre);
        GameObject prefab = ZNetScene.instance.GetPrefab(WallPrefab);
        for (int side = 0; side < TankSides; side++)
        {
            Quaternion turn = Quaternion.Euler(0f, side * QuarterTurn, 0f);
            for (int row = 0; row < WallRows; row++)
            {
                float y = row * WallRowHeight - SunkInGround;
                Walls.Add(Object.Instantiate(prefab, centre + turn * new Vector3(-WallHalf, y, TankHalf), turn));
                Walls.Add(Object.Instantiate(prefab, centre + turn * new Vector3(WallHalf, y, TankHalf), turn));
            }
        }

        ModLog.Verbose($"TarLoad: tank {index} at {centre}, {Walls.Count} wall(s) so far");
    }

    private static int PoolCount()
    {
        int count = 0;
        foreach (LiquidVolume v in TarPits.All)
        {
            count += v != null && TarPits.IsPumpPool(v) ? 1 : 0;
        }

        ModLog.Verbose($"TarLoad.PoolCount: returns {count}");
        return count;
    }

    private static float TarInWorld()
    {
        float sum = 0f;
        foreach (LiquidVolume v in TarPits.All)
        {
            sum += v != null && TarPits.IsPumpPool(v) ? TarPits.TotalVolume(v) : 0f;
        }

        ModLog.Verbose($"TarLoad.TarInWorld: returns {sum}");
        return sum;
    }

    private static string Number(float value)
    {
        string number = value.ToString("0.0", CultureInfo.InvariantCulture);
        ModLog.Verbose($"TarLoad.Number: returns {number}");
        return number;
    }

    /// Frame times in milliseconds.
    private sealed class Frames
    {
        private int _count;
        private float _sum;

        internal float Worst { get; private set; }

        internal float Average => _count > 0 ? _sum / _count : 0f;

        internal void Add(float ms)
        {
            _count++;
            _sum += ms;
            Worst = Mathf.Max(Worst, ms);
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarLoad.Frames", 1d, $"TarLoad.Frames: {_count} frame(s), worst {Worst} ms");
            }
        }

        public override string ToString()
        {
            string text = Average.ToString("0.00", CultureInfo.InvariantCulture) + " (worst " + Number(Worst) + ")";
            return text;
        }
    }
}
