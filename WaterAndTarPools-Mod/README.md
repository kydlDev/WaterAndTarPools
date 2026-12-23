# WaterAndTarPools

Add-on for **DrainTarPit** (required). With it, everything your hand pump moves stays in the world - and the pump can move water too.

## Pools

- The pumped tar or water is poured into a real pool where the stream from the nozzle lands: a hole dug with the pickaxe, a moat, or a ring of stone / wood walls fills up to the lowest point of its rim.
- Built walls and floors hold the liquid like the ground does. What would run over the rim disappears there (or, if you turn that off, runs over and fills the next basin behind it).
- Long moats fill end to end, thin films slide off walls and slopes quickly instead of lingering.
- Tar pools slow you like the game's tar, water pools let you swim. Pools are saved with the world and can be pumped again.
- Fish stay inside a water pool: they turn back at the walls and cannot jump out.
- Stuck at the edge? Press **Jump 3 times** quickly next to the wall and you are lifted out.

## Water

- A strainer built in the sea, a lake or a water pool pumps water (the sea never runs dry).
- Water styles: **Game** (the game's own water), **Tropical** (clear turquoise with light patterns on the floor), **Lake** (deeper, darker blue) and **Ashlands** (red with a faint glow). The water in see-through hoses and the stream from the nozzle take the colour of the pool's style, with a splash sound where it lands.

## Pool signs (Hammer > KY-Items)

| Piece | Cost | Notes |
|---|---|---|
| Pool sign | 3 Wood, 1 Coal | Build it on a pool or within 5 m of one (pump pools and the game's tar pits). One sign per pool. |

Press **E** on the sign to name the pool and style the name: any font of the game, size, bold / italic / underline / strike / upper case, alignment, letter spacing, a colour, a colour per letter (paint, rainbow, gradient) and emoji. Save a preferred style and reuse it on the next sign. Everyone sees the same sign.

## Named pools tab (F6)

Press **F6** to open the KY hub, the one menu of all KydlDev mods, and pick **Water And Tar Pools > Named pools** (the tab `Pools` next to it holds the settings).

- Every pool with a named sign in the world, with its position and the closest portal.
- Pick **your own water style per pool** - only you see it, saved on your PC for each world.
- Server admins set the **world water style** for every pool; new pools use it.

## Config

`BepInEx/config/com.kydldev.WaterAndTarPools.cfg` (changes are picked up while the game runs):

| Section | Settings |
|---|---|
| General | `Enable Mod` - switch the mod off while playing (pools stay), `Enable Effects` (all effects and sounds), `Enable Pools` (the pools themselves), `Enable Visuals`, `Tar Storage`, `Water Storage` |
| DebugLog | `Enable` - detailed log lines for bug reports |
| Effects | `EffectsVolume` (water splash), `WaterSplashSound`, `WaterSlugFlow` (water visible in see-through hoses) |
| Pools | `MinWaterDepth`, `PoolWalls`, `PoolRimDisappear`, `PoolOverflow`, `PoolRunoff`, `PoolShedFilm`, `PoolFilmEvaporates`, `PoolFishStayIn`, `PoolJumpBoost`, `PoolJumpPresses`, `PoolJumpHeight`, `WaterPoolSize`, `LiquidCellSize`, `WaterFlow` |
| Visuals | `WaterDepthLook` (Game style only) |
| Recipe - Pool sign | The cost of the pool sign: `Crafting station`, `Station level`, `Amount`, `Resources` (admin only) |

Each recipe section has `Crafting station`, `Station level`, `Amount` and `Resources` (a list like `Wood:10, Stone:5`; an item name or its prefab name). Only an admin can change them; other players get the admin's values. Changes apply while the game runs, to the open build menu too. The costs in the Pool signs table above are the defaults.

## Requirements

DrainTarPit, KydlCore 1.3.0 or newer (the F6 hub, the shared UI and the version check) and BepInEx. **Everyone on the server needs the mod, with the same version (the network check compares major, minor and patch).** English is built in; to translate it, see Translation below.

---

![KydlDev](https://raw.githubusercontent.com/kydlDev/.github/main/branding/KydlDev-banner-960x240.png)

## Get help and stay in touch
Questions, bug reports, ideas or mod requests? Come say hi in the **KydlDev Discord**: **https://discord.gg/tX2CcTNC4W**
Everyone is welcome, and it is the quickest way to reach me. Source code and issues: https://github.com/kydlDev

## Translation

WaterAndTarPools writes `config/WaterAndTarPools/translation/English.json` the first time the game starts (KydlCore 1.3.0). It lists the in-game texts and the settings page texts (section names, setting names and descriptions; the `.cfg` file itself stays English). To play it in your language, copy that file to `German.json`, `French.json` or the name of your language, and translate the right-hand side of each line. A line you leave out stays English. KydlCore's page has the list of language names.
