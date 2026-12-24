What does each setting do?

Press **F6** to change them in the game. The names below are the ones in the config file.

**DebugLog**

| Setting | Default | What it does |
|---|---|---|
| Enable | false | Writes detailed lines about everything this mod does to the BepInEx log (for bug reports). Leave off while playing normally. |

**Effects**

| Setting | Default | What it does |
|---|---|---|
| EffectsVolume | 0.6 | Volume of the water splash (0 = silent). The pump sounds have their own volume in DrainTarPit. |
| WaterSplashSound | true | Play a water splash where the pumped water comes down. Off = water pours silently. |
| WaterSlugFlow | true | Show a slug of water travelling through see-through hoses on every pump stroke (its speed is DrainTarPit's LiquidFlowSpeed). |

**General**

| Setting | Default | What it does |
|---|---|---|
| Enable Mod | true | Switches the whole mod on / off while playing. Off: pumped liquid only pours out visually, no water pumping, no pool menus or sign editing, fish and the jump boost are left to the game. Pools already in the world stay. |
| Tar Storage | true | Pumped tar is poured into a real tar pool where the stream from the nozzle lands: it fills the lowest basin around that point (a hole dug with the pickaxe, a dip enclosed by walls) up to its rim. The pool slows players, is saved in the world and can be pumped again. Off = the tar only pours out visually. |
| Water Storage | true | Pumped water is poured into a real water pool where the stream from the nozzle lands (a hole, a moat, a dip enclosed by walls), saved in the world and pumpable again. Water that lands in the sea or a lake just joins it. Off = the water only pours out visually. |
| Enable Effects | true | Sounds and moving water effects of this mod (the water splash, the water slug in the hoses). Off = water pours silently and no slug is shown. |
| Enable Pools | true | The pools: pumped liquid is poured into real pools, the pool sign menu, fish that stay in a water pool, the jump out of a pool. Off = none of these; pools already in the world stay as they are. |
| Enable Visuals | true | How pool water looks: uses the WaterDepthLook below. Off = pool water uses the built-in default look. |

**Pools**

| Setting | Default | What it does |
|---|---|---|
| MinWaterDepth | 0.3 | Minimum water depth (m) at the strainer tip for it to count as 'in water' (0.05 to 3). |
| PoolWalls | true | Built pieces (stone / wood walls, floors, ...) hold the liquid of the pools the pump makes, like terrain does: a ring of walls fills up to the lowest point of its rim. Pieces of DrainTarPit, players and items are ignored; a roof floating over the pool does not count. |
| PoolRimDisappear | true | The rim is the lowest point of the walls / ground around a pool. On: the liquid rises to the rim and never higher; whatever would run over it disappears right there. Off: the liquid runs over the rim (see PoolOverflow). |
| PoolOverflow | true | Only with PoolRimDisappear off: liquid running over the rim fills whatever basin lies behind it (up to 3 more); what finds no basin runs off. Off = it just runs off. |
| PoolRunoff | true | When the liquid reaches the edge of a pool's grid and the ground goes on downhill (a long moat, a ditch) it continues into the next pool beyond the edge (at most 6 in a row), so a moat longer than one pool fills end to end. On flat ground it runs off. |
| PoolShedFilm | true | Liquid thinner than 5 cm (a film) on the outside of walls or on a slope slides off quickly instead of lingering. Off = the game's own slow spreading. |
| PoolFilmEvaporates | true | With PoolShedFilm: a film lying flat with nothing deeper next to it evaporates in a second or two. Off = such films stay. |
| PoolFishStayIn | true | Fish in a water pool stay in its water: they turn back at the walls and cannot jump out. Fish in the sea / lakes are never touched. |
| PoolJumpBoost | true | Getting out of a pool (water or tar): close to its edge (within 2 m), pressing Jump PoolJumpPresses times within 3 seconds lifts you PoolJumpHeight m up and towards the edge. |
| PoolJumpPresses | 3 | Jump presses within 3 seconds at the edge of a pool that give the lift (PoolJumpBoost) (1 to 6). |
| PoolJumpHeight | 2 | How high (m) the lift out of a pool takes your feet (PoolJumpBoost) (0.5 to 5). |
| WaterPoolSize | 24 | Side length (m) of one pool grid. Bigger pools hold longer moats in one piece but cost more simulation time. Read when the world loads; pools that already exist keep their size (8 to 48). |
| LiquidCellSize | 0.25 | Size (m) of one grid cell of a pool (tar and water). The liquid surface ends at a grid point, so smaller = it reaches the walls more closely, at more simulation time. Read when the world loads; pools that already exist keep their size (0.15 to 0.5). |
| WaterFlow | 4 | How freely water runs compared with tar: 1 = as thick as tar, 4 = about twice as fast, 16 = about four times. |

**Visuals**

| Setting | Default | What it does |
|---|---|---|
| WaterDepthLook | 0.15 | Game water style only: how deep the water looks (0 = shallow, calm and clear like the shore, 1 = open sea). Applies live. |
