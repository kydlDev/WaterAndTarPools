// ModSettings.cs - The WaterAndTarPools config (T-069, user's config review 2026-10-21) and its fixed ...

using System.Collections;
using System.Reflection;
using BepInEx.Configuration;
using DrainTarPit;
using HarmonyLib;
using KydlCore.Common;
using WaterAndTarPools.Core;
using WaterAndTarPools.Drain;
using WaterAndTarPools.Signs;
using WaterAndTarPools.Visuals;

namespace WaterAndTarPools;

/// <summary>
///     The WaterAndTarPools config (T-069, user's config review 2026-10-21) and its fixed values (Tunable: not in the
///     file, the user's KydlTools mod can change them for testing). The values DrainTarPit itself needs for water
///     (AllowWater, MinWaterDepth, the splash, the water slug) are DrainTarPit Tunables and are set from here (Sync),
///     so DrainTarPit works the same with or without this mod.
/// </summary>
internal static class ModSettings
{
    private const float DefaultDepthLook = 0.15f;
    private const float DefaultWaterFlow = 4f;
    private const float DefaultCellSize = 0.25f;
    private const float DefaultPoolSize = 24f;
    private const float DefaultJumpHeight = 2f;
    private const int DefaultJumpPresses = 3;
    private const float DefaultMinWaterDepth = 0.3f;
    private const float DefaultEffectsVolume = 0.6f;
    private const int SectionKeyPair = 2;

    // --- fixed values (Tunables)
    // -------------------------------------------------------------------------------------------------
    internal static readonly Tunable<WaterStyleOption> WaterStyle = new("Visuals", "WaterStyle", WaterStyleOption.Game,
        "Water style of pools when no admin world style and no personal style is set.");

    internal static readonly Tunable<bool> PoolMeshFix = new("Visuals", "PoolMeshFix", true,
        "Dry grid points near the water are put at the water level (no water sheet hanging on the walls).");

    internal static readonly Tunable<int> PoolMeshReach = new("Visuals", "PoolMeshReach", 6, 1, 20,
        "PoolMeshFix: how many grid cells away from a wet point a dry point is still put at the water level.");

    internal static readonly Tunable<float> SignBoardBrightness = new("Visuals", "SignBoardBrightness", 1.5f, 0.1f, 4f,
        "Pool sign: brightness of the wooden board.");

    internal static readonly Tunable<float> SignTextBrightness = new("Visuals", "SignTextBrightness", 1.2f, 0.1f, 4f,
        "Pool sign: brightness of the name's colours.");

    internal static readonly Tunable<float> PoolFilmDepth = new("Pools", "PoolFilmDepth", 0.05f, 0f, 1f,
        "Depth (m) below which liquid counts as a thin film for PoolShedFilm.");

    // [General]
    internal static ConfigEntry<bool> EnableMod { get; private set; }
    internal static ConfigEntry<bool> DepositTar { get; private set; }

    internal static ConfigEntry<bool> DepositWater { get; private set; }

    // [DebugLog]
    internal static ConfigEntry<bool> DebugLog { get; private set; }

    // [Effects]
    internal static ConfigEntry<bool> EffectsEnable { get; private set; }
    internal static ConfigEntry<float> EffectsVolume { get; private set; }
    internal static ConfigEntry<bool> WaterSplashSound { get; private set; }

    internal static ConfigEntry<bool> WaterSlugFlow { get; private set; }

    // [Pools]
    internal static ConfigEntry<bool> PoolsEnable { get; private set; }
    internal static ConfigEntry<float> MinWaterDepth { get; private set; }
    internal static ConfigEntry<bool> PoolWalls { get; private set; }
    internal static ConfigEntry<bool> PoolOverflow { get; private set; }
    internal static ConfigEntry<bool> PoolRimDisappear { get; private set; }
    internal static ConfigEntry<bool> PoolRunoff { get; private set; }
    internal static ConfigEntry<bool> PoolShedFilm { get; private set; }
    internal static ConfigEntry<bool> PoolFilmEvaporates { get; private set; }
    internal static ConfigEntry<bool> PoolFishStayIn { get; private set; }
    internal static ConfigEntry<bool> PoolJumpBoost { get; private set; }
    internal static ConfigEntry<int> PoolJumpPresses { get; private set; }
    internal static ConfigEntry<float> PoolJumpHeight { get; private set; }
    internal static ConfigEntry<float> LiquidCellSize { get; private set; }
    internal static ConfigEntry<float> WaterFlow { get; private set; }

    internal static ConfigEntry<float> WaterPoolSize { get; private set; }

    // [Visuals]
    internal static ConfigEntry<bool> VisualsEnable { get; private set; }
    internal static ConfigEntry<float> WaterDepthLook { get; private set; }

    /// Is the mod on? Both this mod's [General] Enable Mod and DrainTarPit's (pools need the pump).
    internal static bool On => (EnableMod == null || EnableMod.Value) && DrainTarPit.ModSettings.On;

    /// Are the pools on? The mod is on and [Pools] Enable is on (pool deposits, the pool sign menu, fish that stay in,
    /// the jump boost).
    internal static bool PoolsOn => On && (PoolsEnable == null || PoolsEnable.Value);

    /// The value the player had in an entry that moved (still in the file as an orphan before DropRemoved deletes it):
    /// the first of the given (section, key, section, key, ...) pairs that holds a bool; true when there is none.
    private static bool Old(ConfigFile c, params string[] sectionAndKey)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.Old(c={c})");
        }

        // OrphanedEntries is not a public member of every BepInEx 5 build (ConfigTools.DropRemoved reaches it the same
        // way)
        PropertyInfo orphans = AccessTools.Property(typeof(ConfigFile), "OrphanedEntries");
        IDictionary dict = orphans != null ? orphans.GetValue(c, null) as IDictionary : null;
        for (int i = 0; dict != null && i + 1 < sectionAndKey.Length; i += SectionKeyPair)
        {
            var def = new ConfigDefinition(sectionAndKey[i], sectionAndKey[i + 1]);
            bool b;
            if (dict.Contains(def) && bool.TryParse((dict[def] as string ?? "").Trim(), out b))
            {
                {
                    bool old = b;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Verbose($"ModSettings.Old: returns {old} (line 84)");
                    }

                    return old;
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ModSettings.Old: returns true (line 88) - inputs (c={c})");
            }

            return true;
        }
    }

    internal static void Bind(ConfigFile c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.Bind: binding every section of {c.ConfigFilePath}");
        }

        BindGeneral(c);
        BindEffects(c);
        BindPools(c);
        BindVisuals(c);
        HookChanges();
    }

    private static void BindGeneral(ConfigFile c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.BindGeneral: binding into {c.ConfigFilePath}");
        }

        EnableMod = c.Bind("General", "Enable Mod", Old(c, "General", "Enable mod", "General", "EnableAll"),
            ConfigOrder.First(
                "Switches the whole mod on / off while playing. Off: pumped liquid only pours out visually, no water " +
                "pumping, no pool menus or sign editing, fish and the jump boost are left to the game. Pools already " +
                "in the world stay."));
        DepositTar = c.Bind("General", "Tar Storage", Old(c, "General", "DepositTar"),
            "Pumped tar is poured into a real tar pool where the stream from the nozzle lands: it fills the lowest " +
            "basin around that point (a hole dug with the pickaxe, a dip enclosed by walls) up to its rim. The pool " +
            "slows players, is saved in the world and can be pumped again. Off = the tar only pours out visually.");
        DepositWater = c.Bind("General", "Water Storage", Old(c, "General", "DepositWater"),
            "Pumped water is poured into a real water pool where the stream from the nozzle lands (a hole, a moat, a " +
            "dip enclosed by walls), saved in the world and pumpable again. Water that lands in the sea or a lake " +
            "just joins it. Off = the water only pours out visually.");
        DebugLog = c.Bind("DebugLog", "Enable", false,
            "Writes detailed lines about everything this mod does to the BepInEx log (for bug reports). Leave off " +
            "while playing normally.");
    }

    private static void BindEffects(ConfigFile c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.BindEffects: binding into {c.ConfigFilePath}");
        }

        EffectsEnable = c.Bind("General", "Enable Effects", Old(c, "Effects", "Enable"),
            "Sounds and moving water effects of this mod (the water splash, the water slug in the hoses). Off = " +
            "water pours silently and no slug is shown.");
        EffectsVolume = c.Bind("Effects", "EffectsVolume", DefaultEffectsVolume,
            new ConfigDescription(
                "Volume of the water splash (0 = silent). The pump sounds have their own volume in DrainTarPit.",
                new AcceptableValueRange<float>(0f, 1f)));
        WaterSplashSound = c.Bind("Effects", "WaterSplashSound", true,
            "Play a water splash where the pumped water comes down. Off = water pours silently.");
        WaterSlugFlow = c.Bind("Effects", "WaterSlugFlow", true,
            "Show a slug of water travelling through see-through hoses on every pump stroke (its speed is " +
            "DrainTarPit's LiquidFlowSpeed).");
    }

    private static void BindPools(ConfigFile c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.BindPools: binding into {c.ConfigFilePath}");
        }

        PoolsEnable = c.Bind("General", "Enable Pools", Old(c, "Pools", "Enable"),
            "The pools: pumped liquid is poured into real pools, the pool sign menu, fish that stay in a water pool, " +
            "the jump out of a pool. Off = none of these; pools already in the world stay as they are.");
        MinWaterDepth = c.Bind("Pools", "MinWaterDepth", DefaultMinWaterDepth,
            new ConfigDescription("Minimum water depth (m) at the strainer tip for it to count as 'in water'.",
                new AcceptableValueRange<float>(0.05f, 3f)));
        PoolWalls = c.Bind("Pools", "PoolWalls", true,
            "Built pieces (stone / wood walls, floors, ...) hold the liquid of the pools the pump makes, like " +
            "terrain does: a ring of walls fills up to the lowest point of its rim. Pieces of DrainTarPit, players " +
            "and items are ignored; a roof floating over the pool does not count.");
        PoolRimDisappear = c.Bind("Pools", "PoolRimDisappear", true,
            "The rim is the lowest point of the walls / ground around a pool. On: the liquid rises to the rim and " +
            "never higher; whatever would run over it disappears right there. Off: the liquid runs over the rim (see " +
            "PoolOverflow).");
        PoolOverflow = c.Bind("Pools", "PoolOverflow", true,
            "Only with PoolRimDisappear off: liquid running over the rim fills whatever basin lies behind it (up to " +
            "3 more); what finds no basin runs off. Off = it just runs off.");
        PoolRunoff = c.Bind("Pools", "PoolRunoff", true,
            "When the liquid reaches the edge of a pool's grid and the ground goes on downhill (a long moat, a " +
            "ditch) it continues into the next pool beyond the edge (at most 6 in a row), so a moat longer than one " +
            "pool fills end to end. On flat ground it runs off.");
        PoolShedFilm = c.Bind("Pools", "PoolShedFilm", true,
            "Liquid thinner than 5 cm (a film) on the outside of walls or on a slope slides off quickly instead of " +
            "lingering. Off = the game's own slow spreading.");
        PoolFilmEvaporates = c.Bind("Pools", "PoolFilmEvaporates", true,
            "With PoolShedFilm: a film lying flat with nothing deeper next to it evaporates in a second or two. Off " +
            "= such films stay.");
        PoolFishStayIn = c.Bind("Pools", "PoolFishStayIn", true,
            "Fish in a water pool stay in its water: they turn back at the walls and cannot jump out. Fish in the " +
            "sea / lakes are never touched.");
        PoolJumpBoost = c.Bind("Pools", "PoolJumpBoost", true,
            "Getting out of a pool (water or tar): close to its edge (within 2 m), pressing Jump PoolJumpPresses " +
            "times within 3 seconds lifts you PoolJumpHeight m up and towards the edge.");
        PoolJumpPresses = c.Bind("Pools", "PoolJumpPresses", DefaultJumpPresses,
            new ConfigDescription(
                "Jump presses within 3 seconds at the edge of a pool that give the lift (PoolJumpBoost).",
                new AcceptableValueRange<int>(1, 6)));
        PoolJumpHeight = c.Bind("Pools", "PoolJumpHeight", DefaultJumpHeight,
            new ConfigDescription("How high (m) the lift out of a pool takes your feet (PoolJumpBoost).",
                new AcceptableValueRange<float>(0.5f, 5f)));
        WaterPoolSize = c.Bind("Pools", "WaterPoolSize", DefaultPoolSize,
            new ConfigDescription(
                "Side length (m) of one pool grid. Bigger pools hold longer moats in one piece but cost more " +
                "simulation time. Read when the world loads; pools that already exist keep their size.",
                new AcceptableValueRange<float>(8f, 48f)));
        LiquidCellSize = c.Bind("Pools", "LiquidCellSize", DefaultCellSize,
            new ConfigDescription(
                "Size (m) of one grid cell of a pool (tar and water). The liquid surface ends at a grid point, so " +
                "smaller = it reaches the walls more closely, at more simulation time. Read when the world loads; " +
                "pools that already exist keep their size.",
                new AcceptableValueRange<float>(0.15f, 0.5f)));
        WaterFlow = c.Bind("Pools", "WaterFlow", DefaultWaterFlow,
            new ConfigDescription(
                "How freely water runs compared with tar: 1 = as thick as tar, 4 = about twice as fast, 16 = about " +
                "four times.",
                new AcceptableValueRange<float>(1f, 64f)));
    }

    private static void BindVisuals(ConfigFile c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.BindVisuals: binding into {c.ConfigFilePath}");
        }

        VisualsEnable = c.Bind("General", "Enable Visuals", Old(c, "Visuals", "Enable"),
            "How pool water looks: uses the WaterDepthLook below. Off = pool water uses the built-in default look.");
        WaterDepthLook = c.Bind("Visuals", "WaterDepthLook", DefaultDepthLook,
            new ConfigDescription(
                "Game water style only: how deep the water looks (0 = shallow, calm and clear like the shore, 1 = " +
                "open sea). Applies live.",
                new AcceptableValueRange<float>(0f, 1f)));
    }

    private static void HookChanges()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.HookChanges: hooking the changes of {EnableMod.Value}");
        }

        Sync();
        EnableMod.SettingChanged += (s, e) =>
        {
            Sync();
            ModLog.Info("Config: Enable Mod = " + EnableMod.Value);
        };
        MinWaterDepth.SettingChanged += (s, e) => Sync();
        EffectsEnable.SettingChanged += (s, e) => Sync();
        PoolsEnable.SettingChanged += (s, e) =>
        {
            if (!PoolsOn)
            {
                PoolSignMenu.Shut("pools switched off");
            }
        };
        VisualsEnable.SettingChanged += (s, e) => PoolWater.RequestRefresh();
        WaterSplashSound.SettingChanged += (s, e) => Sync();
        EffectsVolume.SettingChanged += (s, e) => Sync();
        WaterSlugFlow.SettingChanged += (s, e) => Sync();
        WaterDepthLook.SettingChanged += (s, e) => PoolWater.RequestRefresh();
        WaterStyle.SettingChanged += (s, e) =>
        {
            ModLog.Verbose("Config: WaterStyle = " + WaterStyle.Value + ", water pools redraw");
            PoolWater.RequestRefresh();
        };
        PoolMeshFix.SettingChanged += (s, e) => PoolMesh.Refresh();
        PoolMeshReach.SettingChanged += (s, e) => PoolMesh.Refresh();
        SignBoardBrightness.SettingChanged += (s, e) =>
            ModLog.Verbose("Config: SignBoardBrightness = " + SignBoardBrightness.Value + ", " +
                           PoolSign.BrightnessChanged() + " sign(s) redrawn");
        SignTextBrightness.SettingChanged += (s, e) => ModLog.Verbose("Config: SignTextBrightness = " +
                                                                      SignTextBrightness.Value + ", " +
                                                                      PoolSign.BrightnessChanged() +
                                                                      " sign(s) redrawn");
        WaterFlow.SettingChanged +=
            (s, e) => TarPool.ApplyWaterFlow(); // live: existing water pools + the prefabs for new ones
        PoolMesh.Refresh();
        ModLog.Verbose("ModSettings: bound (Enable Mod " + EnableMod.Value + ", debug log " + DebugLog.Value + ")");
    }

    /// Hands the water values DrainTarPit reads to its Tunables. Returns 1 when water pumping is allowed now.
    internal static int Sync()
    {
        DrainTarPit.ModSettings.AllowWater.Value = On;
        DrainTarPit.ModSettings.MinWaterDepth.Value = MinWaterDepth.Value;
        DrainTarPit.ModSettings.WaterSplashSound.Value = EffectsEnable.Value && WaterSplashSound.Value;
        DrainTarPit.ModSettings.WaterSplashVolume.Value = EffectsVolume.Value;
        DrainTarPit.ModSettings.WaterSlugFlow.Value = EffectsEnable.Value && WaterSlugFlow.Value;
        ModLog.Verbose("ModSettings: DrainTarPit water values set (water pumping " + (On ? "on" : "off") +
                       ", min depth " + MinWaterDepth.Value.ToString("0.00") +
                       " m, splash " + WaterSplashSound.Value + " at " + EffectsVolume.Value.ToString("0.00") +
                       ", water slug " + WaterSlugFlow.Value + ")");
        {
            int sync = DrainTarPit.ModSettings.AllowWater.Value ? 1 : 0;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ModSettings.Sync: returns {sync} (line 178)");
            }

            return sync;
        }
    }
}
