// TarPool.cs - Where the pumped liquid ends up. There is NO hole / pool model of our own: the liquid ...

using System;
using System.Collections.Generic;
using System.Reflection;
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
        EnsureLegacyPrefabs(scene, liquid, water);
        if (!water && _legacyTar2Prefab != null)
        {
            AddToScene(scene, named, _legacyTar2Prefab);
        }

        GameObject go = water ? _legacyWaterPrefab : _legacyTarPrefab;
        if (go != null)
        {
            AddToScene(scene, named, go);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.RegisterLegacy: returns, prefab={go} (liquid={liquid})");
        }
    }

    private static void EnsureLegacyPrefabs(ZNetScene scene, PumpLiquid liquid, bool water)
    {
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

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.EnsureLegacyPrefabs: water={_legacyWaterPrefab}, tar={_legacyTarPrefab}, " +
                           $"tar2={_legacyTar2Prefab}");
        }
    }

    private static void AddToScene(ZNetScene scene, Dictionary<int, GameObject> named, GameObject go)
    {
        if (!scene.m_prefabs.Contains(go))
        {
            scene.m_prefabs.Add(go);
        }

        named[go.name.GetStableHashCode()] = go;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.AddToScene: prefab {go.name} registered (named={named.Count})");
        }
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
        go.name = legacyName ?? PrefabNameFor(water, legacy);
        LiquidVolume lv = go.GetComponentInChildren<LiquidVolume>(true);
        // water pools use finer cells: the surface mesh ends at a grid point, so the gap between the liquid and a wall
        // is up to one cell wide
        float cell = !legacy ? ModSettings.LiquidCellSize.Value : CellScale;
        int width = GridWidthFor(legacyWidth, legacy, water, cell);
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

        Material tarMat = FirstTarMaterial(go);
        Material
            mat = PoolWater
                .ClearLook(tarMat); // the fallback look; PoolWater swaps in the game's ocean material once it is loaded
        ApplyLook(go, mat);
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

    private static Material FirstTarMaterial(GameObject go)
    {
        Material tarMat = null;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is ParticleSystemRenderer) && r.sharedMaterial != null)
            {
                tarMat = r.sharedMaterial;
                break;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.FirstTarMaterial: returns {tarMat} (prefab {go.name})");
        }

        return tarMat;
    }

    private static void ApplyLook(GameObject go, Material mat)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || mat == null)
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

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.ApplyLook: look {mat} applied to prefab {go.name}");
        }
    }

    /// [Drain] WaterFlow changed (the editor's slider, the config manager, the .cfg file): the water pools that exist
    /// and the prefabs for new ones get the new viscosity right away. A pouring boost that is running keeps its factor
    /// (TarPitFlow.SetBaseViscosity). Nothing happens before the first pool prefab was built.
    internal static void ApplyWaterFlow()
    {
        bool ready = _tarBaseVisc > 0f && FViscosity != null;
        if (ready)
        {
            float value = _tarBaseVisc * ModSettings.WaterFlow.Value;
            try
            {
                SetPrefabViscosity(value);
                SetPoolViscosity(value);
            }
            catch (Exception e)
            {
                ModLog.Warn("TarPool.ApplyWaterFlow: " + e.GetType().Name + ": " + e.Message);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.ApplyWaterFlow: ready={ready}, _tarBaseVisc={_tarBaseVisc}");
        }
    }

    private static void SetPrefabViscosity(float value)
    {
        foreach (GameObject p in new[] { _waterPrefab, _legacyWaterPrefab })
        {
            LiquidVolume plv = p != null ? p.GetComponentInChildren<LiquidVolume>(true) : null;
            if (plv != null)
            {
                FViscosity.SetValue(plv, value);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.SetPrefabViscosity: value={value}");
        }
    }

    private static void SetPoolViscosity(float value)
    {
        foreach (LiquidVolume v in TarPits.All)
        {
            if (v != null && v.m_liquidType == LiquidType.Water)
            {
                TarPitFlow.SetBaseViscosity(v, value);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.SetPoolViscosity: value={value}");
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

    private static string PrefabNameFor(bool water, bool legacy)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.PrefabNameFor(water={water}, legacy={legacy})");
        }

        if (water)
        {
            var prefabNameFor = legacy ? LegacyWaterPrefabName : WaterPrefabName;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPool.PrefabNameFor: returns {prefabNameFor}");
            }

            return prefabNameFor;
        }

        var prefabNameFor2 = legacy ? LegacyTarPrefabName : PrefabName;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.PrefabNameFor: returns {prefabNameFor2}");
        }

        return prefabNameFor2;
    }

    private static int GridWidthFor(int legacyWidth, bool legacy, bool water, float cell)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"TarPool.GridWidthFor(legacyWidth={legacyWidth}, legacy={legacy}, water={water}, cell={cell})");
        }

        if (legacyWidth > 0)
        {
            var gridWidthFor = legacyWidth;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPool.GridWidthFor: returns {gridWidthFor}");
            }

            return gridWidthFor;
        }

        if (legacy)
        {
            var gridWidthFor2 = water ? 48 : LegacyTarGridWidth;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPool.GridWidthFor: returns {gridWidthFor2}");
            }

            return gridWidthFor2;
        }

        var gridWidthFor3 = Mathf.Clamp(Mathf.RoundToInt(ModSettings.WaterPoolSize.Value / cell), 16, 128);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.GridWidthFor: returns {gridWidthFor3}");
        }

        return gridWidthFor3;
    }
}
