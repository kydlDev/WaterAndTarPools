# Changelog

## 2.0.3

### Changed
- The code that starts the mod, adds its F6 page and reads the settings of older versions comes from KydlCore 1.3.0 instead of an own copy. Nothing changes while you play.
- Needs KydlCore 1.3.0 or newer. KydlCore writes `config/WaterAndTarPools/translation/English.json` when the game starts; to translate the mod, copy it to `German.json`, `French.json` and so on and translate the right-hand side of each line.
- Needs DrainTarPit 2.0.3 or newer.
- Controller: the mod has no keys of its own (the pool sign is used with the game's normal use button), so nothing needed a new controller path.
- The F6 menu had two tabs called Pools. The list of pools with a sign is now called **Named pools**; Pools holds the settings.
- Code quality pass: no class is longer than 500 lines any more, magic numbers are named, and every message the mod shows comes from the translation table.
- The settings page (F6) shows every section name, setting name and description in your language too: they are in `English.json` next to the other texts, and the `.cfg` file itself stays English.
- Every caught error is written to the log with its exact error.
- The pool sign has recipe settings on the F6 page: crafting station, station level, amount and resources (for example `Wood:10, Stone:5`). Changes apply to the open build menu without a restart. The default recipe is unchanged. Only an admin can change them; other players get the admin's values.

### Fixed
- With the debug log on, the game stuttered while tar flowed: a log text was built for every point of the tar surface, also of the game's own tar pits. One pump stroke took about 28 ms; now it takes about 0.2 ms.
- A stroke that lands in a big pool leaves about a fifth of the garbage it did (the grids are used again), so the game has less to clean up.

### Testing
- Unit tests: 219 passed.
- Integration tests: 72 passed.
- TestLab tests (in game with DrakesTestLab): the full suite of 8 tests per run, run 3 times on the release build, all green.
- Visual tests: 1 (screenshots of the pieces / icons, looked at in the test run).
- F6 pictures test (TestLab): every settings page of the mod is opened and photographed in game, once on the release build, green; the pictures were looked at.
- Coverage of the testable code: 99.2%. Mutation testing (Stryker): 91.1% of the mutants are caught by the tests.
- Static analysis (SonarQube): no Medium or High issues.

## 2.0.2

### Changed
- Needs KydlCore 1.2.0 or newer (the version check on joining a server comes from KydlCore, as before: everyone must have the mod, same version).
- Debug log (`[DebugLog] Enable`): much more detailed. Every step says what it did and with which values, every early stop says why, and frequent lines are throttled so the log stays readable.

### Docs
- The FAQ has 12 questions.

### Testing
- Unit tests: 135 passed.
- Integration tests: 53 passed.
- Property-based tests (FsCheck, included in the unit tests above): 4 property checks with generated inputs.
- Coverage of the testable code: 100%. Mutation testing (Stryker): 82.5% of the mutants are caught by the tests.
- Performance benchmarks (BenchmarkDotNet): 2.
- Static analysis (SonarQube): no Medium or High issues.
- TestLab tests (in game with DrakesTestLab): the full suite of 4 tests per run, run 3 times in a row on the release build, all green (the release requirement).
- Visual tests: 1 (screenshots of icons and views, looked at in the test run).

## 2.0.1

- Changed: the menus of this mod take their text sizes, text colours and font from KydlCore. Needs KydlCore 1.1.1 or newer.
- Changed: all the **Enable** switches are now together in `[General]` and have new names: `Enable Mod` (was `EnableAll`) and `Enable Effects`, `Enable Pools`, `Enable Visuals` (each was `Enable` in its own section). The values you had set are taken over; the old entries are removed from your config file.
- Changed: `Enable Mod` is now the first setting of `[General]`, in the F1 menu and in the F6 hub (your value is taken over).
- Changed: `DepositTar` is now `Tar Storage` and `DepositWater` is now `Water Storage` (the values are taken over).

### Testing
- Unit tests: 130 passed. Integration tests: 45 passed.
- Property-based tests (FsCheck, included in the unit tests above): 5 property checks with generated inputs.
- Coverage of the testable code: 100%. Mutation testing (Stryker): 81.7% of the mutants are caught by the tests.
- Performance benchmarks (BenchmarkDotNet): 2.
- Static analysis (SonarQube): no Medium or High issues.
- In game with DrakesTestLab: the full suite of 3 tests per run, run 3 times in a row on the release build, all green (the release requirement).

## 2.0.0

- Tested in game with the full TestLab suite (3 tests): 3 green runs in a row on 2026-11-05, plus the ecosystem run with all 12 KydlDev mods loaded together.
- Ported to the KydlDev layout (feature folder, Bootstrap/Configuration/Integrations folders, all Harmony patches in one place, KydlCore feature registry, a **Settings** tab in the KY hub with every config entry). Checked in game on 2026-11-04 (clean start and quit with all mods loaded, no errors from this mod); the automated tests pass.
- Network compatibility is now checked down to the patch version (was minor). Needs DrainTarPit 2.0.0.
- Breaking: needs the KydlCore mod (hard dependency; the mod manager installs it).
- The pool menu moved from its own window (F9) into the **Pools** tab of the KY hub (F6): the world water style for admins, every named pool with its position and closest portal, and your own water style per pool. The `[Visuals] PoolMenuKey` setting is gone.
- The pool sign editor opens in a KydlCore window (Escape / X / Cancel close it without saving, walking 6 m away too).
- English only: the German texts were dropped.

## 1.0.1

- Fixed: the water splash sound now comes straight from the mod's own asset bundle. Before, it was unpacked from the DLL into the temp folder and loaded back from there, which some virus scanners flagged. The mod now writes nothing to disk except its config and saved styles.

## 1.0.0 - Initial release

- Pumped tar and water fill real pools where the stream lands: dug holes, moats and walled basins, held by built walls, saved with the world and pumpable again.
- Water pumping from the sea, lakes and water pools.
- Water styles Game, Tropical, Lake and Ashlands; hose water and the nozzle stream take the pool's colour, with a water splash sound.
- Pool sign (Hammer > KY-Items): name a pool and style the name (fonts, colours per letter, emoji, preferred style). One per pool, also on tar pools.
- Pool menu (F9): every named pool with its position and closest portal, your own water style per pool, the admin's world style for all pools.
- Fish stay inside water pools.
- Jump 3 times at the edge of a pool to get lifted out.
- `[General] EnableAll` switches the mod off while playing.
- English and German.
