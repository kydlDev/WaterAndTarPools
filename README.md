# WaterAndTarPools

Add-on for **DrainTarPit**: what your hand pump moves stays in the world as a real pool, and the pump can move water too.

## Features
- **Real pools:** tar or water fills the place where the stream lands, up to the lowest point of the rim: a dug hole, a moat or a ring of walls. Pools are saved with the world and can be pumped again.
- **Tar pools** slow you down, **water pools** let you swim. Fish stay inside.
- **Stuck at the edge?** Press Jump 3 times quickly next to the wall and you are lifted out.
- **Pump water** from the sea, a lake or a water pool. The sea never runs dry.
- **Water styles:** Game, Tropical, Lake and Ashlands. The hoses and the stream take the same colour.
- **Pool signs** (Hammer > KY-Items, 3 Wood and 1 Coal): build one within 5 m of a pool and press **E** to name it, with fonts, colours and emoji.
- **Named pools tab (F6):** every pool with a sign, its position and the closest portal. Choose your own water style per pool; admins set the style for the whole world.

## Settings
Press **F6** and pick Water And Tar Pools, or edit `BepInEx/config/com.kydldev.WaterAndTarPools.cfg`. Changes apply while you play.

| Section | What you find there |
|---|---|
| General | Switches for the whole mod, pools, effects, visuals, and for keeping tar and water |
| Pools | Walls and rims, overflow, thin films, fish, the jump out, pool size and flow |
| Effects | Splash volume and water in see-through hoses |
| Visuals | How deep the Game water style looks |
| Recipe - Pool sign | Station, station level, amount and resources (admin only) |
| DebugLog | Detailed log lines for bug reports |

What would run over a rim disappears there. Turn off `PoolRimDisappear` to let it run into the next basin.

The FAQ on the mod page explains every setting and answers the how-to and troubleshooting questions.

## Multiplayer
Every player and the server need WaterAndTarPools, DrainTarPit and KydlCore, in exactly the same versions.

---

![KydlDev](https://raw.githubusercontent.com/kydlDev/.github/main/branding/KydlDev-banner-960x240.png)

## Get help and stay in touch
Questions, bug reports, ideas or mod requests? Come say hi in the **KydlDev Discord**: **https://discord.gg/tX2CcTNC4W**
Everyone is welcome, and it is the quickest way to reach me. Source code and issues: https://github.com/kydlDev

## Translation

WaterAndTarPools writes `config/WaterAndTarPools/translation/English.json` the first time the game starts (KydlCore 1.3.0). It lists the in-game texts and the settings page texts (section names, setting names and descriptions; the `.cfg` file itself stays English). To play it in your language, copy that file to `German.json`, `French.json` or the name of your language, and translate the right-hand side of each line. A line you leave out stays English. KydlCore's page has the list of language names.
