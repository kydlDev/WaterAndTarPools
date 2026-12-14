// TarPool.cs - Where the pumped liquid ends up. There is NO hole / pool model of our own: the liquid ...

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using DrainTarPit.Building;
using DrainTarPit.Drain;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;
using WaterAndTarPools.Visuals;
using Object = UnityEngine.Object;

namespace WaterAndTarPools.Drain;

/// <summary>
///     Where the pumped liquid ends up. There is NO hole / pool model of our own: the liquid is poured into a real
///     vanilla LiquidVolume (the same component the world's tar pits use), so it is physical - a mesh surface, the
///     liquid trigger that slows / floats players, saved in the world, pumpable again with the strainer. Tar and water
///     use the same machinery. From the IL of assembly_valheim.dll: LiquidVolume's simulation never reads m_liquidType
///     (only the constructor writes it); the type is read by LiquidSurface (GetLiquidType) and handed to Character /
///     Floating.SetLiquidLevel, where Water sets m_waterLevel and Tar sets m_tarLevel. So a water pool is a tar volume
///     whose type is Water, whose material is water and whose viscosity is lower (it runs more freely).
///     1) Every time the game scene is created (ZNetScene.Awake postfix) runtime clones of a vanilla tar volume prefab
///     are registered as `DTP_TarPool`, `DTP_WaterPool2` (and `DTP_WaterPool`, the older coarse-grid one, only so saved
///     pools keep loading)
///     (found in ZNetScene.m_prefabs: the prefab 'TarLiquid', or any prefab with a Tar LiquidVolume;
///     the grids are smaller, empty). Nothing is shipped in the asset bundle for them. (0.6.1 did this from the main
///     menu, where ZNetScene does not exist yet -> nothing was ever found.)
///     2) Every stroke the point where the nozzle stream lands is worked out (same exit speed / gravity arc as the
///     visible stream).
///     3) If a volume of that liquid (a vanilla pit or one of ours) already covers that point, the liquid goes into it;
///     otherwise a new pool is spawned there, its origin at rim height so its ground-height rays see a hole dug with
///     the pickaxe.
///     4) The owner of the volume raises the liquid in the basin around the landing point (TarPitDeposit.DepositLocal).
///     The game's own simulation does the rest. What does not fit runs over the lowest point of the rim; what reaches
///     the edge of the grid while the ground goes on downhill (a long moat) continues into the next pool (Continue).
/// </summary>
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
internal static partial class TarPool
{
    private const float Number4 = 4f;

    private const double Number2 = 2d;
    private const float Number3 = 3f;
    private const float Number0p01 = 0.01f;
    private const float Number0p05 = 0.05f;
    private const float Number2p5 = 2.5f;
    private const int Number8 = 8;
    private const float Number0p3 = 0.3f;
    private const float Epsilon0p0001 = 1e-4f;
    private const int Number250 = 250;
    private const int Number25 = 25;
    private const float Number1000000 = 1000000f;

    internal const string
        PrefabName = "DTP_TarPool3"; // like water: 0.25 m cells over 24 m (user, 2026-10-20: finer edge along walls)

    internal const string
        LegacyTar2PrefabName = "DTP_TarPool2"; // 48x48 x 0.5 m (24 m), made for a few hours on 2026-10-20

    internal const string
        LegacyTarPrefabName = "DTP_TarPool"; // 32x32 (16 m): pools saved by older versions keep loading with this one

    internal const string WaterPrefabName = "DTP_WaterPool2";

    internal const string
        LegacyWaterPrefabName =
            "DTP_WaterPool"; // 0.5 m cells, 48x48: pools saved by older versions keep loading with this one

    internal const string
        ZPool = TarPits.ZPool,
        ZPoolOld = TarPits.ZPoolOld; // ZDO flag on our own volumes (no self-refill)

    private const int TarGridWidth = 48, LegacyTarGridWidth = 32;
    private const float CellScale = 0.5f;
    private const float MaxDepth = 12f;
    internal const int MaxRunoffHops = 6; // pools in a row that one stroke may continue into

    private const string VanillaPitName = "TarLiquid";
    private static readonly FieldInfo FNamedPrefabs = AccessTools.Field(typeof(ZNetScene), "m_namedPrefabs");
    private static readonly FieldInfo FViscosity = AccessTools.Field(typeof(LiquidVolume), "m_viscocity");

    private static GameObject _prefab; // the tar clone (lives in an inactive container, survives scene changes)
    private static GameObject _waterPrefab; // the water clone

    private static GameObject
        _legacyWaterPrefab,
        _legacyTarPrefab,
        _legacyTar2Prefab; // the clones older worlds were saved with (Legacy*PrefabName)

    private static GameObject _container;

    // --- live water flow
    // ----------------------------------------------------------------------------------------------------
    private static float
        _tarBaseVisc; // the vanilla tar viscosity the water pools are derived from (water = this x [Drain] WaterFlow)

    // --- landing point of the stream ---------------------------------------------------------------------------------
    private static readonly RaycastHit[] LandHits = new RaycastHit[16];

    private static GameObject Get(PumpLiquid liquid)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPool.Get", Number2, $"TarPool.Get(liquid={liquid})");
        }

        return liquid == PumpLiquid.Water ? _waterPrefab : _prefab;
    }

    /// Builds the pool prefabs once and (re)registers them in this ZNetScene so the game can spawn them and re-create
    /// them from the saved ZDOs. Both are always registered (even when depositing is switched off in the config) so
    /// pools that are already in the world keep loading.
    private static void RegisterIn(ZNetScene scene)
    {
        if (scene == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPool.RegisterIn: returns (line 103) - inputs (scene={scene})");
            }

            return;
        }

        try
        {
            Dictionary<int, GameObject> named = FNamedPrefabs != null
                ? FNamedPrefabs.GetValue(scene) as Dictionary<int, GameObject>
                : null;
            if (named == null)
            {
                ModLog.Warn(
                    $"TarPool: ZNetScene.m_namedPrefabs not found (field known={FNamedPrefabs != null}) - the pumped " +
                    $"liquid cannot be deposited.");
                return;
            }

            RegisterOne(scene, named, PumpLiquid.Tar);
            RegisterOne(scene, named, PumpLiquid.Water);
            RegisterLegacy(scene, named, PumpLiquid.Water);
            RegisterLegacy(scene, named, PumpLiquid.Tar);
        }
        catch (Exception e)
        {
            ModLog.Error("TarPool.RegisterIn failed: " + e);
        }
    }

    private static void RegisterOne(ZNetScene scene, Dictionary<int, GameObject> named, PumpLiquid liquid)
    {
        GameObject go = Get(liquid);
        if (go == null)
        {
            go = BuildPrefab(scene, liquid);
            if (liquid == PumpLiquid.Water)
            {
                _waterPrefab = go;
            }
            else
            {
                _prefab = go;
            }
        }

        if (go == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"TarPool.RegisterOne: returns (line 154) - inputs (scene={scene}, named={named}, " +
                    $"liquid={liquid})");
            }

            return;
        }

        if (!scene.m_prefabs.Contains(go))
        {
            scene.m_prefabs.Add(go);
        }

        named[go.name.GetStableHashCode()] = go;
        ModLog.Verbose("TarPool: '" + go.name + "' registered in the ZNetScene.");
    }

    private static void RegisterLegacy(ZNetScene scene, Dictionary<int, GameObject> named, PumpLiquid liquid)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.RegisterLegacy(scene={scene}, named={named}, liquid={liquid})");
        }

        bool water = liquid == PumpLiquid.Water;
        if (water && _legacyWaterPrefab == null)
        {
            _legacyWaterPrefab = BuildPrefab(scene, liquid, true);
        }

        if (!water && _legacyTarPrefab == null)
        {
            _legacyTarPrefab = BuildPrefab(scene, liquid, true);
        }

        if (!water && _legacyTar2Prefab == null)
        {
            _legacyTar2Prefab = BuildPrefab(scene, liquid, true, LegacyTar2PrefabName, TarGridWidth);
        }

        if (!water && _legacyTar2Prefab != null)
        {
            if (!scene.m_prefabs.Contains(_legacyTar2Prefab))
            {
                scene.m_prefabs.Add(_legacyTar2Prefab);
            }

            named[_legacyTar2Prefab.name.GetStableHashCode()] = _legacyTar2Prefab;
        }

        GameObject go = water ? _legacyWaterPrefab : _legacyTarPrefab;
        if (go == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"TarPool.RegisterLegacy: returns (line 208) - inputs (scene={scene}, named={named}, " +
                    $"liquid={liquid})");
            }

            return;
        }

        if (!scene.m_prefabs.Contains(go))
        {
            scene.m_prefabs.Add(go);
        }

        named[go.name.GetStableHashCode()] = go;
    }

    private static GameObject BuildPrefab(ZNetScene scene, PumpLiquid liquid, bool legacy = false,
        string legacyName = null, int legacyWidth = 0)
    {
        bool water = liquid == PumpLiquid.Water;
        GameObject source = FindVanillaTarVolume(scene);
        if (source == null)
        {
            ModLog.Warn(
                $"TarPool: no vanilla tar LiquidVolume prefab found for {liquid} - the pumped liquid cannot be " +
                $"deposited (it only pours out visually).");
            LogCandidates(scene);
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"TarPool.BuildPrefab: returns null (line 238) - inputs (scene={scene}, liquid={liquid}, " +
                        $"legacy={legacy}, legacyName={legacyName}, legacyWidth={legacyWidth})");
                }

                return null;
            }
        }

        if (_container == null)
        {
            _container = new GameObject("DTP_PrefabContainer");
            _container.SetActive(false); // clones below never run Awake / create a ZDO
            Object.DontDestroyOnLoad(_container);
        }

        GameObject go = Object.Instantiate(source, _container.transform, false);
        go.name = legacyName ?? (water ? legacy ? LegacyWaterPrefabName : WaterPrefabName :
            legacy ? LegacyTarPrefabName : PrefabName);
        LiquidVolume lv = go.GetComponentInChildren<LiquidVolume>(true);
        // water pools use finer cells: the surface mesh ends at a grid point, so the gap between the liquid and a wall
        // is up to one cell wide
        float cell = !legacy ? ModSettings.LiquidCellSize.Value : CellScale;
        int width = legacyWidth > 0 ? legacyWidth :
            legacy ? water ? 48 : LegacyTarGridWidth :
            Mathf.Clamp(Mathf.RoundToInt(ModSettings.WaterPoolSize.Value / cell), 16, 128);
        Set(lv, "m_width", width);
        Set(lv, "m_scale", cell);
        Set(lv, "m_maxDepth", MaxDepth);
        Set(lv, "m_initialVolume", 0f); // starts empty: only pumped liquid goes in
        ZNetView nv = go.GetComponent<ZNetView>();
        if (nv != null)
        {
            nv.m_persistent = true;
        }

        if (water)
        {
            MakeWater(go, lv);
        }

        ModLog.Info("TarPool: '" + go.name + "' registered (clone of vanilla '" + source.name + "', " + width + "x" +
                    width + " cells of " + cell + " m).");
        return go;
    }

    // --- water ------------------------------------------------------------------------------------------------------
    /// Turns the tar clone into a water volume: liquid type Water (LiquidSurface hands that type to
    /// Character.SetLiquidLevel -> m_waterLevel, so players swim and items float instead of getting tarred), a
    /// freer-flowing simulation, a water look, and none of the tar bubbles / sounds.
    private static void MakeWater(GameObject go, LiquidVolume lv)
    {
        lv.m_liquidType = LiquidType.Water;
        try
        {
            if (FViscosity != null)
            {
                float v = (float)FViscosity.GetValue(lv);
                if (v > 0f)
                {
                    _tarBaseVisc = v;
                    FViscosity.SetValue(lv, v * ModSettings.WaterFlow.Value);
                } // flow between cells grows with sqrt(viscosity)
            }

            Set(lv, "m_randomEffectInterval", Number1000000); // the tar's random bubble effects
            Set(lv, "m_castShadow", false);
        }
        catch (Exception e)
        {
            ModLog.Warn("TarPool: water tuning failed: " + e.Message);
        }

        Material tarMat = null;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is ParticleSystemRenderer) && r.sharedMaterial != null)
            {
                tarMat = r.sharedMaterial;
                break;
            }
        }

        Material
            mat = PoolWater
                .ClearLook(tarMat); // the fallback look; PoolWater swaps in the game's ocean material once it is loaded
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer)
            {
                continue;
            }

            if (mat == null)
            {
                continue;
            }

            var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int i = 0; i < mats.Length; i++)
            {
                mats[i] = mat;
            }

            r.sharedMaterials = mats;
        }

        foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (!HostsLiquid(ps.gameObject))
            {
                ps.gameObject.SetActive(false);
            }
        }

        foreach (ZSFX z in go.GetComponentsInChildren<ZSFX>(true))
        {
            Quiet(z.gameObject, z);
        }

        foreach (AudioSource a in go.GetComponentsInChildren<AudioSource>(true))
        {
            Quiet(a.gameObject, a);
        }
    }

    /// [Drain] WaterFlow changed (the editor's slider, the config manager, the .cfg file): the water pools that exist
    /// and the prefabs for new ones get the new viscosity right away. A pouring boost that is running keeps its factor
    /// (TarPitFlow.SetBaseViscosity). Nothing happens before the first pool prefab was built.
    internal static void ApplyWaterFlow()
    {
        if (_tarBaseVisc <= 0f || FViscosity == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"TarPool.ApplyWaterFlow: returns (line 373) - when _tarBaseVisc <= 0f || FViscosity == null: " +
                    $"_tarBaseVisc={_tarBaseVisc}, FViscosity={FViscosity}");
            }

            return;
        }

        float value = _tarBaseVisc * ModSettings.WaterFlow.Value;
        try
        {
            foreach (GameObject p in new[] { _waterPrefab, _legacyWaterPrefab })
            {
                LiquidVolume plv = p != null ? p.GetComponentInChildren<LiquidVolume>(true) : null;
                if (plv != null)
                {
                    FViscosity.SetValue(plv, value);
                }
            }

            foreach (LiquidVolume v in TarPits.All)
            {
                if (v != null && v.m_liquidType == LiquidType.Water)
                {
                    TarPitFlow.SetBaseViscosity(v, value);
                }
            }
        }
        catch (Exception e)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn("TarPool.ApplyWaterFlow: " + e.Message);
            }
        }
    }

    // switches a tar-only effect off without touching the objects that carry the liquid itself
    private static void Quiet(GameObject host, Behaviour b)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.Quiet(host={host}, b={b})");
        }

        if (HostsLiquid(host))
        {
            b.enabled = false;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"TarPool.Quiet: returns (line 423) - inputs (host={host}, b={b})");
                }

                return;
            }
        }

        host.SetActive(false);
    }

    private static bool HostsLiquid(GameObject host)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.HostsLiquid(host={host})");
        }

        {
            bool hostsLiquid = host.GetComponent<LiquidVolume>() != null ||
                               host.GetComponent<LiquidSurface>() != null || host.GetComponent<MeshRenderer>() != null;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPool.HostsLiquid: returns {hostsLiquid} (line 445)");
            }

            return hostsLiquid;
        }
    }

    // diagnostics for the next log when nothing was found
    private static void LogCandidates(ZNetScene scene)
    {
        int n = 0;
        foreach (GameObject p in scene.m_prefabs)
        {
            if (p == null)
            {
                continue;
            }

            LiquidVolume lv = p.GetComponentInChildren<LiquidVolume>(true);
            bool tarName = p.name.IndexOf("tar", StringComparison.OrdinalIgnoreCase) >= 0;
            if (lv == null && !tarName)
            {
                continue;
            }

            if (++n > Number25)
            {
                ModLog.Info($"TarPool: ... more candidates not listed (the first 25 of at least {n} were shown)");
                break;
            }

            ModLog.Info("TarPool: candidate '" + p.name + "' LiquidVolume=" +
                        (lv != null ? lv.m_liquidType.ToString() : "none") + " ZNetView=" +
                        (p.GetComponent<ZNetView>() != null));
        }
    }

    private static void Set(object o, string field, object value)
    {
        FieldInfo f = AccessTools.Field(o.GetType(), field);
        if (f == null)
        {
            ModLog.Warn("TarPool: LiquidVolume has no field " + field);
            return;
        }

        f.SetValue(o, Convert.ChangeType(value, f.FieldType));
    }

    // a game prefab with a ZNetView on its root and a tar LiquidVolume (on the root or below it), so cloning it gives
    // just the liquid, not a whole location. The vanilla pit prefab 'TarLiquid' wins.
    private static GameObject FindVanillaTarVolume(ZNetScene scene)
    {
        GameObject best = null;
        foreach (GameObject p in scene.m_prefabs)
        {
            if (p == null)
            {
                continue;
            }

            LiquidVolume lv = p.GetComponentInChildren<LiquidVolume>(true);
            if (lv == null || lv.m_liquidType != LiquidType.Tar || p.GetComponent<ZNetView>() == null)
            {
                continue;
            }

            if (p.name.StartsWith("DTP_TarPool") || p.name.StartsWith("DTP_WaterPool"))
            {
                continue; // our own clones (a second ZNetScene.Awake)
            }

            ModLog.Verbose("TarPool: tar volume prefab candidate '" + p.name + "'");
            if (p.name == VanillaPitName)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPool.FindVanillaTarVolume:520", Number2,
                        $"TarPool.FindVanillaTarVolume: returns {p} (line 520) - inputs (scene={scene})");
                }

                return p;
            }

            if (best == null)
            {
                best = p;
            }
        }

        {
            GameObject findVanillaTarVolume = best;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPool.FindVanillaTarVolume: returns {findVanillaTarVolume} (line 533)");
            }

            return findVanillaTarVolume;
        }
    }

    // ReSharper disable Unity.PerformanceAnalysis
    /// Follows the stream from the nozzle (exit speed NozzlePressure along dir, gravity) until it hits ground. `time` =
    /// flight time.
    private static Vector3 Landing(Vector3 pos, Vector3 dir, out float time)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.Landing(pos={pos}, dir={dir})");
        }

        Vector3 v = dir.normalized * Mathf.Max(0.5f, DrainTarPit.ModSettings.NozzlePressure.Value),
            p = pos,
            g = new(0f, -9.81f, 0f);
        const float dt = 0.02f;
        time = 0f;
        for (int i = 0; i < Number250; i++)
        {
            Vector3 np = p + v * dt + g * (0.5f * dt * dt);
            Vector3 seg = np - p;
            float len = seg.magnitude;
            if (len > Epsilon0p0001)
            {
                int cnt = Physics.RaycastNonAlloc(p, seg / len, LandHits, len, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                Vector3 hp = Vector3.zero;
                for (int k = 0; k < cnt; k++)
                {
                    RaycastHit h = LandHits[k];
                    if (h.collider == null || h.distance >= best)
                    {
                        continue;
                    }

                    if (h.collider.GetComponentInParent<DtpPiece>() != null ||
                        h.collider.GetComponentInParent<Character>() != null)
                    {
                        continue;
                    }

                    if (h.normal.y < Number0p3)
                    {
                        continue;
                    }

                    best = h.distance;
                    hp = h.point;
                }

                if (best < float.MaxValue)
                {
                    time += dt * (best / len);
                    {
                        Vector3 landingResult = hp;
                        if (RuleLog.IsOn())
                        {
                            ModLog.Verbose($"TarPool.Landing: returns {landingResult} (line 595)");
                        }

                        return landingResult;
                    }
                }
            }

            v += g * dt;
            p = np;
            time += dt;
        }

        if (ZoneSystem.instance != null)
        {
            p.y = ZoneSystem.instance.GetGroundHeight(p);
        }

        {
            Vector3 landingValue = p;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPool.Landing: returns {landingValue} (line 617)");
            }

            return landingValue;
        }
    }

    // highest ground around the landing point = the rim; the pool's origin sits there so its rays (MaxDepth up, 2 x
    // MaxDepth down) see the hole
    private static float RimHeight(Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPool.RimHeight", Number2, $"TarPool.RimHeight(p={p})");
        }

        if (ZoneSystem.instance == null)
        {
            float rimHeight = p.y;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPool.RimHeight:638", Number2, $"TarPool.RimHeight: returns {rimHeight} (line 638)");
            }

            return rimHeight;
        }

        float top = ZoneSystem.instance.GetGroundHeight(p);
        for (int i = 0; i < Number8; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            top = Mathf.Max(top,
                ZoneSystem.instance.GetGroundHeight(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Number2p5));
        }

        {
            float rimHeightResult = top + 0.2f;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPool.RimHeight:656", Number2,
                    $"TarPool.RimHeight: returns {rimHeightResult} (line 656)");
            }

            return rimHeightResult;
        }
    }

    // --- deposit
    // ------------------------------------------------------------------------------------------------------
    /// Called on the pumping client with the volume that really left the source. The liquid arrives when the stream
    /// lands.
    internal static void DepositAtNozzle(Vector3 at, Vector3 dir, float volume, PumpLiquid liquid = PumpLiquid.Tar)
    {
        if (volume <= 0f || Plugin.Instance == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"TarPool.DepositAtNozzle: returns (line 674) - inputs (at={at}, dir={dir}, volume={volume}, " +
                    $"liquid={liquid})");
            }

            return;
        }

        try
        {
            float flight;
            Vector3 land = Landing(at, dir, out flight);
            Plugin.Instance.RunCoroutine(DepositAfter(flight, land, volume, liquid));
        }
        catch (Exception e)
        {
            ModLog.Warn("TarPool deposit failed: " + e.Message);
        }
    }

    private static IEnumerator DepositAfter(float delay, Vector3 land, float volume, PumpLiquid liquid)
    {
        yield return new WaitForSeconds(Mathf.Clamp(delay, 0f, Number3));
        try
        {
            if (liquid == PumpLiquid.Water)
            {
                float depth, surface;
                if (Liquids.WaterDepthAt(land, out depth, out surface))
                {
                    yield break; // lands in the sea / a lake: it just joins it
                }
            }

            LiquidVolume target = FindVolume(land, liquid);
            bool made = target == null;
            if (made)
            {
                target = Spawn(land, liquid);
            }

            if (target == null)
            {
                yield break;
            }

            ModLog.Verbose("TarPool: deposit " + volume.ToString("0.000", CultureInfo.InvariantCulture) + " m3 at " +
                           land.ToString("0.00") +
                           " into " + TarPoolDiagnostics.DescribeVolume(target) +
                           (made ? " (new pool)" : " (existing pool)"));
            TarPitDeposit.RequestDeposit(target, land, volume);
        }
        catch (Exception e)
        {
            ModLog.Warn("TarPool deposit failed: " + e.Message);
        }
    }

    internal static LiquidVolume FindVolume(Vector3 p, PumpLiquid liquid)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPool.FindVolume", Number2, $"TarPool.FindVolume(p={p}, liquid={liquid})");
        }

        return PoolTarget.Find(p, liquid);
    }

    internal static LiquidVolume Spawn(Vector3 land, PumpLiquid liquid)
    {
        GameObject prefab = Get(liquid);
        if (prefab == null || ZNetScene.instance == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPool.Spawn:368", Number2,
                    $"TarPool.Spawn: returns null (line 745) - inputs (land={land}, liquid={liquid})");
            }

            return null;
        }

        var pos = new Vector3(land.x, RimHeight(land), land.z);
        GameObject go = Object.Instantiate(prefab, pos, Quaternion.identity);
        LiquidVolume lv = go.GetComponentInChildren<LiquidVolume>(true);
        if (lv == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPool.Spawn:372", Number2,
                    $"TarPool.Spawn: returns null (line 759) - inputs (land={land}, liquid={liquid})");
            }

            return null;
        }

        TarPits.MarkPool(lv);
        ModLog.Verbose("TarPool: new " + liquid + " pool at " + pos.ToString("0.0"));
        return lv;
    }

    // --- runoff into the next pool
    // --------------------------------------------------------------------------------------
    /// Runs on the owner of `from`. The liquid reached the edge of from's grid and the ground goes on downhill there (a
    /// long moat, a ditch, a slope): the rest `volume` (m3) is poured into the pool beyond the edge, which is made if
    /// it does not exist yet. `hop` counts the pools in a row, so a stroke can never spread over the whole map. Returns
    /// true when the liquid was handed to the next pool (counted as 'nextPool' in the stroke accounting), false when it
    /// was discarded. `origin` = where the player's stroke landed, `prevAt` = where it landed in `from`. User
    /// (2026-10-20, D-029): overflow runs down to the low point and collects there, but only within MaxRunoffDistance
    /// of the pool it came from; it never flows back towards it (two pools on a slope used to hand it back and forth
    /// until the hop limit); reaching the sea / a river (ground under the water level) ends it there. false = the rest
    /// vanishes at the ground (booked as edgeDiscarded).
    internal static bool Continue(LiquidVolume from, Vector3 edge, float volume, int hop, Vector3 origin,
        Vector3 prevAt)
    {
        if (from == null || volume < Number0p05 || hop > MaxRunoffHops || ZNetScene.instance == null ||
            !ModSettings.PoolRunoff.Value)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPool.Continue:405", Number2,
                    $"TarPool.Continue: returns false (line 789) - inputs (from={from}, edge={edge}, " +
                    $"volume={volume}, hop={hop}, origin={origin}, prevAt={prevAt})");
            }

            return false;
        }

        try
        {
            PumpLiquid liquid = TarPits.LiquidOf(from);
            Vector3 o = from.transform.position;
            var dir = new Vector3(edge.x - o.x, 0f, edge.z - o.z);
            if (dir.sqrMagnitude < Number0p01)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPool.Continue:411", Number2,
                        $"TarPool.Continue: returns false (line 806) - inputs (from={from}, edge={edge}, " +
                        $"volume={volume}, hop={hop}, origin={origin}, prevAt={prevAt})");
                }

                return false;
            }

            dir.Normalize();
            Vector3 into = edge + dir * 1.5f; // lands just beyond the edge
            string why;
            if (!RunoffRules.Allowed(into, origin, prevAt, out why))
            {
                ModLog.Verbose("TarPool: runoff " + why);
                return false;
            }

            LiquidVolume target = FindVolume(into, liquid);
            if (target == null)
            {
                GameObject prefab = Get(liquid);
                LiquidVolume plv = prefab != null ? prefab.GetComponentInChildren<LiquidVolume>(true) : null;
                if (plv == null)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("TarPool.Continue:421", Number2,
                            $"TarPool.Continue: returns false (line 832) - inputs (from={from}, edge={edge}, " +
                            $"volume={volume}, hop={hop}, origin={origin}, prevAt={prevAt})");
                    }

                    return false;
                }

                float half = plv.m_width * plv.m_scale * 0.5f;
                target = Spawn(edge + dir * Mathf.Max(Number3, half - Number4),
                    liquid); // the new grid covers the edge point with 4 m to spare
                RunoffCleanup.MarkRunoff(target); // removed again if it keeps (almost) nothing
            }

            if (target == null || target == from)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPool.Continue:426", Number2,
                        $"TarPool.Continue: returns false (line 850) - inputs (from={from}, edge={edge}, " +
                        $"volume={volume}, hop={hop}, origin={origin}, prevAt={prevAt})");
                }

                return false;
            }

            ModLog.Verbose("TarPool: " + volume.ToString("0.00", CultureInfo.InvariantCulture) + " m3 continues from " +
                           TarPoolDiagnostics.DescribeVolume(from) +
                           " into next pool " + TarPoolDiagnostics.DescribeVolume(target) + " (hop " + hop + ")");
            TarPitDeposit.RequestDeposit(target, into, volume, hop, origin);
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPool.Continue:430", Number2,
                        $"TarPool.Continue: returns true (line 865) - inputs (from={from}, edge={edge}, " +
                        $"volume={volume}, hop={hop}, origin={origin}, prevAt={prevAt})");
                }

                return true;
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("TarPool runoff failed: " + e.Message);
            return false;
        }
    }
}
