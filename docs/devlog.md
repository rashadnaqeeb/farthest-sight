# Farthest Sight devlog

How the mod is to be built, what has been built, and what comes next. Newest log entries go at the end of the Log section. When a piece is done, tick it off under the plan and add a dated entry.

## Decisions

Made with the owner on 2026-12-18.

- Name: Farthest Sight. Folder `farthest-sight`.
- Loader: MelonLoader on the game's Mono build. The game installs MelonLoader mods from Steam Workshop itself, so Workshop is a way to ship the mod, along with Loadstone.
- Building: grid mode only. The mod forces the game's grid mode on. Buildings placed off the grid in existing saves are still read.
- Combat: full control, but built last. Selection, control groups, move and attack orders, stances, the barracks flag, raider camps.
- Localize every mod string from the first line of code. English is the complete table. The game ships 15 languages, and the mod follows the game's language setting.
- The repository is local for now. A GitHub repository comes when the owner says so.
- Overlays (fertility, groundwater, desirability, height) are switched on and off by the owner's choice, on top of the normal readout, not a mode of their own.

## Where the code comes from

- Wrath of the Righteous mod, `../wotr-access`: the core. It is the tidiest of the mods and the same engine family (Unity, Mono, C#). Take from it: the host and module split with hot reload (`src/Host`, `src/Modularity`, `module/`), input (`src/Input`), screens (`src/Screens/Screen.cs`, `ScreenManager.cs`), the UI graph and its tests (`src/UI/Graph`, `GraphNavigator.cs`, `tests/`), settings (`src/Settings`), localization (`src/Localization`), the Loadstar bindings (`src/Audio/Loadstar`, `scripts/macos/build-loadstar.sh`), the dev server core (`src/Dev`, including the C# evaluator).
- Loadstar, `../loadstar`: speech (screen readers through Prism, SAPI, clipboard) and audio (mixer, positioned sounds and speech). The Wrath mod vendors its C# bindings.
- Grim Dawn mod, `../gdaccess`: dev tooling. The command-line client (`tools/gd.py`: launch, status, speech, keys, kill), launching the game unfocused and muted, telling a crashed or hung game from a running one, a version gate on unknown game builds, an archive of game builds the mod works on.
- Against the Storm mod, `../stormwatcher`: the closest game in shape (a city builder on a grid, with a HUD, building panels, a scanner, events). Its ideas are sound: read `docs/design.md`, `docs/screens.md`, `docs/scanner.md`, `docs/events.md`, `docs/map.md`. Its code was written in two days, so copy from it with care. Its test rig (`tools/rig`, `~/ats-rig/NOTES.md`) is the model for ours.
- VisionNotIncluded, `../VisionNotIncluded`: the concept of the tile readout only. Sections that each read one concern of a cell, a composer that joins them, and profiles that swap the section list per overlay or per tool (`OniAccess/Handlers/Tiles/GlanceComposer.cs`, `ICellSection.cs`, `Overlays/`, `ToolProfiles/`). Not its code.

## What we know about the game

From the assessment on 2026-12-18, against game version 1.1.2a (Mono). Class names are in `decompiled/Assembly-CSharp`.

### Technical

- Unity 2022.3.62f3. MelonLoader 0.7.0 Open-Beta is preinstalled in `Farthest Frontier (Mono)/MelonLoader`, with its net35 runtime for Mono games. Harmony comes with it.
- Verified on the owner's Mac: MelonLoader loads under Wine 11 through NotProton with `WINEDLLOVERRIDES=version=n,b`. The game writes no Player.log; MelonLoader's log is `Farthest Frontier (Mono)/MelonLoader/Latest.log`.
- The code is not obfuscated.
- Mod loading: `CESteamManager` installs Workshop items of type `MelonLoaderMod` into the Mono build's `Mods` folder as `*_FF.dll`, only on the Mono build. The `FFMod` namespace is a content format for decorative buildings, not a code API.
- Input is the legacy `UnityEngine.Input` class. Nearly every hotkey goes through `HotkeyManager.GetKeyComboDown` and `GetKeyComboHeld`, so a patch there blocks the game's keys. Escape, and Shift and Ctrl as quantity modifiers, are read directly. Hotkeys become signals for a state machine of `Input_*` states rooted at `Input_Default`.
- The mouse: every gameplay ray goes through `MiscUtilities.ScreenPointToRay`. That covers the placement preview (`BuildManager.GetPlacementLocationUnderScreenPoint`), terrain picking (`Terrain2Manager.GetTerrainWorldPointUnderCursor`), hover and right-click orders (`InputManager.GetObjectUnderMouse` and friends). One patch there lets the mod's cursor stand in for the mouse. Clicks themselves still need calling directly.
- UI: uGUI with TextMeshPro, plus the older `UnityEngine.UI.Text` in about 26 files. No keyboard navigation of the UI anywhere. Windows derive from `UIWindow`, whose show and hide go through one path. `UIWindowManager` tracks open menus in a private list; selection windows (a building, a villager) are kept separately. Modal popups derive from `UIModalWindow`. The main menu is `StartSceneManager`; new game setup is `UIStartMenu_NewSettlement`; the in-game menu is `UIPauseWindow`.
- Text: I2 Localization behind the game's `LocalizationManager.Localize(tag, args)`. Rich-text tags (colour, bold, size) are common, so speech needs a tag stripper.
- Tooltips show on hover only, but their data can be read without showing them (`GenericTooltipDataProvider` rows). Building costs and products are icons only (`BuildingTooltipDataProvider`), so the mod maps them to item names itself.
- Events: one bus, `EventManager`, with about 240 event types. The notification feed ("blurbs") passes through `UIBlurbDisplay.InstantiateNewBlurb`, each with a localized title and description.
- Time: `TimeManager`, speeds half, 1, 2 and 3, pause through `GameManager.TogglePause`. A year has 360 days.
- The game has a "run in background" setting, so a rig copy can run unfocused.

### The map

- Cells are 5 metres (`BuildManager._cellSize`). Maps are 256, 384 or 512 cells a side (`TerrainGeneratorController`).
- Grid or gridless: `BuildManager.freeBuildDesired`, saved in PlayerPrefs, default gridless. Grid mode rotates in 90-degree steps. Gates, walls, bridges, crop fields and pastures always use the grid.
- Roads are cubic Bezier curves (`SplineRoadContainer`) whose start and end always snap to cells, each road knowing the cells it covers. Straight in eight directions with Shift, curved otherwise. Paths from foot traffic do not exist.
- Placement checks report failure reasons as flags (`PlacementGridValidityCheckFlags`), with localized messages already written (`PlaceableHUDUI.UpdateValidationText`).
- No single per-cell array. A cell's contents come from: the pathfinding grid (`AIGridGraph`, walkable, water, bridge, the building occupying it), one tree per cell (`TreeGrid`), a quadtree of objects at free positions (`ObjectSpace`, through `Terrain2Manager.GetObjectsInRect`), mineral deposits as a point with a radius (`MineralManager`), fertility and groundwater per cell (`AgricultureManager`), desirability at any point (`HappinessManager.GetStrategicPlanningBonusAtLocation`). There is fog of war (`FOWSystem.IsExplored`).
- Work areas are circles (`WorkArea`). Fields, pastures and graveyards are rectangles dragged on the grid. Walls are lines, diagonals allowed.

Found in the phase 4 research, 2026-12-19:

- World origin is (0,0). Cell centre is `floor(x/5)*5 + 2.5`. The pathing grid's node is 5 m (checked live). It leaves 150 m (30 cells) outside the playable area on each side: a medium map is 324 by 324 playable cells. `AIGridGraph` is in the `AIPathfinding` namespace.
- The camera starts looking south (yaw 180) and the player can rotate it. `cameraManager.SetTargetPosition(v, immediate)` moves it.
- Slope: `terrainManager.CalculateFlatness` against `BuildManager.gridterrainHeightSdev` (grid things) or `Placeable.placementTerrainHeightSdev` (buildings). Water: `GetIsWater` (lake or ocean), `fishingManager.IsInRiver`, and walkable water is shallow.
- Ground has no player-facing name. Biomes (`TerrainBiome.biomeType`: Sea, Beach, Land, Mountain) come from `GetBiomePercentsInRect`.
- Trees: one `Terrain2Tree` per cell in the private `TreeGrid`; species name from the prefab's `TreeResource.displayName`. No growth percentage.
- Names of natural things come from `WidgetBlackboard.displayName` (a loc key when `nameNeedsTranslation`), as `UIHarvestableResourceWindow` does.
- The minimap's `MinimapPOI` list (`POIType`) already covers the town centre, raider camps, salvage and excavation sites, wolf dens, deer herds, iron, gold and coal, clay, sand and stone pits, with fog state.
- Placement: start it through `InputManager.BeginBuildingPlacement`, `BeginResizeablePlacement`, `BeginSegmentPlacement`, `BeginSplineSegmentPlacement`; the build menu's own handlers check for a real mouse press. Clicks are signals pushed to the input state machine (`Mouse0PressedSignal` and the rest), one frame after the cursor moves. `gameManager.pointerIsOverUI` follows the real mouse and must be patched during mod clicks. A building is held by its centre (the south-west of the middle cells when even). Footprint is `BuildingData.gridSize`; doors are `IP_EnterBuilding`.
- Roads: two clicks, cubic Bezier. Each end points in one of eight directions, toward the other end or along a road it joins; control points at half the length. Cells covered are those the centre line passes through (`Spline.spannedCells`). Shift (read directly) forces straight eight-way. Ends snap to nearby roads; roads chain.
- The box tools (harvest, clear, manage) select in screen space (`GetHighlightRect_WorldSpace`, `UIObjectSelection.SelectedObjectIsValid`); they need patches to take a world rectangle.

### Gameplay

- Workers fill buildings automatically, up to limits the player sets per building or per profession. A villager window shows each person.
- The tutorial is text screens and an objectives checklist; it never points at screen elements.
- Combat orders can all be given from code (`SoldierControls`, `CommandUtility`, `Formation`, `CombatMoveCommand`). Raids come from the map edges and their raiders' positions can be read. Pacifist mode and the custom difficulty switches can turn raids, animal attacks and disease off.

## The plan

The order is fixed. Phases 1 to 3 need no input from the owner. Phase 4 starts with a conversation.

### Phase 1: infrastructure

- [x] Solution: host (a tiny MelonLoader mod that never changes), module (byte-loaded, hot-reloaded), tests. Builds natively on the Mac with the .NET SDK. A build only compiles; deploying is a separate script.
- [x] Loadstar: speech through the screen reader, with SAPI and clipboard fallbacks, and the audio mixer for later combat and terrain sounds.
- [x] Logging, and a version gate that refuses an unknown game build with one spoken line.
- [x] Input: rebindable actions, key repeat at the system's rate, categories, blocking the game's hotkeys while the mod has the keyboard.
- [x] Localization: string tables, English complete, following the game's language.
- [x] Settings, and the mod menu that holds them.
- [x] Dev server, debug builds only, loopback: health, reload, speech log, a dump of the focused UI graph, key and action injection, C# evaluation, screenshot.
- [x] The test rig: a private copy of the Mono build in its own Wine prefix, scripts to set up, deploy, launch unfocused and muted, and stop. It never touches the owner's game and never reaches the owner's screen reader.
- [x] A command-line client for the dev server, in the manner of the Grim Dawn mod's `gd.py`, that also tells a crashed or hung game from a running one.
- [x] The core UI model: screens, the screen manager, the graph builder, the navigator, the announcer, type-ahead, tooltips as documents, tests for all of it.

### Phase 2: the front end

Every screen before a game starts: the main menu, settings (video, audio, general, interface, language, controls), load game, achievements, credits, and the popups along the way.

- [x] Main menu, with the version line.
- [x] Settings: the six pages as tabs, each page's rows with their values and descriptions, Escape closing the open page and then the panel.
- [x] Key rebinding: the prompt, the key-clash popup, Escape to cancel. The mod stands down while the game listens for a key.
- [x] Load game: a row per save (the save, its facts, Restart Map, Delete), each asking first in the menu's confirmation box.
- [x] Credits.
- [x] Confirmations (quit, load, delete, restart) and the one-off notices (mods updated, saves moving, key bindings reset).
- [x] Achievements: nothing to do. The button is always disabled on the Mono build.
- [x] The game's tooltips, read as a document with Details.

### Phase 3: starting a game

The new settlement setup (name, map type, seed, map size, difficulty, custom options, pacifist mode, guided start), then everything up to the first moment in the settlement. Placing the first town centre is a map action, so phase 3 stops there if the map model does not exist yet.

- [x] New settlement: name, random name, terrain (its own picker with each map type's description), map size, pacifist, pets, guided start, then difficulty, basic or advanced, then Custom Settings, Advanced or Basic, and Start.
- [x] Custom settings.
- [x] The intro film: its subtitles are spoken in order; Escape skips it.
- [x] Loading: the game's tip, once and when it changes.
- [x] The scouting popup ("We've finished scouting the surrounding area") and its Confirm.
- [x] Stop: the game is now placing the town centre (`Input_PlaceInitialTownCenter`). The mod says nothing more here; the popup has just told the player to choose a site. Phase 4 begins here.

### Phase 4: the map

Stop and talk with the owner first. The tile cursor, the cell readout built from sections, movement on a large map (skips, scanner, bookmarks), building placement through the mouse-ray patch, roads, fields, walls, work areas.

Decided with the owner on 2026-12-19. What the Against the Storm mod and VisionNotIncluded already settled carries over unless listed here: the map has the keyboard and Tab goes to the HUD; arrows step a cell, Ctrl+arrows skip to the next change, the edge has a sound; the four-level scanner on the Page keys with Home, End, Backspace, Ctrl+F and "i of n"; bookmarks on Ctrl, Shift and Alt with digits; Space places and continues, Enter places and finishes, R rotates, Escape cancels; rectangles by two presses of Space; nothing under fog is named; no deduping.

- North is the grid's north. The mod turns the camera to face north at the start.
- The camera always follows the cursor. No setting.
- Directions are short compass, east or west first: "3 e, 5 n".
- Coordinates count from the town centre (the map's centre before it is placed) and are on in every readout by default. They are signed numbers, x then y: "12, minus 4", negative to the west and south.
- Ctrl+arrow stops where the kind of thing changes (forest to open ground, ground to water, a building starting or ending), not at a change of tree species.
- The height key says whole metres above the map's water level.
- Work areas are announced as the Civilization V mod announces borders: when the cursor steps into a different set of covering work areas, the readout begins with the building whose area it just entered, once. Leaving the last one says so once. Inside, nothing extra. Wording to settle when it is built.
- Bare land gets a generic word split by the game's hidden biome: soil for land, sand for beach, rock for mountain. Water uses the game's words. Footsteps match.
- A building is held by its south-west corner and extends east and north.
- Fertility, groundwater, desirability and height are overlays, each switched on and off by Shift with a digit (changed 2026-12-21; they were one-off readings on the plain number row). While placing something that cares about one, the game's placement panel leads the readout with it, overlay on or not.
- Roads: point A to point B with the game's own curve, chaining as the game does. A straight section is made by choosing points that line up. No single-tile road painting, and no straight-mode toggle.
- The box tools (mark to gather, clear, manage walls) are part of phase 4.
- Big cursor, as in VisionNotIncluded: 3, 5, 9 and 21 cells across, moving a block at a time and summarising it.
- Sounds: footsteps by ground, a scanner direction beep (off by default), a height tone, and warning tones for unwalkable cells, deep water and steep slopes. Sound design draws on the Against the Storm, Songs of Conquest, RimWorld and Civilization V mods.
- Trees in the scanner are grouped into forests, but not just by touching: a better clustering of contiguous forest is needed. Every tree is in some entry: a small group is listed on its own, or merged into a group close to it.
- The readout names villagers and animals on the cell, near the end; Ctrl+arrow skips ignore them.
- Scanner top-level categories, each its own: buildings (subcategories as the build menu), construction sites, resources (deposits and pits, forests, forage, fish), animals, raiders (the game's "Raiders", `UnitWidgetDisplayName_Raider`; every hostile unit, invaders too), places (raider camps, animal dens, ruins, salvage and excavation sites), villagers, needs attention.
- The game's map keys are blocked where the mod does the same job (camera, saved camera positions, overlays). The rest, such as control groups, wait for phases 5 and 6.
- Escape while placing the first town centre keeps the game's own options menu, read as a screen.
- Game speed goes on the plain number row, 1 to 5 (changed 2026-12-21, from Shift). Bookmarks move off Shift: Ctrl+Shift with a digit sets one, Ctrl with a digit jumps to it, Alt with a digit gives the way there.

The build order, agreed 2026-12-19:

- [x] 1. The cursor and the cell readout, footsteps and the edge sound, plain movement, Ctrl+arrow skips, coordinates and the number-row keys.
- [x] 2. Placing the town centre.
- [x] 3. The scanner and bookmarks.
- [x] 4. Building placement: rotation, the reasons a spot is refused, the door.
- [x] 5. Roads, walls and gates.
- [x] 6. Fields, graveyards, pastures and orchards.
- [x] 7. Work areas, with the border-style announcements.
- [x] 8. The box tools: mark to gather, clear an area, manage walls.
- [x] 9. The big cursor, the height tone and the warning tones.

How the map core is built (`src/Map`), from the Against the Storm mod's map core:

- `MapScreen` (key `settlement.map`, layer 0) is active whenever a settlement is loaded and its grid exists. The map has the keyboard; Tab enters the HUD (`MapHud`, no stops yet). `MapModes`, `MapKeys` and `MapHud` are ported as they were; `SettlementMap` holds them, with the cursor and the map's keys.
- A cell is a node of the game's pathing grid (`MapGrid`): x east and y north from the playable square's south-west corner. `Cell` looks a cell's facts up live: grid occupants (buildings, roads, walls, bridges, dens), the tree grid, the object space (resources at points, pits and build sites by footprint, animals), villagers, water and biome, fog.
- `CellReadout` is a list of pieces in order: unexplored, buildings, build sites, den, tree, things, ground, animals and villagers, unseen, coordinates. Each piece can give a kind for Ctrl+arrow in place of its text: a tree is "tree" whatever its species, buildings are compared by instance, things by their class.
- The camera eases to each cell through `CameraManager.SetTargetPosition`, and is turned north (`desiredYaw` 180) when a settlement opens.
- The game keeps every key the map does not use. Blocked: the keys of every live mod action, and the game's camera, saved camera position and overlay hotkeys (`MapScreen.ReplacedHotkeys`). Escape on the bare map is the game's.

Decided while building step 1:

- Words the game lacks, in the mod's table: soil, sand and rock for bare ground; "shallow water" (water villagers can walk through) and "river". Deep water is the game's "Water". "Groundwater" for the game's water overlay. "unexplored" for black fog, "unseen" for explored ground out of view. Dens are "Bear Den", "Boar Den", "Deer Den", and the game's own "Wolf Den".
- Bare ground is said only when nothing stands on the cell. Water is always said.
- K says the coordinates. 1 to 5: speeds 0.5, 1, 2, 3 and 5. Shift with 1 to 4: the overlays, fertility, groundwater, desirability (each in percent as the game shows it) and height in metres. Space pauses and resumes through the game's pause signal.
- Footsteps play through Loadstar, else through a Unity audio source (the rig has no audio device). The sounds come from the Against the Storm and Civilization V mods: soil, sand, rock, water, shallow water, river, road, bridge, building, build site, den, tree, rock outcrop, pits, bush and forage. Credits in `licenses/SOUNDS.txt`; `tests/SoundFilesTests.cs` checks every file is used and credited. The game itself has no footstep sounds to borrow.

How placement is built (step 2):

- `GamePointer` patches the game's mouse ray (`MiscUtilities.ScreenPointToRay`) while a tool aims: a ray through the mouse position comes straight down onto the chosen cell. Rays through other screen points (the game's fog check at the corners) are left alone. While the mod clicks, `GameManager.pointerIsOverUI` answers no. Both patches are removed on dispose.
- `PlacementMode` follows the game's `Input_PlaceBuilding` (the first town centre included): it starts when the game starts placing and ends when the game stops, whoever stopped it. It aims at the cell the game snaps the footprint from, so the south-west corner sits on the cursor. Space and Enter push the game's own mouse press and release; R pushes its rotate signal. Escape is the game's: it ends placing, or for the first town centre opens the game's menu over it.
- A move's readout waits until the game's ghost stands on the new spot (at most 10 frames), so the refusal is for that spot. The cursor hands its speech to the mode as a function, composed when spoken.
- The readout's first piece while placing: why the spot is refused, in the game's words from its placement panel (`PlaceableHUDUI.errorText`), the raider camp warning, then the values the game's placement panel shows (for the town centre, fertility and Water Bonus). A valid spot says nothing extra.
- Free building is switched off through the game's own toggle signal when placing starts.
- The game's message box (`UIModalWindowManager`) is a screen: its title and question are the name, then its buttons. Escape presses its close button, which the game takes as No.
- The game's menu (`UIPauseWindow`) is a screen, one page at a time, each named by its header: main menu, save and load lists, the settings pages (read as on the main menu), achievements, confirmations, and its own key capture and key clash windows. Escape there is the game's own, which goes back a page.

Decided or found while building step 2:

- The map screen never came up on a new settlement: `isGameFinishedLoading` is set only by loading a save. The map now waits for `GameManager.gameReadyToPlay`.
- Coordinates count from the town centre's build site as well as the finished town centre: the same middle, so they do not jump when it is built. They do move once, when the town centre is placed.
- Coming back to the map into a mode (No in the town centre box, closing the menu) reads the cursor's cell with the mode's piece, not "Map".
- The size of a building is said when placing starts and after R: "6 by 6", east to west by south to north.
- Not checked yet: the Save page (greyed while placing the first town centre), key capture in the in-game menu, achievements.

How the scanner and bookmarks are built (step 3):

- The scanner core (`src/Map/Scanner/Core`: navigation, search, snapshots, the square geometry, the beep) is the Against the Storm mod's, renamed, with its tests. `MapScanner` hosts it on the map: Ctrl+Page keys for categories, Shift+Page for subcategories, Page for items, Alt+Page for instances, Home jumps, End says the way, Backspace returns, Ctrl+F searches.
- `SettlementScan` lists the eight categories and their backends. Each backend reads one or more of the game's lists live, every key: buildings (`allBuildingsRO`, subcategories by the build menu's categories, named by `GetCategoryString`), build sites, deposits (stone, clay, sand and the ore sites), forests, forage, fish schools, wild animals (dangerous when they carry `AggressiveAnimal`), livestock and pets, raiders and siege engines, villagers, places (raider camps and towers, ruins, salvage and excavation sites, dens). Nothing under fog is listed, except what the player already knows of (their own buildings, villagers), and no wild animal or raider out of view.
- Forests: the explored tree grid is flood-filled, with trees up to two cells apart in the same forest. A forest under 10 trees joins the nearest large forest within 6 cells; otherwise it is listed on its own. An entry says its tree count, and stands at the tree nearest the cursor. The whole scan takes 8 ms on the rig's early map.
- Needs attention reads the same flags the game's warning icons over buildings follow (`buildingWidgetBlackboard`): on fire, condemned, abandoned, at risk of abandonment, unreachable, no workers, cannot work, no firewood, no food, no water, no tools, storage full, rats, unpaid. In "all" a building is one entry with every problem; each problem is also a subcategory. The labels are the mod's own: the game's tooltips for these are full sentences.
- Bookmarks: ten, on the number row. They are the game's own camera bookmarks, kept in its save file (see the log for 2026-12-20).
- Settings: auto move, coordinates in place of directions, compass, the beep and its range; and on the map, long directions ("3 east" in place of "3 e").
- The game's tutorial messages (`UITutorialMessage`) are read as a screen, since they pause the game over the map: the title, the text, Confirm and the toggle that turns tutorials off. Escape presses Confirm. A paragraph the game hides (one carrying a key the player has not bound) is not read.

Decided or found while building step 3:

- No custom categories and no details key yet; both wait until there is something to put in them.
- "1 of 12" counts the instances of one item; villagers each have their own name, so each is an item.
- Closing a prompt from the map with an answer (search results, "Cancelled") no longer says "Map" after it: the map's owed "Map" is dropped when anything answered a key since the return.
- Not checked live yet: the buildings and needs-attention categories, since the rig's settlement has no finished building. They are checked in step 4. Bridges are in the buildings list (from the game's bridge manager, which the building list leaves out); roads are not, since the map reads them on their cells.
- The game-over window is not read yet. Phase 5.

How building placement is built (step 4):

- The game's build menu (`UIBuildingWindow`, B on the map, which the map lets through to the game) is a screen. Its categories are groups that open and close through the game's own category buttons, so opening one closes the other, as in the game. A building is a button: its name, why it is locked in the tooltip's words ("Requires: Saw Pit, Storehouse", or the limit for its kind), and its cost ("Cost: 40 Work, 50 Wood Planks, 15 Stone"). Space reads the game's description. Enter presses the game's button: the window closes and placing starts on the map.
- The build menu's buttons act only if Unity says the left mouse button went down that frame. While the mod presses any control (`Press.Pressing`), `GamePointer` answers that button as down.
- Placing a building reads the building, its size, its doors, then the spot. A door is its side and the cell in front of it, where a road should reach ("door north at 2, 3"), read from the arrows the game puts on its ghost; buildings without arrows (the market) say none. R reads the size and doors again as turned.
- The values the game's placement panel shows follow the refusal, each by the panel's own title: desirability for a home, groundwater for a well, fodder for a barn, a fruit tree's lifespan, fertility for a field (step 6).
- Space or Enter on a good spot says "Shelter placed"; on a refused one, the game's reason. Escape says "Shelter cancelled".
- Every game action goes through the game's own path, so its sounds come along: the placing click and rotation are the game's input signals (its placed and refused sounds hang off the events those raise), the build menu and its categories are pressed, speed uses the same call as the game's speed keys.
- Also read now: the game-over window (its line, the settlement's stats and its three buttons). A window that ignores its parents' fading (`CanvasGroup.ignoreParentGroups`) is no longer taken for hidden when the HUD under it is faded out.

Decided or found while building step 4:

- The build menu is read as the game's own window, opened with the game's B. The HUD's toolbar comes in phase 5.
- Every building is locked until the town centre stands, and the town centre needs logs and stone that only the harvest tool (step 8) can get gathered. On the rig the town centre was finished through the game's own free-buildings switch, which also makes every building finish at once.
- A graveyard and other resizable buildings start the game's resizable placement, which is step 6.
- The game's Alt while placing (another look for the same building) is left to the game.

How roads, walls and gates are built (step 5):

- Every kind of placing the game does is followed by its own map mode (`FollowingMode`): a building (`PlacementMode`), a run of road, wall or bridge (`SegmentMode`, over `Input_PlaceSegments`). Placing kinds the map does not follow yet (flattening the ground) are left to the game.
- A run is two presses of Space: "start set", then the run is laid ("Dirt Road placed"). While a start is set, the readout leads with the run's length in cells and the game's refusal ("1 cell, Under Minimum Size"). Enter lays and stops. Escape with a start set clears it ("start cleared"); otherwise it stops placing.
- Roads go on from where they ended, as the game's do; walls and bridges start afresh. The road's curve is the game's own. The game runs a wall in one of the eight compass directions from its start, so a run to a cell off those lines ends on the nearest one.
- Gates are buildings. The game puts a gate on the wall nearest the mouse, so a gate's readout waits for a frame after each move rather than for its ghost to stand on the aimed cell.
- Roads are read on the map: a road is a curve of the game's, not a building on the grid, so a cell asks the game's own road test (`SplineRoadManager.RectOverlapsExistingRoad`). The readout names it ("Dirt Road") and drops the ground word; Ctrl+arrow follows a road and stops where it ends; the footstep is the road's.
- After something was placed, Escape says "finished", not "cancelled".

Decided or found while building step 5:

- Bridges are not checked on the rig yet: no water near the rig's town centre.
- The build menu's type-ahead cannot find a building inside a closed category: the game hides a closed category's buildings.
- Roads are not in the scanner's buildings: the game keeps them apart from its buildings list.
- The rig's settlement dies if left running between tests; it is kept paused.

How fields, graveyards, pastures and orchards are built (step 6):

- Crop fields and graveyards are the game's resizable placing (`Input_PlaceResizeable`), followed by `AreaMode`. Space sets the first corner ("corner set"), then the cursor drags the far corner and the readout leads with the size ("6 by 5"), the game's refusal with the limit ("Under Minimum Size, at least 5 by 5"), then the panel's values. Space again places it ("Crop Field placed"); the game stays in placing for another. Enter places and stops. Escape with a corner set clears it ("corner cleared"); otherwise it stops.
- A field's fertility is on the game's fertility panel, not its sliders: "Fertility 53%, Workers 2, Yield 115 to 368" while dragging, the fertility alone before the first corner. A refused field's yield, which the game shows as a dash, is not said.
- A pasture is a herd's grazing area, set from its barn (`Input_PlaceGrazingArea`, followed by `GrazingMode`): a fixed square, 15 by 15 for cattle, held by its south-west corner like a building. Space or Enter sets it ("grazing area set") and the game stops placing.
- Orchards are the game's building placing with a square of trees at once (the arborist's 1 to 3 trees a side). The size said is the whole square's, each tree being 2 by 2.
- On the map: a crop field or graveyard names itself on its cells and drops the ground word; Ctrl+arrow stops at its edges. A pasture is said as "Barn grazing area" before what lies in it, ground and trees included. A planted fruit tree is read as a tree by its own name ("Apple Tree"); Ctrl+arrow tells an orchard from a forest.

Decided or found while building step 6:

- Fields and graveyards are not grid occupants: a cell asks the game's lists (`cropFieldsRO` with their bounds, `graveyardsRO` with their grid colliders). Pastures come from the herds (`animalManager.herds`, `grazingBounds`); fruit trees from `fruitTreeResourceInstancesRO`, two cells square by their grid collider.
- The first corner's press is judged by whether the game started a rectangle, not by the ghost's validity, which says "Under Minimum Size" before any corner exists.
- The barn's "Set Grazing Area" and the arborist's tree count are in their buildings' windows, which come in phase 5. Checked on the rig by starting both from the dev console.

How work areas are built (step 7):

- Borders, as the Civilization V mod announces territory: when the cursor steps into a work area it was not in, the readout begins with "Hunter Cabin work area", once. Stepping out of the last one says "unworked", once. Moving about inside, or from one area into another that overlaps it, says nothing more. The circles are the game's (`resourceManager.workAreasRO`), tested flat as the game draws them. The cursor keeps only which areas held its last cell (`WorkAreaBorders`); Ctrl+arrow does not stop at borders.
- Placing a work-area building (hunter, forager, work camp, fishing shack and dock, market, rat catcher, arborist) says the area's radius when placing starts ("work area radius 20 cells"), and each spot then says what the area would hold.
- What an area holds is read from the same game calls its panel makes, since several panels show amounts only as icons. A hunter: the deer, boar, wolves and bears in range, each by the arrow the panel shows for it ("no game" for none), and the trap by its arrow ("Deer High, Animal Trap Low"). A forager: each kind of forage the panel grades low, medium or high, then "Developed Land 2%". The panels' arrows are the game's desirability arrows; they are said as Very Low, Low, Medium, High and Very High, the game's settings words (Very Low is the mod's). A work camp and a fishing shack: their panels' own lines ("Forestry Survey, Fertility 88%").
- Moving a work area (the game's `Input_MoveWorkArea`) is followed by `WorkAreaMode`: the area's middle follows the cursor's cell, each move reads what it would hold there, Space or Enter set it with the game's click ("work area moved"), Escape is the game's, which puts it back ("work area unchanged"). The area being moved has no border of its own while it follows the cursor.

Decided or found while building step 7:

- A moved work area can never be refused in this build: the game's overlap distance is zero for every building. So setting one always succeeds.
- Markets, rat catchers and arborists have no panel; only their radius is said.
- The town centre's own hunting, fishing and forage panels are not read yet: its readout is already long.
- Not checked on the rig: fishing shacks (no water near the rig's town centre). Moving a work area is started from a building's window, which comes in phase 5; it was checked by starting the game's state from the dev console.
- After a hot reload, and when a settlement opens, the first move announces the area the cursor is already in.

How the box tools are built (step 8):

- The game's harvest, clear and manage tools are followed by `BoxMode` while they are on (`Input_HarvestArea`, `Input_ClearArea`, `Input_ManageMode`, turned on with the game's own keys). Space sets a corner, then selects from it to the cursor ("3 by 4 selected"); Shift+Space does the same but takes things out ("1 by 1 removed"), as the game's Shift does. While a corner is set the readout leads with the box's size. Escape with a corner set clears it; otherwise it is the game's, which turns the tool off ("Harvest finished").
- The game selects with a box on the screen: it turns the box's corners into a rectangle on the ground (`GetHighlightRect_WorldSpace`), then drops whatever lies outside the box on the screen. While the mod selects, `GamePointer` answers the ground rectangle with the cells' own, the screen filter with none (the game's own "no filter" is an empty rect; `UIObjectSelection.SelectedObjectIsValid` lacked that rule and is patched to keep it), and Shift as held for a removal. The mod then pushes the signal the game's drag ends with (`AreaSelectedSignal`), so the selection, its sounds and panels are the game's. The area may run off the screen.
- Tab with a box tool on reaches the tool's own windows as the map's first HUD stop: the kinds it selects (the game's checkboxes: trees, stones, bushes, berries, and for clear walls, roads and buildings; for manage one of decorations, plazas, roads, shelters, towers, walls), then, once something is selected, the game's panel for it: Clear and Cancel, or Prioritize, Salvage, Rebuild, Upgrade and Cancel. Salvage asks the game's confirmation, read as the message box.
- On the map, a cell says "marked for harvest" or "marked for clearing" after what lies on it; Ctrl+arrow stops at the edge of a marked area. A forest tree is an object of its own only once it has been marked; planted fruit trees are left out.
- The flatten tool is the game's resizable placing, so it is followed as a field is ("Flatten Tool placed").

Decided or found while building step 8:

- The tool windows' text about dragging with the mouse and holding Shift is not read: the mod's keys differ.
- Harvest marks at once and has no panel. Clear and manage gather a selection, and act only through their panel's buttons.
- The game marks trees in the way of a placed orchard for clearing on its own.
- Not checked: upgrade and rebuild in manage (the rig's fence cannot be upgraded), and a flatten site on the map (free building finishes it at once on the rig).

How the big cursor and the tones are built (step 9):

- The big cursor is VisionNotIncluded's: Shift+Up and Shift+Down make it 1, 3, 5, 9 or 21 cells across ("5 by 5"); at either end the key does nothing. It stays centred on the cursor's cell and the arrows move it a whole square, stopping with its square at the map's edge. Skips, the scanner and bookmarks still land on a cell, then read the square.
- The square is read as a summary: how much is unexplored, how much is unseen, then of the explored cells the buildings, build sites, fields, graveyards, pastures and dens (each counted once, most first: "1 Town Center, 2 Crop Field"), the trees ("30 trees"), the things by name ("3 Rock"), the ground and water by share ("soil 100%"), the villagers and the animals, then the coordinates. A 21 by 21 square takes about 24 ms.
- With a box tool on, Enter takes the big cursor's square (until 2026-12-24 Space did). Placing a building, a road or a field, and moving a work area, use one cell whatever the size.
- The height tone is the Songs of Conquest mod's glide, made in code: a step to higher ground glides up from C5, to lower ground down, a semitone a metre, at most an octave, 250 ms. Level ground and jumps play nothing.
- Warnings: land no one can walk on plays the thud (the Against the Storm mod's "big thud", already the map edge's sound) in place of its footstep. Ground too steep for the game's grid things (its own test, `PlacementValidityHelper`) plays a short low buzz after the footstep, made in code. Deep water keeps its own footstep, apart from shallow water's, as in the Against the Storm mod.
- The tones come a tenth of a second after the footstep; on steep ground the glide waits for the buzz. Each has a setting, on by default ("Height tone", "Warning sounds"); the footsteps' volume is theirs.

Decided or found while building step 9:

- The height tone follows the change from the last cell, as in the Songs of Conquest mod, which moved from absolute height tones to glides. The number-row height key still says the height itself.
- Ctrl+Shift+Down goes straight back to one cell, as in VisionNotIncluded.
- Decided with the owner after phase 4: grades, not counts, for a hunter's animals, as for forage; "unworked" on leaving the last work area; deep water keeps its footstep as its warning; the height tone stays a glide on change; Tab into a box tool's window is right. The tools should follow VisionNotIncluded's extensive tool design wherever it fits.
- Not checked by ear: the rig has no audio device. What played was read back from the mod (the glide's steps, the buzz, the thud's footstep name).

Follow-ups from VisionNotIncluded's tools, chosen with the owner after phase 4:

- Box tools say what a box caught. Harvest: "3 by 4, 10 marked", the things in the box now marked for harvest, each once, trees and pits included; Shift+Space: "3 by 4, 4 unmarked". Clear and manage: "3 by 4, 6 selected", the whole selection the tool's panel will act on; Shift+Space: "1 by 1 removed, 2 selected". Said once the game has finished: harvest marks trees over a few frames and ends with a callback, which the mod wraps.
- With clear or manage on, a cell holding something in the tool's selection says "selected" (the game's `selectedObjs`), and Ctrl+arrow stops at the selection's edge.
- Shift+R turns a building the other way, as the game's "Rotate Building Opposite".
- The game's own sounds for the tools' steps: its click when a box's corner is set and when the box is taken. The game's grid tick and its button click are the same clip in this build ("general_click"). The game has no refusal sound: refusals stay speech.
- Wall rectangles, as VisionNotIncluded's Ctrl+G: Ctrl+G while laying a wall switches between a line and a hollow rectangle ("hollow rectangle", kept for the session). In a rectangle Space sets a corner, the readout leads with "hollow 5 by 4, 14 cells", and the second press lays the four sides as four of the game's runs, a few frames apart so its wall builder follows the pointer. The game refuses a run that starts on a wall ("Obstructed By Wall"), so the sides share no cell: the south side is whole, the others start a cell along; the game joins the corners. A side refused stops the rest: "2 of 4 sides placed, Obstructed By Building".
- The ruler, VisionNotIncluded's: Ctrl+B sets an unseen cross along the cursor's row and column ("ruler set"), Ctrl+Shift+B clears it. One at a time, for the settlement it was set in; a hot reload clears it. Moving plays a pluck with the footstep, before the height tone: a low one within a cell of a line, a high one on a line, two notes at the crossing, all made in code (the game has nothing like VisionNotIncluded's plucked sound). Ctrl+arrow stops on stepping onto a line, and at the crossing.
- Left for phase 5: which service buildings cover a cell. The game has no general service radius. What it has: entertainment and spirituality buildings work best within a radius of a number of homes (`Building.entertainmentRadius`, `spiritualityRadius`, 50 m by default; their panel's tooltip says it), markets raise taxes for homes in range (`strategicPlanningRadius`), and towers, dog houses and apiaries have ranges of their own. Wells, healers and the rest are reached by walking. Coverage will be read with those buildings' panels, and on the map as work areas are.
- Not chosen: a separate "nothing to select" (the count says 0), and naming the tool's switched-off kinds on entry.

### Phase 5: the game's screens

The HUD, building panels, the town overview, villagers, trade, knowledge, notifications and events, tooltips, items.

Split with the owner on 2026-12-19: what follows designs already settled (the Against the Storm mod's HUD stops, building panels, events and history; the Civ V mod's tech tree; the core's screens and generic window reader) is built without asking. What needs the owner is kept as a short list for them.

Decided with the owner:

- Enter on a map cell: with one thing there (a building, a villager, an animal, a resource), its panel opens straight away. With more than one, a list of them to pick from.
- T on the map speaks the time: date, season, speed, paused. S speaks the status: population, happiness and health, food, gold and defense. Everything on the game's top bar is also a Tab stop in the HUD.
- The tech tree is navigated as the Civ V mod navigates its tech tree.
- Notifications: the mod speaks what the game shows, and the game's own notification switches decide what that is. Only the mod's own announcements get switches in the mod's settings.
- The game's window keys (the bottom bars' letters) move to the function row. The exact layout is for the owner to confirm.

Decided with the owner on 2026-12-20, after the first half was built:

- Window keys: the game's keys are not kept unless they make sense. The function keys are discoverable in order: the eleven windows go on F1 to F11, unshifted, grouped by use (only six of them are on the bottom bar). F12 is free for the mod. The game's F6 to F9 soldier keys are not kept.
- F9's speech reset is removed from the mod's keys; it stays a dev server function (`ff.py input speech.reset`, debug builds only).
- The game's letter keys: a full key list at the end, worked through in groups.
- S leaves defense out; phase 6 covers it.
- Knowledge keeps the mod's category names and status words.
- Crop rotation: each slot is a stop; Enter opens a list of the crops (and fallow) and the pick sets the slot through the game's own handling.
- Service coverage, all of: a cell readout section naming the services that reach a cell (or are missing); a line in a service building's panel with how many houses it covers; while placing one, how many houses its reach would cover at the cursor. Houses missing a service are already in the scanner's attention category (the game's warning icons).
- Objectives: a HUD stop with the current objective and its tasks, a line each, done or not.
- Trade: the buy and sell window says the arrow and the inventory once; the price tooltip drops "Click to open..."; moving onto a trader's tab no longer switches trader, Enter does. The Request Item tooltip stays as it is.
- Fix: the crop field's "I" button named from its tooltip; the military panel's "Capacity:" joined to its value; an upgrade's "Requires:", "Cost:", "Bonus:" read with their values; no "Map, Town Center" between the tutorial list and a tutorial.

Decided with the owner later on 2026-12-20, on the game's keys and the last of phase 5:

- The game's window letters (R, P, O, Y, J, L, M) are blocked on the map: the function keys replace them. The bottom bar names the function key instead of the letter. B stays the game's build menu.
- T goes back to the game (flatten); the time joins S, said before the status.
- The game's tool letters stay: H, C, X, N, V and T.
- Blocked on the map: right bracket (hides the interface the mod reads), period (shows dropped items while held), backquote (free building). Delete, minus and equals stay the game's.
- A planted crop moves a month at a time with Left and Right, saying its new months.

The plan, in order:

- [x] T and S, and the top bar as a HUD stop.
- [x] Notifications spoken queued, with the history on Alt+Up and Alt+Down and a jump to an event's place.
- [x] Enter on a cell: open, or a list to pick from. The panels that opens: buildings, build sites, villagers, animals, resources, crop fields, graveyards, ruins, wagons.
- [x] Building panels as sections, as the Against the Storm mod's.
- [x] The bottom bars as a HUD stop, and their windows on the function row (provisional keys).
- [x] The event windows and the raider warning, and the game's short feedback messages.
- [x] The town overview and its tabs, the annual report, achievements.
- [x] The rest of the game's windows: the villager list, the tutorial list. (The game's `UIEventLogWindow` is never made: no event log to read.)
- [x] Trade at the trading post.
- [x] Knowledge, the tech tree.

How notifications are built:

- The Against the Storm mod's event core is ported as it was (`src/Events/Core`, with its tests): lines gathered for a quarter second, identical ones said once with a count ("Villager died x3"), spoken queued, kept with their cell in a history of 200 that starts over with each settlement. Alt+Up and Alt+Down step through it anywhere in a settlement, under panels too; Shift+Home moves the map cursor to the line's place, through the scanner's jump so Backspace comes back ("No location" when it has none).
- The game's notifications are its "blurbs". The game checks its own switches before making one, then hands it to `UIBlurbDisplay.InstantiateNewBlurb`, which the mod patches: the title is spoken, the description kept after it in the history, the place is the cell of what it is about (the building, villager, herd's barn, wagon, the place of a death). The mod has no switches for them.
- A notification already up that the game updates in place (a fight going on) is said again only when its title changes. One that adds to a count (another death) is said.
- For three seconds after a settlement loads nothing is said; the game replays its standing notifications then, and they are said after as one line, "Alerts: ...".
- The game's short messages after an action ("Not Enough Gold Available", "Crop field has no room") are spoken, from `UIDirectFeedback.Init`. Placement's two (an invalid spot, fog) are left out: placing says its own refusals.
- The game's hints ("Build Sites need resources, but none have been selected for harvest!") are spoken the same way, from `UIHintMessage.Initalize`, with the place of what they are about.
- The guided start's objectives are spoken as the game changes its checklist, from `UIBlurbObjectives.UpdateAllObjectives`: "Done: Construct Stockyard", then "Objective: Wells, Construct Basic Well" with the tasks not yet done; the subheading is kept in the history. The game keys most objectives by an empty id, so the mod tells them apart by their names' keys. Nothing is said while a save loads. They are also a HUD stop between the top and bottom bars: the objective, then its tasks a line each ("Select Crop Field, done"), then the side objective the same way.
- The raider warning ("Increased Raider Activity" and the game's text) goes to the history always. With the game set not to pause for it, the window opens and closes in one call, so the line is spoken; otherwise its screen reads it.

The event windows (immigrants, more arrivals, a ransom, a relic dug up, raiders defeated, salvage, the raider warning) are one generic screen, `EventWindowScreen`: the title as its name, then the game's text and buttons in order. Escape presses OK on the windows that have one; the ones that ask have none, so the player answers.

How the panels are built:

- Enter on the map gathers what the game could select on the cursor's cell: buildings, build sites, a field or graveyard, a den, a tree, things, animals, villagers, wagons. One opens at once; more give a list to pick from, which reads the cell again when picked. Selection goes through the game's own calls (`SelectGameObject`, `SelectVillager`); a wild tree is turned into an object first with the game's own `GetClickedTerrainTree`, as its click does.
- The game keeps one selection window per kind (`UIWindowManager.windowInstances`); one screen, `SelectionScreen`, follows whichever is open, named by what it shows. Escape is the game's: it closes the panel's own menus, then lets go of the selection.
- The town centre has no panel: selecting it opens the town overview.
- A building panel is read by the generic reader with a few handlers (`PanelSections`): its folding sections (occupancy, production, storage, the last year, details) are Tab stops; a workshop's recipes are one line each ("Meat 30, Pelts 2 from Carcasses 1, Work Rate: 80%"), a slider where the game lets the player share work between them; workers by name and task, Enter selecting them as the game's click does, with the game's button to take one out.
- An upgrade's columns (requirements, cost, bonuses; the town centre's too) are not lines of their own: each heading is said on entering its rows ("Upgrade Cost, 10 Wood Planks").
- A crop field's yield factors read name first.
- A crop field's rotation (`CropRotation`): each year is a line, "Year I, Beans, Field Maintenance"; each crop planted follows it, "Beans, March to September". Enter on a year does what a click on its bar does, selecting it, and the game opens its crop choices: a screen of their own (`CropChoiceScreen`), a crop a line, locked ones refused with the game's reason. Enter plants one where the year has room (the game says when it has none) and closes the choices; Escape closes them as a click elsewhere does. Enter on a planted crop selects it, and the game's Clear Selected Crop button takes it out ("Beans removed"). The game's clear works by where the mouse is, so the mod calls the clear its click handler calls. Left and Right on a planted crop plant it a month earlier or later through the game's own drag ("Beans, April to August"); the game stops it at its neighbours and the year's ends. The bar is the year less the game's winter cut-off (300 days), which the months are now counted on. The field's workers read "Max Workers: 4" and a stepper, "Assigned Workers, 2 / 2", Left and Right pressing the game's unnamed minus and plus. Add Clay and Add Sand carry their amounts and say what a press changed ("Clay 10"; adding sand first takes back clay, "Clay 0").
- Service coverage (`Coverage`), for water, the market, entertainment and spirituality, as the game decides each: a well's reach, the market each home is shared out to, the homes an entertainment or spiritual building counts each month. A home's cell names the services of the town's that miss it, after its building ("no Market"); a service it has, or one the town lacks, is not said. A service building's panel ends with "12 residences in reach". Placing one adds "12 residences in reach, 4 new" to the values, new being the homes no building of its kind reaches now; the market uses the game's own sharing out between markets. Homes missing a service are found with the scanner's attention category.
- Relocating: a building's, a graveyard's or a planted bush's Relocate starts the game's relocation (`Input_RelocateObject`), followed by the same mode as placing a building: the cursor holds it, Space or Enter sets it, the game's refusals are said.
- Exploration points (the game's explore flags, V or the bottom bar's Set Exploration Point): `ExploreMode` follows the game's `Input_ExploreMode` while it sets explore flags (its other commands are combat's). Space sets one and goes on, Enter sets one and stops, "exploration point set"; the game sets none where villagers have no way, and the mod says "unreachable". A flag is named on its cell ("Explore Flag", the title its window shows), listed in the scanner under Places, Exploration Points, and Enter opens its window (`ExploreFlagScreen`: the flag's own window, not the selection panel), whose Move Flag hands over to the same mode for one flag.
- The top bar's hover windows: Space on food, the sick, knowledge or happiness opens the window the game shows while the mouse rests there (food stores by kind, the sick and bedridden, knowledge, happiness and what it gives), read in order; Escape closes it as the mouse leaving does. The mod's pointer stays on the value while the window is open (`FocusShow.Hold`), or the game would close it as focus leaves the line.
- A compost yard: its piles under their heading ("Compost Pile Status, Empty, 0%"), Auto-Compost's choice named by its switch and shown only while it is on. Its Apply Compost (`Input_AddCompostToField`) opens a list of every crop field, nearest the yard first ("Crop Field, 12, minus 4, Fertility 52%, Add Compost"); Enter presses the field's own button where the game shows it, else raises what that button raises (the game shows buttons only over fields in view); a greyed one says the game's "No Compost" or "Compost Queued". Escape stops.
- The game's window for choosing a building (which barn takes livestock bought at the trading post): its title, the building shown as a stepper by name and place with the window's count ("Barn, 12, minus 4, 1/3"), Left and Right pressing its arrows, then Confirm and Cancel.

The building panels' audit, every building the game has (2026-12-20, after the owner asked that only combat be left):

- The top: the help toggle is "Hints", the production toggle "Production, on" while the building works, desirability one line with its tiers ("Desirability: -28%, II 30%, III 60%, IV 80%, V 100%"), the cycle arrows "Previous building" and "Next building". The category icon and the repeated title are left out.
- Sections with nothing to say (one text at most and no tooltip) are left out. Occupancy is a stepper, "Workers, 0/4, 3 open", Left and Right pressing the game's buttons. Bar groups (a shelter's basic needs, a building's state breakdown) drop their title line, or go whole when they have no bars.
- Recipes say what they take and what stops them ("Tools 1 from Iron 4, Coal 1, Work Rate: 0%, Production Halted: Iron, Coal"); a recipe's slider says "Production Ratio 1". Heavy tools: a toggle "Heavy Tools x1, 100%". A work camp's ratio says both sides ("Logs 1, Stone 2").
- Storage: a category is a switch, on, "some" or off, pressing the game's box; an item is "Grain 0", a switch the same way, Backspace opening the game's storage limits for it and Space its tooltip. Worn or broken items are named by their tooltip. The storage limits window (`ItemDetailsScreen`): Minimum Quota and Maximum Quota as steppers, Space their tooltip.
- Barrels: stocking as a toggle, the total bonus, "Barrel Durability Remaining, 3/5, wears".
- A forager's plants: "Berries, abundance 2 of 3", a toggle. An arborist's: "Plant Apple Trees, Trees: 0, [Sept - Oct]". The academy's paper, the temple's name field, relic slots (a dropdown where the game lets one be chosen), livestock sliders named by their buttons, a villager's carried goods under their kinds.
- A villager: Follow and Shelter, hunger, warmth, happiness and health with their values.
- A build site: Salvage, "Next builder", "Builders, 2 / 4" as a stepper, the required resources.
- The storage cart: its cell lists it (the game keeps wagons off the cell grid, so the mod finds them by their bounds), and its Move Building is followed as placing is (`MobileMoveMode`): Space or Enter sends it, "Storage Cart on its way". A graveyard's plots are no longer each listed on Enter.
- The victory window (`VictoryScreen`): its figures a line each, Continue and Return To Menu.
- Long tooltip descriptions used as names are swapped for the game's own short term when it has one (`GameText.ShortFor`: "Herd Size" for the sentence describing it). Lines the game breaks inside one value are joined with a comma ("Healed This Year: 0, Healed Last Year: 0"). Texts of markup or punctuation only are not read. A part ending in a colon joins its value with a space.
- Left as the game has them: the healer's slot lines ("Slot Disabled", "Unfilled"), the kennel's buttons named by their tooltip sentences, the healer's medicine line. Barracks and cavalry companies are phase 6.

Performance in a large town: three screens that look for the settings window searched the whole scene every half second, about 200 ms each, which made the game stutter. They now look where the game keeps that window, under a millisecond.

A performance pass against a busy town followed (2026-12-20). The town is made by cheats on the rig (`tools/rig/busytown.py`): 362 buildings, 116 crop fields, 326 fruit trees, 512 villagers, the whole map revealed. `tools/rig/perfrun.py` presses the mod's keys across it and prints how long each key and each screen's read took. What it found, and what was done:

- No scene-wide search is left. A search of the whole scene costs 200 to 350 ms. The top bar, the objectives, the two bottom bars, the victory and game-over windows and the compost list each made one: on the first S, the first Tab into the HUD, once a settlement, and twice a second while the compost list was open. Each now asks the game where it keeps the thing (`FfState.RootWindow`, the toolbar canvas, a crop field's own widget handler).
- The big cursor took 110 to 150 ms a move at 21 cells across: every cell walked every villager and every fruit tree. A readout of many cells now shares one `CellScope`, which walks each of the game's lists once. 11 to 13 ms. A skip (Ctrl+arrow) reads ahead in stretches of 16 cells the same way.
- A scanner key took 40 to 60 ms, since every key scans the whole map afresh. Names are now translated and cleaned once a frame per kind of thing (`GameNames`), the forest sweep reads the tree grid in place instead of copying a large struct per cell, the lines for buildings with a problem are put together once per kind, and the fog test no longer asks the terrain for a height. About 22 ms. Each backend is timed, so a slow one is named in the log.
- The generic reader (`ViewReader`) is what a long list costs. The Crop Summary tab with 116 fields is 5,700 interface objects and 816 lines, read in full at 51 ms, twice a second and on every key. Now: whether an object is shown is worked out once per object per read, not by climbing its ancestors for every control (`GraphBuilderControls.BeginBuild`); the objects that hold a control are found once per read; a control's name is found once; an object's components are fetched once. 35 ms. And a screen that is slow to read is read less often while idle (`GraphNavigator.IdleRenderPace`: at most one part in 25 of the time, no less often than every 2 seconds), so that tab is read about once a second. A key still reads at once.
- The mod's tick at the game's top speed in that town: 0.2 ms and 22 bytes of garbage a frame, against the game's 39 KB. The scene's name and the input state search no longer make garbage every frame.
- Not the mod's: opening a building's panel (30 to 150 ms) and switching to a heavy tab (400 ms for Crop Summary) are the game building its own windows. The mod's part of opening a panel is under 3 ms. The first frames after 512 villagers were spawned took 22 seconds each, the game settling them; after that it ran at the rig's frame cap.
- The hitch log now names the slowest piece of the mod in a slow frame (a key, a screen's read, a scan, a notification hook), and logs any piece over 50 ms as `[slow]`.
- The Crop Summary tab, as the owner chose: a field is one group, "Crop Field #3, 9 x 9, Workers 4 / 4, Max Workers: 8", closed until Right opens it (`OverviewPages.CropField`). Inside: each year the game shows as a line ("Year I, Beans, March to July"), the field's diseases, the game's Expand as a switch (the game swaps it for a button with no name that folds the years away; the two are one switch), and Go to Crop Field. Years are read here and edited in the field's own panel; the summary's Clear Selected Crop has nothing to act on and is left out. The yield at the top is one line, "Estimated Yearly Yield: 0 / 0" (the game draws the label and the numbers as two groups). 119 lines for 116 fields where there were 816, and the tab's read is 10 ms.
- Found on the way: the scanner named raiders by their code tag ("RaiderUnit_Warrior"). It now says the game's name ("Raider Warrior").
- A second run with roads (2026-12-20): `busytown.py roads` lays dirt roads by the mod's keys in the gaps between the middle lots, 1,406 road cells. Saved as the rig's `busy-town-roads` snapshot. The cursor's steps and skips stay at 3 to 9 ms on average, so the road test on each cell costs nothing to notice. The scanner's keys average 30 to 57 ms, its first press 276 ms. The slow keys are Down on a window's tab list, up to a second: the tab opens as focus lands on it, and the game's own switch, timed without the mod, is as slow (Crop Summary 566 ms, Military 426 ms, Professions 161 ms).
- Found on that run: 500 new arrivals standing on the town centre are all named on its cell, as they should be. A cap of five names with a count of the rest was tried and taken out: the mod never hides information from the player.

The generic reader learned four things on the way, for every screen (and one fix: the pointer the mod moves over a focused control selected it, which opened things that open on selection, such as a crop field's year; a hover now selects nothing):

- A part with a game tooltip and no control inside (an item icon and its count, a need's bar) is one line, named by the tooltip's first line where the part shows no words; Space reads the whole tooltip. A label whose value is only in the tooltip ("Stocked Shelters:") takes the value.
- A horizontal row of two to four texts is one line ("0 villager(s) are sick.").
- A control named only by its tooltip takes the tooltip's first line when the tooltip is longer than one paragraph (policies). A row of the game's own toggles is no label's row (the town centre's bell toggles were named by the tier text beside them).
- A text ending in a colon with its value beside or below it, and nothing else in their group but maybe an info icon, is one line ("Capacity: 0 / 0", "Environment Fertility Factor: 42%"), the value's tooltip or else the icon's on Space.

How the overview and windows are built:

- The town overview (`TownOverviewScreen`): its eight tabs are the first stop, the open tab's page the second. Settlement items read each item by name and count, with "Production Halted" and "No Storage Depots"; the view options are switches. Professions are steppers: Left and Right press the game's minus and plus; the laborers' row holds the auto-refill switch.
- The annual report and achievements are `GameWindowScreen`s. The report's tables are read a row a line, each figure after its column's name, zeros left out ("Protein, Produced: 50, Consumed: 36"); its graph is left out.
- The bottom bars are the HUD's second stop: the game's window and tool buttons, each named by its tooltip, then the game's key for it.
- Window keys, anywhere in a settlement, chosen with the owner: F1 town, F2 happiness, F3 policies, F4 professions, F5 items, F6 crops, F7 knowledge, F8 military, F9 the annual report, F10 achievements, F11 tutorials. Each sends the game's own signal where the game has a key. The game's F6 to F9 (selecting soldiers) give way. F12 is free.

How the knowledge tree is built (`KnowledgeScreen`), after the Civ V mod's:

- The game draws tiers as bands, tier 1 at the bottom, and the five categories side by side. Grid mode, the default: Left and Right along a row, Up and Down to the nearest technology in the next row, keeping the column of the last Left or Right. Space switches to tree mode: Up to what the technology unlocks, Down to what it needs, Left and Right among the ones reached that way. Moving into another tier or category says it first ("Tier 2, Agriculture, ..."). Up and Down stop at the ends; Left and Right go round a row.
- A technology reads its name, its rank when it has several, "researched", "available" or "locked, needs Smithing, Tier 2 Town Center or 9 knowledge invested", then the game's description and the next rank's. The status words are the mod's, short, because the game's tooltip is written for the mouse ("Left-click to research this technology").
- Enter clicks the technology as the game does, and says the new rank and the knowledge left; a refused one says why (the game's "Additional Knowledge is required"). The second stop holds the game's knowledge lines and its Confirm and Undo buttons. Escape is the game's own: it closes, or opens its dialog about unconfirmed points, which is read in place.
- The five category names are the mod's: the game shows them only as colours. Type-ahead finds a technology by name.

The villager picker (`VillagerListScreen`), opened by a building's empty worker place: a line a villager (name, profession, schooling, bedridden, commute), read from the list's data because the game draws only the rows on screen. Enter employs: the game's selection of the row, then its Confirm. The sort buttons are named by their columns. Escape presses Cancel.

The tutorial list is a `GameWindowScreen`; Enter on a title opens that tutorial in the tutorial screen. Its bottom bar button is named "Tutorials / Hints", and F11 presses it.

How trade is built (`TradeScreen`, `TradeMenuScreen`):

- The trading post makes its own window, not the selection panel; the screen finds it through the town's trading posts. Escape presses its close button: the game has no key for it.
- Three stops. The trader: the visiting traders as tabs when there are several (named by the merchant), who is shown and when they leave, the gold on both sides, Transfer Gold, Upgrade. The goods: a table, a row a good, its cells under the game's column headings (Town Storage, Your Inventory, Buy/Sell, Trader's Inventory), then Transfer Items, Keep In Stock and Request Item. Enter anywhere on a row is the game's Buy/Sell button; a refused one says the game's reason. The building: workers, the upgrade, relocate and salvage.
- The small windows (buy and sell, transfer goods or gold, relic, tome) are their own screen over it, so closing one returns to the good. Escape presses their close button. The buy and sell slider says "Buy 5" or "Sell 3": Left buys, Right sells, as drawn; Buy All and Sell All say where they set it. Each side of the buy and sell window is one line, the inventory and whether the merchant buys or sells ("Trading Post Inventory: 0 Coal, Merchant Is Not Buying This Item"); the price is "Offered Price, 7", without the game's "Click to open Buy / Sell window", here and on Space in the table. A trader's tab switches trader on Enter only.

How the top bar is built:

- S, the time then the status. The time: "Paused, Early Spring - Year 1, April 9, Freezing Temp, Moderate Breeze, Speed 0.5". The season and year are the game's own string (`TimeManager.realWorldSeasonString`), the month its own name, the weather its own words.
- The status: "12 villagers, housing 0, Happiness 0%, 0 sick, Food 5 months, spoilage 0, Gold 0, 0 last month", then the game's raid warning while one shows. The game has no defense value on its bar, so S has none.
- The HUD's first stop (Tab) is the bar, a line a value: the time, villagers, happiness, the sick, knowledge with the months to the next point, food, the six resources by their game names, gold, the Annual Report button. Space on villagers reads the game's tooltip: age brackets, villagers, housing, fit to work, tools, schooling.

### Phase 6: combat

Raids and their direction, towers, walls and the bell, then unit control: selection, control groups, orders, stances, the barracks flag, raider camps.

Researched on 2026-12-20, code and rig, nothing built yet. The research is in `docs/research/combat/`:

- `unit-control.md`: selecting, control groups, every order, formations, flags.
- `military.md`: barracks, companies, soldier types, recruiting, pay, the military windows.
- `raids.md`: how raids are scheduled, spawn, fight, retreat and end; armies, ransom, camps, predators; what the game shows and hides.
- `defenses.md`: towers, the town centre, the bell, walls, gates, enclosure, damage and repair.
- `fight-and-info.md`: the damage model, what the game shows about a unit, sounds, and the mod's seams.
- `raid-data.md`: every raid of every difficulty, read from the live game.
- `live-checks.md`: what was tried on the rig, what the mod says today, and what is still unchecked.

What the research settles:

- The orders that exist: move, attack-move, attack a target, three stances (Offensive, Defensive, Hold Position), retreat to the barracks, and the company's combat flag. There is no stop, patrol, guard or queue. The "Rally Stance" key makes a flag that draws no one: leave it out.
- The game says nothing when an order is refused and little when it is taken. The mod reads the result back and says it: who was ordered, and where they were really sent, since an unwalkable cell moves the destination silently.
- Selecting, control groups, stances, move, attack-move and the combat flag all go through the game's own signals with the mod's pointer aimed. Checked on the rig.
- An attack order cannot: the game's right-click did not pick a raider under the mod's pointer. It needs the direct call `CommandUtility.CommandSelectedUnitsToAttack`, with a comment saying why. Box selection is a screen drag, so picking units by hand also needs the game's select calls.
  - Corrected on 2026-12-22: the mod's pointer ray started 5000 m up, and the game's casts for what is under the mouse reach only 500 m. Started 250 m above the ground, the game's own click picks the raider, and a tree for villagers. Attacks go through the click; no direct call.
- Keys clash. The game's F6 to F9 select infantry, archers, cavalry and all; the mod's window keys take them, and the bottom bar still names them. The game's 1 to 9 and Ctrl with them are control groups; the mod uses 1 to 5 and Ctrl with digits on the map. The stance keys (Semicolon, DoubleQuote, Quote) are free. The combat keys have to be decided with the owner.
- A raid has no countdown. Its first sign is `RaiderGroupSpawnedEvent`: "Raiders are approaching" on the top bar for 10 seconds, arrows at the screen edge, a banner on the minimap through fog. The mod says nothing then; it should. The count comes on first sighting, the result at the end with a rank ("Victory", "Pillaged!").
- "Under attack" (`isVillageAttackAware`) only covers attackers within 300 m of the town centre. A raid fought farther out never set it. The mod follows `raidIncursionTrackersRO` and the groups' positions instead.
- Combat notices repeat. The raid blurb updates in place under one title, so the mod spoke "The village is being raided!" a dozen times in one small raid, and "Predators are attacking!" fifteen times in 40 seconds. They need their own rule: speak what changed, hold repeats back.
- Raiders are missing from the map: a raider's cell reads only the ground and Enter finds nothing. The game's raider window reads well once opened (`inputManager.SelectRaider`). Soldiers read as a bare name, the wounded with no word that they are wounded.
- The barracks' windows are done (2026-12-21): recruiting, dismissing, transferring, banners, the military companies' page. Left of the panels: no control shows the current stance.
- The combat flag: "Flag Combat Area" enters the game's flag mode, which the mod's explore mode does not speak for. The flag's cell reads "marked for harvest" by mistake, and its window is not read. All three done on 2026-12-22.
- Already working: the ransom window, a camp's panel, a tower's panel, the bell's three toggles on the overview's Town tab.
- The bell never ends by itself, has no key and no notice. Soldiers ignore it. Its sound is placed in the world and fades with the camera's distance.
- Gates have no control: they close when a raider comes near. Whether the town is sealed can be read from the pathing grid's area ids (`GetAreaForNode` with `WallsAndGatesBlock`), comparing the town centre's node with one outside, such as a raid's spawn point. The game never tells the player.
- Unit sounds are placed in the world, but the listener is on the camera, about 100 m south of the cursor and 80 m up. Direction to a raid is better spoken, or cued by the mod, than left to the game's sound.

Not checked on the rig, for the build to cover: walls and gates (the busy town has none), a tower with guards, a real ransom, the rank banner, a destroyed camp's loot, Shelter Inside, the unpaid and desertion flow, cavalry, rams and catapults, formations set from code. The full list ends `live-checks.md`.

Unit control and fight notices, decided with the owner on 2026-12-22. This replaces the earlier "commanding soldiers and its keys wait" and "the owner builds combat on the map": the mod builds it, to these choices.

- Orders, on the map with units selected:
  - Right bracket is the game's right-click on the cursor's cell: move on open ground, attack an enemy there, and for civilians work on what is there (chop, gather, build, repair, bury, fetch, carry the wounded, shelter in the town centre).
  - Left bracket is attack-move.
  - With several raiders on the cell, the attack goes to the one nearest the cell's middle. A sighted player points at a raider's body; this is the nearest match.
  - Semicolon and apostrophe cycle back and forth through Offensive, Defensive, Hold Position and Retreat, each said as it comes. Backslash gives the chosen one to the selection, said with the count ("Hold Position, 5").
  - The company's combat flag is placed only from the barracks window, as the game does it.
- Selecting, with the big cursor's box (one cell at size 1):
  - Ctrl+A follows the game's box rule: soldiers only if any are in the box, else every villager. Ctrl+Shift+A takes everyone. Both replace the selection.
  - Comma and period step through the villagers and soldiers in the box. Space toggles the one landed on in or out of the selection while stepping; any other key ends the stepping, and Space is pause again.
  - Escape clears the selection when units are selected; with none it goes to the game as before.
  - Shift+F1 to F4 select all soldiers, all infantry, all archers, all cavalry: the game's F6 to F9, which are the mod's window keys.
  - Control groups: Ctrl+Alt+digit selects group N, and pressed again jumps the cursor to the group's middle (Backspace returns). Ctrl+Alt+Shift+digit sets group N to the selection. These take the game's own camera-save key, which the mod's bookmarks do not need.
- Formations are not set in combat. A screen per company, opened from the barracks window or the Military stop, lays the company out on a grid, with width, spacing and facing.
- What is said:
  - After an order, the count ("5 moving"), the spot only when the game moved an unwalkable destination, and who was left out ("2 soldiers skipped").
  - On selecting, the selection by kind in the game's words ("3 Light Infantry, 2 Archers, 4 villagers").
  - A selected unit on a cell is named with "selected".
  - Own soldiers wounded or killed: one line each, by name, queued.
  - Raiders retreating, in the game's unused wording ("{0:N0} raiders are retreating!").
  - A company engaging after being idle.
  - Not announced: units arriving, missing kit, unpaid soldiers, desertion. The military windows show those.
  - Each spoken raid update ("Raiders, 100 ne of town") also plays the scanner's beep, placed toward the raid from the cursor.
- The bell and Shelter Inside get no map key: the town overview is enough.

### Decisions made in phase 1

- The core is ported from the Against the Storm mod's copy of the Wrath core, not from the Wrath mod itself: it is the newest copy and already runs under Wine on this Mac. Each piece was trimmed to what this game needs; anything that named the other game's types was cut or rewritten.
- Both projects target net472. MelonLoader's net35 runtime runs them on the game's Mono without trouble.
- Layout in the game folder: the host is `Mods/FarthestSight.dll`; everything else is in `UserData/FarthestSight/` (the module, string tables, Loadstar and Prism, settings, dev markers). `Mono.CSharp.dll` for the dev evaluator goes in `UserLibs` and only in debug builds.
- The game's assembly is publicized at build time, so the module reads private fields directly instead of through reflection.
- Blocking the game's keys: the host patches `UnityEngine.Input.GetKey`, `GetKeyDown`, `GetKeyUp` and `GetButton*` once at startup, and the module supplies the decisions. That catches `HotkeyManager` and the places that read Escape and the modifiers directly. The same patch lets the mod hold Shift or Ctrl down for the game when it clicks with a modifier. The mod reads the keyboard through the Input System, which the game also has running.
- The mod's own input and string managers are `ModInput` and `LocTables`: the game's global `InputManager` and `LocalizationManager` would shadow any mod class of the same name.
- Version gate: the module knows game builds by `Application.version` (now `v1.1.2a (Mono)`). On any other build it says one line and stays off.
- No update check and no links to documents yet: there is no public repository.
- Dev server on port 8781. The test rig is `~/ff-rig`. See `docs/dev.md`.

### Decisions and findings in phases 2 and 3

- Under Wine, Mono's `File.Delete` throws for a file that is not there; Windows returns quietly. The game's save library (Easy Save 2, `ES2FileStream`) deletes its temp file after every save without checking, so the first save of a new settlement threw, the loading coroutine died, and the loading screen stayed up forever at 90%. The host patches `ES2FileUtility.Delete` to skip a missing file (`src/Host/WineFixes.cs`). The owner's copy runs on the same Wine, so without the mod the Mono build should fail there too.
- The game turns its own Unity log off (`Debug.unityLogger.logEnabled` is false), so its exceptions vanish. On the rig, turn it on through eval when hunting a stall.
- Map generation takes about 20 seconds on the rig.
- Credits close themselves when they end; Escape also closes them.
- Custom Settings' Cancel does not undo "Enable Custom Settings"; only the other switches. It is greyed while custom settings are off, so Escape presses Close then.
- The save list's Restart Map and Delete buttons are icons: the mod names them with the game's "Restart Map" and "Delete".
- Text fields (settlement name, seed, save name) cannot be typed into on the rig: TextMeshPro fields need a real keyboard. The owner should check them.
- The dev server's key route also drives the game's legacy input (`InputGate.DevKeys`), so tests can press keys the game reads.

## Open questions

Settled with the owner on 2026-12-20, everything but combat:

- Sounds are judged by ear in play; no preview list. The rig has never played them aloud.
- Performance in a real late-game town: measured with a grown town's save downloaded from players, on the rig.
- F12 stays free.
- Before the owner's first test, the rig checks what its settlement lacked: bridges and fishing shacks (a map with water), buying livestock, a real victory, relic slots with relics, an upgrade's requirements tooltip, a home missing a service, key capture in the in-game menu, the Save page.
- Text fields (settlement name, seed, save name) are checked by the owner in their first test.
- Languages: the string tables are machine-translated into the game's other 14 languages now, and kept in step whenever English strings change.
- Nothing ships yet: no public repository, Workshop or Loadstone release until combat is built.

Still open:

- Data that lives in game assets, not code: the default key bindings, the pathfinding node size, building footprints and costs. Translated game text holds the same tags as English (colour, bold, italic, size) and no icon tags: checked in all 14 languages' dumps.
- A town a player grew. No one shares saves: the Workshop takes saved games (the game reads a "SavedGame" item), but on 2026-12-20 its 145 items were all mods, and the forums have none. So the cheat-built town stands in, now with roads (below).
- Owner's answers, 2026-12-21: the loading screen keeps to the percent; achievements ship on for everyone; only raid warnings are built now, commanding soldiers and its keys wait; raids are announced, never paused for; the mod says nothing of whether the walls are closed.
- Settled 2026-12-21: tooltips behind value lines (panel bars and items, warnings, barrel stock, trade prices, the difficulty entries, the top bar) stay on Space. Control tooltips are spoken whole. Changed on 2026-12-24: what such a tooltip explains is spoken after the value; only its further figures stay on Space (the log's third test session).

## Log

### 2026-12-18

- Assessment of the game, recorded above. The Mono build ships, the code reads cleanly, and MelonLoader runs on the owner's Mac.
- Project set up: this devlog, `CLAUDE.md`, the decompiled game in `decompiled/` (gitignored) with `tools/decompile.sh`, a local git repository, a Beluga project.
- Next: phase 1, starting with the solution and the host and module split.
- Phase 1 done. Host, module and tests build on the Mac; 292 unit tests pass. The rig runs the game windowed at 1280 by 800, unfocused and silent, with the mod speaking into the dev server's log. Hot reload, the mod menu, settings, the key gate and the version gate all checked on the rig.
- The game's English texts are dumped to `~/ff-rig/game-texts/en.tsv` (term, tab, text), to find the game's own words for the string tables.
- Next: phase 2.
- Phase 2 done: every front-end screen reads and works on the rig, settings and key rebinding included.
- Phase 3 done: a new settlement from setup to the scouting popup, through the film and the loading screen. Saving and loading a save checked on the rig. Found and fixed the Wine save bug above.
- Next: phase 4, the map. It starts with a conversation with the owner.

### 2026-12-19

- Phase 4 design conversation with the owner, recorded under phase 4.
- Step 1 of phase 4 done: the map screen, the cursor and its readout, footsteps, the camera following and facing north, Ctrl+arrow skips, coordinates, the number-row values, speed and pause. Checked on the rig on a new settlement before the town centre: a skip across 324 cells takes 7 ms.
- Step 2 done: placing the first town centre, the game's message box and its menu. Checked on the rig on a new settlement: moving, skips and rotation read the spot's refusal ("Slope Too Steep") and values, Space on a refused spot says why, Space on a good one brings the confirmation, No returns to placing, Escape opens the menu and walks back out of its settings, Yes places the build site.
- The dev client's `game` command now shows the game's whole input state stack.
- Step 3 done: the scanner with its eight categories, bookmarks, and the game's tutorial messages. Checked on the rig: every key of the scanner, search, bookmarks set, jump and the way. The rig's settlement then died before its town centre was built; the next step starts a fresh one.
- Step 4 done: the build menu, doors, the values that lead while placing, placed and cancelled, and the game-over window. Checked on the rig: categories open and close, a locked building says why, Enter starts placing, doors turn with R, a shelter is placed and a second one on the same spot is refused, Escape cancels.
- Step 5 done: roads, fences and walls, gates, and roads in the readout. Checked on the rig: a road laid and chained, a fence run with its length and refusals, a gate set on the fence, and the road read along its cells.
- Step 6 done: crop fields, graveyards, pastures and orchards, and all four read on the map. Checked on the rig: a graveyard and crop fields dragged, refused under the minimum and placed, with fertility, workers and yield; a barn's 15 by 15 grazing area set where aimed; a square of 16 apple trees placed where aimed and read along its cells.
- Step 7 done: work area borders, the radius and contents while placing, and moving a work area. Checked on the rig: crossing a hunter's border both ways, a forager and a work camp placed with their contents, a hunter's area moved and set where aimed, a forager's moved and put back with Escape.
- Step 8 done: harvest, clear and manage with grid boxes, the tools' windows on Tab, marks in the readout, and the flatten tool. Checked on the rig: 7 trees marked in a 7 by 7 box and one unmarked with Shift+Space, a tree selected and cleared, the fence selected for managing with Salvage refused at its confirmation, a flatten area placed.
- Step 9 done, and with it phase 4: the big cursor and its summary, the height glide, the thud on unwalkable land and the buzz on steep ground. Checked on the rig: sizes up and down, a 5 by 5 square stepped and summarised, a 21 by 21 summary timed, glides up and down a hillside, the buzz on a steep cell before the glide, a 3 by 3 square marked for harvest in one press.
- After the owner's answers on phase 4: hunter grades by the panel's arrows, "unworked" on leaving work areas, Ctrl+Shift+Down for a one-cell cursor. Checked on the rig.
- VisionNotIncluded follow-ups, first part: box counts, "selected" on cells, Shift+R, the game's click for box steps. Checked on the rig: a 21 by 21 square marked (71) and unmarked (70: one mark stayed), a 4 by 4 box marked, a clear selection read on its cells and one cell taken out, a barn turned both ways.
- Wall rectangles. Checked on the rig: a 5 by 4 fence laid whole and read along its 14 cells, one refused at its first side, one stopped after two sides at the barn.
- The ruler. Checked on the rig: set, the plucks along its row and beside it (read back from the mod), a skip along a row stopping at its column and the next going on.

### 2026-12-20

- The knowledge tree, after the Civ V mod's. Checked on the rig: grid moves across tiers and categories, tree mode up to Trailblazing and back to Woodlore, Woodlore researched to rank 1, the points stop, the closing dialog and Undo through it.
- Trade at the trading post. Checked on the rig with three merchants sent by the game's debug call: the tabs, the table, 28 clay bought with Buy All and Buy & Stock, two pelts set to stock, the gold transfer read, Escape out of each.
- The villager picker and the tutorial list. Checked on the rig: the picker for the trading post read, sorted by profession with focus following the villager, Enter employing and Escape cancelling; the tutorial list opened by Shift+F4, a tutorial opened from it.
- The game's hints and the guided start's objectives, spoken queued as notifications and kept in the history. Checked on the rig: a hint with its place; objectives forced through the game's own sub-objective event, "Done: Construct Stockyard" and "Objective: Wells, Construct Basic Well".
- The split of phase 5 is done: everything that followed a settled design is built. What is left needs the owner, listed under phase 5.
- The owner's answers on what was left of phase 5, recorded under phase 5.
- Window keys moved to F1 to F11, and the speech reset off F9. Checked on the rig: F3, F6, F7, F9 and F11 open and close their windows.
- The objectives as a HUD stop. Checked on the rig with the guided start switched on: the main and side objectives with their tasks, one marked done.
- Trade wording, as the owner chose: the buy and sell window's sides said once, the price without its mouse hint, trader tabs on Enter. Checked on the rig.
- The owner's small fixes: upgrade headings said with their rows, "Capacity: 0 / 0" as one line (a new rule of the generic reader). The crop field's "I" is the rotation's first year, so it goes with rotation editing. The flicker between the tutorial list and a tutorial did not come back in four tries on the rig.
- Crop rotation editing: years, planted crops, the game's crop choices on Enter, removing with the game's clear button. Checked on the rig: Beans, field maintenance and Turnip planted, "Not enough room" from the game, Beans and field maintenance removed.
- Service coverage on cells, panels and placing. Checked on the rig with three shelters, a well and a market: placing a well read "3 residences in reach, 0 new" and a market "3 residences in reach, 3 new"; both panels read "3 residences in reach"; the shelters' cells say nothing missing. A home missing a service was not tried on the rig. This ends the owner's list for phase 5.
- The game's keys on the map, as the owner chose: window letters blocked and the bar naming the function keys, T back to flatten and the time on S, right bracket, period and backquote blocked. A mod key now holds its key from the game only with its own modifiers held, which had left B (the build menu) dead behind the ruler's Ctrl+B. Checked on the rig: B opens the build menu, T starts flattening, S says the time and status, R, P, M and the three blocked keys stay from the game.
- The crop field finished: crops moved a month at a time, the worker stepper, the soil buttons with their amounts, "Max Workers: 4" and "Environment Fertility Factor: 42%" as one line each. Checked on the rig: Beans moved from March to August and stopped there, workers stepped 2 to 0 to 3 and back, clay and sand added and taken back.
- Relocating, exploration points, and the top bar's hover windows. Checked on the rig: the well relocated six cells east; two flags set, one moved from its window; the food, sick, knowledge and happiness windows read and closed.
- Compost and the choose-a-building window. Checked on the rig: a compost yard's panel; Apply Compost listing both crop fields with "No Compost"; the choose window shown through the game's own call with two fields. Not tried: spreading compost (the rig's yard has none), and the window from a real livestock purchase.
- The building panels audited across every building, and fixed: the top, occupancy, recipes, storage and its limits window, barrels, foragers, arborists, the academy, temple, work camp, livestock, villagers, build sites, the storage cart and its move, the victory window, graveyards. Also the stutter from scene-wide searches. Checked on the rig, each building placed with free building on. Not tried: spreading compost, a livestock purchase, a real victory (the window was forced), relic slots with relics, an upgrade's requirements tooltip (free building empties it). With this, phase 5 is done; what is not accessible is combat, phase 6.
- A review and bug-fix pass before the owner's first test. Fixed: exploration points under fog missing from the scanner; a graveyard being moved read as one cell and aimed from its centre; moving a well or market counted the homes it already serves as not new; Escape after setting exploration points said "cancelled"; setting one searched the whole scene twice (about 400 ms on the rig); a top bar window the game closed itself left the mod's window screen waiting to come back; the crop field's clear button cleared a crop the game's would not, and after a refused click; selecting a crop left the last one outlined; moving the crop growing now said nothing of the game's dialog; line breaks between two one-word lines ("Work" over "Rate") read with a comma; a tooltip's short name taken from any term, not only descriptions ("April" could read "Month"); a lone colon or markup in a row read as its own part; the full-width colon not seen as a label's; text after a panel section landing in that section's stop; the input gate warning repeated every frame if the gate failed; a mod key's modifiers let go in the frame it fired leaving its bare key to the game. Checked on the rig: each of these, on a fresh settlement with free building.
- A performance pass against a cheat-built busy town, recorded under phase 5. Checked on the rig, before and after, with `tools/rig/perfrun.py`: the big cursor, the scanner, the HUD, the windows, the building panels and the idle tick. Also checked: the HUD's bars and the victory and game-over windows are still found; compost spread on a field from the list, through the game's own button; 463 unit tests and the string check pass. The last timings were taken with the machine under other load, so they read slower than the first.
- The Crop Summary as a group per field. Checked on the rig in the busy town: 116 fields as 116 closed groups; one opened, Expand switched off and on (one year, then three); Go to Crop Field opened the field's panel, Beans planted there, and the summary then read "Year I, Beans, March to July"; F6 reopened the summary after it. The yield read as one line.
- The owner's open questions settled, recorded under open questions.
- The mod's strings machine-translated into the game's other 14 languages, after the game's own language codes (Swedish and Ukrainian added, the unused ones dropped). Every table is complete and the string check passes; German forced on the rig spoke German.
- The rig gaps checked before the owner's first test, with what they found fixed:
  - The Save page: New Save speaks its name field. The legacy text field the game uses there threw an error every frame and was silent; the text entry now takes both kinds of field. A save row's play time and date are now apart.
  - Bridges: placed across a lake and read along their cells. They were missing from the scanner; now under buildings.
  - A fishing shack: its placing stats, panel and work area border.
  - Livestock bought at a trading post: the choose-a-barn window names the building on each step and labels the barn's workers, herd size and statuses.
  - A temple's relic slots: named by their relic, or why they are locked; the relic list opens without the game's blank entry; the heading is said before the list.
  - A tab that is open is never said to be disabled. A panel's greyed name field is left out.
  - Also checked: a real economic victory, an upgrade's requirements tooltip, a home missing a service, key capture in the in-game menu.
- The performance check, with roads in the busy town since no grown town's save could be found. Recorded under phase 5.
- The Mono build checked against the default one, both from Steam build 23662091: both say v1.1.2a ("v1.1.2a (Mono)" for Mono), their data files are from the same day, and every class of the Mono game's code is in the IL2CPP build's metadata. The rig's game code is identical to the owner's Mono copy. Steam's installed build is its target build, so no update is waiting.
- An audit for information the mod held back, after the owner's rule that it never hides any (now in `CLAUDE.md`). Fixed: table rows (the annual report, the overview's tables) dropped cells reading 0; the game's hints switch was hidden in the trade window, its buy and sell and stock menus, and the crop field window; a panel's group of bars ("Basic Needs:", "State Breakdown:") dropped its heading, now said with its bars; a villager's empty kinds of items were left out, now "Clothing, None". Kept, as repeats or nothing to say: titles spoken as the screen's name, labels folded into their control's line, the mouse hints in tooltips, the report's graph (its figures are in the tables), the relic list's blank last entry. The key help stays as it was: listing each key's Shift and Ctrl forms made it unreadable, and the speech reset is a developer's key, not the player's. Checked by build, tests and the key help on the rig.
- The hover the mod gives the focused control now reaches every object the control sits in, entering and leaving them as Unity does for the mouse (`FocusShow`, `Press.Hover`). Some of the game's hover effects listen on the group around a control, not the control. Checked on the rig: resting on the top bar's food, knowledge and happiness lines shows the game's own hover window after its short wait, as the mouse does, and moving off closes it; Space and Escape still open and close them for reading. The happiness line is now tied to the game's happiness display, which it was not, so it had no hover at all. The town centre's bell and eject hovers belong to the icons the game draws over the building on the map, not its panel. The real mouse pointer is not moved, as with a controller: a sighted onlooker sees the highlight, not the arrow.
- Rig check of buttons the generic reader leaves out because nothing names them, across every window, panel and the HUD in the busy town: the second face of the pause button, a panel's close button, the fold arrows of a panel's sections (which only hide what the mod reads anyway), and a second copy of the town centre's Upgrade in the overview. All useless to the player. Two matter for combat: each military company's button to its barracks in the military overview, and the bottom bar of company buttons, which turns off the ones that do not fit, so the mod must page it or use the overview.
- The settlement's difficulty on the top bar, which the game shows only as an icon and a window on hover: "Difficulty: Custom", second on the bar. Space opens the game's window, Escape closes it, as the food and happiness lines do. The four challenges are drawn as one or two plus or minus signs coloured good, neutral or bad, and are said that way ("Hostile Forces: plus, bad"), with the game's description on Space; the map's terrain, shown only as an icon, is said as "Terrain: Idyllic Valley"; then the map size and the custom settings as the game lists them. Checked on the rig.
- Research for phase 6, combat: no code. Five readings of the game's code (unit control, the military, raids, defenses, the fight and what is shown), then checks on the rig in the busy town with a company of ten recruited, two raids and a wolf pack spawned, the bell rung, and the ransom window, a camp and a tower opened. All of it is in `docs/research/combat/`, summed up under phase 6.
- The owner's first test, on their own copy. The commit before it is tagged `pre-polish`.
- The wrap sound: a menu, the scanner or the search results going round from one end to the other was silent, since the sound was never filled in. The game has nothing fitting: its interface has only the build menu's open and close, the profession count click, a confirmation popup and the randomize button, and no hover sound; the owner heard the candidates and turned them down. It is the Civilization V mod's menu wrap, cut to its first 45 ms (`assets/sounds/interface`, `InterfaceSounds`). Stepping through search results now reports its wrap too. The footsteps' way of reading and playing WAV files is now shared (`WavSounds`).
- Settings pages by their headings: a page of several headings has a closed group for each (Interface: Interface Settings, Notifications, Hints; Controls: Camera Settings, UI, Combat), and a page of one is named by it ("General Settings, list"). The game puts a heading beside its section, not around it, so the generic reader's headings now run from one heading to the next, whatever objects hold them; a heading with nothing under it (the Controls page's title) is left out. The reader's older form, a heading inside the object it names, was used nowhere and is gone. The pause menu's settings pages use the same reader but are not yet checked in a game.
- Tooltips spoken whole, decided with the owner: a control's tooltip is its description in full, every paragraph and line, less any that only repeat its name ("Enable 5x game speed." under "Enable 5x Game Speed"). Before, only a tooltip of one paragraph was spoken, which dropped short ones with a second paragraph (the settings' performance notes). Space opens a tooltip of more than one line as a page to read line by line, and says a one-line tooltip again. A build menu building's description the same. A settings heading's tooltip is its group's description (the game gives Hints the same tooltip as Notifications). Lines that only show a value with its tooltip behind it (panel bars and items, the top bar) still keep it on Space.
- Bookmarks moved into the game's save file, asked by the owner. They were the mod's own, in `bookmarks.json` by map seed, so an older save got the latest marks and two settlements on one seed shared them. Now they are the game's ten camera bookmarks (`DebugManager.savedCameras`, written by `GameManager.Save`): digits 1 to 9 are the game's slots 1 to 9, 0 its tenth, keyless slot; a mark is the cell its camera looks at. Setting one brings the camera to the cursor at once and writes the snapshot as the game's own save key does, with the cell's middle as its target: the key's signal is swallowed while the start is chosen, and its snapshot holds the camera's target clamped to the playable area. The game's own keys are Ctrl+Alt with a digit to save and Alt with a digit to return; the mod's Alt with a digit (the way) sits on the second. Whether the game still sees either key with the mod running is not checked: the rig's injected keys never reach the game's own key reading. Checked on the rig: set, jump, the way, an empty slot, the tenth slot, a mark saved through the game's signal found by the mod and the game's restore going to the mod's mark, and all three marks back after a save and a restart. Old marks in `bookmarks.json` are not carried over.
- Alt+H jumps the cursor to the town centre, the zero of the coordinates; Backspace comes back, as from any jump. Not the game's Z, which selects the town centre and opens its panel, and not H, the game's harvest tool. No key for the way there: it is the coordinates. Checked on the rig.
- What a thing has left and what a villager is doing, asked through another thread with the owner's approval. A thing on the map is said with the count its detailed map widget shows (`ResourceWidgetBlackboard`), read live: "Rock 18", "Clay Deposit 1,839", "Wolf Den 2", "Apple Tree 2", "Shoal of Fish +50%" as the game writes a fishing bonus, and "Unlimited" for a deep deposit (the game's settings word; the widget shows only the ∞ sign). An empty one says 0, as the widget does before greying it. Salvage and excavation sites keep no count and say none. A wild tree has nothing of its own to count. A villager is said by name and then what they are doing, in the words of their window's status ("Loana Doing Laundry"). Both on the cell and on the scanner's lines; the scanner still groups by name alone. Found on the way and fixed: a deceased villager had no name on its cell (now its widget's tooltip title, "Deceased Villager"); the scanner named every ore deposit by its ore, deep ones too ("Iron Ore"), and now uses the deposit's own name ("Deep Iron Deposit"). Checked on the rig in the busy town: every kind of resource the town holds, on its cell and its scanner line, and five villagers.
- Ore deposits and fish schools on the cell, asked by the owner; before, only the scanner had them. Iron, gold and coal lie under the ground as circles (`MineralSite`, a deposit being one or more sharing an id), the same circles the game paints while a mine is placed: a cell whose middle is in one says the deposit by its own name with what it has left ("Iron Ore 596", "Deep Coal Deposit Unlimited"), each deposit once, and bare ground is no longer said under it. Ctrl+arrow stops at a deposit's edge. A fish school is on the cell of its middle ("Shoal of Fish +50%"). The big cursor counts deposits with the places and fish with the things. Enter on a deposit opens the game's resource window, as a click on its ground does; that window's greyed name field is now left out, as the building panels' is. The game keeps no list of its deposit objects, and a search of the scene for them took a quarter of a second, which the scanner change before this one had done on every scan: each deposit carries a sphere the size of its ground, and a physics query at a site finds it at once. Timed on the rig: a cell on ore 1 to 7 ms, the 21-wide big cursor 21 ms, the deposit scan 20 ms for 514 entries. Checked on the rig: five deposits at their middle and inside and outside their edge, overlapping deposits, a deep one, two fish schools, the scanner's deposits, Enter on a deposit.
- Empty things, as the owner chose: an amount of 0 is the game's "Empty" (its word for an empty crop field or compost pile; it has none for a picked plant, and "regrowing" would be wrong for a hawthorn in spring, which only ripens in the fall). Only what refills is ever empty: plants picked or out of season, dens whose animals are gone; what runs out for good the game removes. In the scanner, the empty ones of a kind are an item of their own ("Hawthorn, Empty", "Wolf Den, Empty"), and the rest are one item whatever they hold. An amount is now set off from its name by a comma ("Rock, 18"), an ideographic comma in Japanese and Chinese. Checked on the rig: the forage and places lists, and the cells.
- From the owner's testing, 2026-12-21:
  - Enter on a wild tree said "Gone" when the tree had been opened before, or was marked, or stood beside one that had. The game turns a tree into an object at its first click, with its neighbours, and its click call finds only the trees it has just turned; with the cell's own tree already turned, the call could also open the tree beside it. The object is now read from the tree grid (`Cell.TreeObject`), and the call only makes it.
  - A villager's name and what they are doing are set off by a comma ("Loana, Doing Laundry").
  - Fertility, groundwater, desirability and height are now overlays (`Overlays`): Shift with 1 to 4 switches one on or off, and one that is on leads every cell. Any of them can be on together, though the game draws one at a time. With the big cursor, the percents are the average over the explored cells, and height is the average with how much it varies ("12 metres, ±5"): the standard deviation, chosen by the owner over the range and the share too steep, since the game judges a building's ground by it (`placementTerrainHeightSdev`, 3 by default). Level ground, varying by 0, says the height alone. All off when a settlement opens. While placing, an overlay follows the game's own value for the building's whole ground, so fertility can be said twice, for the ground and for the cell.
  - The town centre no longer says all four while placing, which was the plan before overlays: it says what the game's panel shows for it, Fertility and Water Bonus.
  - Speeds are on 1 to 5. The fifth, 5x, had no key; it works only with the game's own setting for it on, and otherwise the speed in force is said.
  - The speed and pause controls are gone from the bottom bar's stop: keys do it, and the top bar and S say the speed and the pause. While placing, Space places, so pausing there needed another key (below).
  - Checked on the rig: the trees, opened twice and side by side; every speed, 5x with the setting on and off; each overlay on and off, on one cell and with the big cursor; the town centre in a new settlement; the bottom bar.
  - Alt+Space pauses too, asked by the owner, so the game can be paused while placing. Not checked on the rig beyond Windows' own Alt+Space window menu, which does not open or stop the game.
  - A percent of 0 is not said, asked by the owner; cells at 0 still count in the big cursor's average.
  - What the cursor and the scanner say under fog now follows what the game draws (`Fog`). The game has two kinds of fog: unexplored ground is black, and explored ground out of view is darkened, with the land, trees, deposits and dens still drawn but the wild animals, raiders and siege engines (whatever carries `FOWRenderers`) hidden.
    - Wild animals and raiders out of view were named, by the cursor, the big cursor, Enter and the scanner. They no longer are, and search results check again on landing.
    - Explored ground out of view says "unseen", after what is on it, and the big cursor says its share. The owner's choices: it is said on every such cell, those cells have the fog sound (since then laid over the cell's own), and unexplored ones are silent.
    - An exploration point on unexplored ground is named after "unexplored", counted by the big cursor, and opened by Enter, since the game shows and selects it through the fog.
    - A deposit, pit or den whose middle is unexplored but whose edge is not was missing from the scanner, though the cursor read it. It is now listed at the explored cell nearest its middle.
    - Timed on the rig. On a new town with 3% of the map explored, a scanner key takes 22 ms, 16 before: the search for a deposit's explored edge is the difference. In the busy town, fully explored, it takes 37 ms and that search never runs. What is spoken has not been checked in a running game.
  - The loading screen said only its tip, then nothing until the map was ready. Its progress bar is now spoken too (`LoadingWatch`): the game's "Loading..." with the percent as the screen appears, then the number alone each time it has moved, at most every 3 seconds. The owner's choice: a bar that stands still is not repeated. It covers a new map, a save and the way back to the menu, checked on the rig. The screen shows no names for the stages of generation; they are only in the code (`TimeSliceGroup`). The game freezes in long single frames while it works (17 seconds on the rig, 30 in the owner's logs), and nothing can be said during one.
  - Tab stops with no name, where the first control does not say what it is about. The new settlement's difficulties are now under "Difficulty" (with Advanced Settings, under that name), and the villager picker's sort buttons, which were only column names, are "Sort: Name". The other screens' stops were checked in the code: they lead with the screen's title, a heading of the game's, or a control that explains itself. Still to do on the rig: walk every window and panel for choices with no name.
    - Each difficulty is a card with four challenges and their plus and minus marks, and a tooltip on each. None of it was read. The marks are now said with the difficulty, and Space opens them with the game's descriptions (`DifficultyRows`, shared with the settlement's difficulty window).
    - The random name and random map seed buttons say the new name or seed, and a sort button says who is now first.
    - Read in the owner's running game: the names, the marks and Space. Not yet tried: the presses, and the settlement's difficulty window after the move.
  - Tooltips the mod never read, looked for across every window in the game's own files. There were two causes.
    - The mod looked for a tooltip on a control and on the row above it, never on the pictures inside it. It now reads those too, all of them, less any that belong to a control inside or that the game has switched off (`TooltipSources`). This brings the custom settings switch, the minimap and overlay switches, the button that rebuilds all destroyed buildings, ejecting a garrison, and heavy tools.
    - A worker's or resident's slot says what is wrong with them (hungry, sick, no path to work, no weapon), why an empty slot is empty, and then the game's summary of the villager.
    - Five tooltips are small panels, not rows of text, and nothing read them: a crop disease, what a planting lost and gained, what the yield estimate is made of, a villager, a villager's illnesses. `SpecialTooltips` writes each out with the panel's own labels. The game shows at most six illnesses; the mod reads all.
    - Also: each level of the advanced difficulty says its marks, a planted crop says "Failed To Begin Planting" or "Late Harvest", and the villager picker says health, happiness, warmth and diet, with what happiness is made of on Space.
    - A tooltip's line is left out when it repeats any one part of a name put together from several, not only the whole name.
    - Checked by build and tests only. To do on the rig: the villager slots, a crop field with a disease and a past harvest, the villager picker, the advanced difficulty, the overlay switches.
  - Advanced Settings on the new settlement screen changed the difficulty stop and swapped itself for Basic Settings without a word. It is now a switch, "Advanced Settings, on", and focus stays on it, the owner's choice. The same anywhere else: a button whose name changes when it is pressed now says the new name, unless the press was already answered (`LiveWatch`).
  - The game's tutorials now fit the mod (`AdaptedText`). The owner's rules: the game's text stays, and is only added to or changed where it clashes with what the mod does; ours is terse, in full sentences, for a player who knows this kind of mod.
    - Changed: harvesting (two corners, not a drag), moving a work area, "the number is red" for builders and laborers (a warning after it), and the build menu's coloured arrows for desirability. Added: which key opens the professions, policies and technology windows.
    - Also the hints in the professions window (stepping a number, the red number) and the crop field (details on a crop), and the guided start's tasks: the mod's keys for the resources, professions and technology windows, and Enter to discover a technology.
    - Three tutorials pointed at things the mod did not say. It now does. The build menu says a building's effect on desirability and that its first construction earns Knowledge, and the rest of the tooltip that was missed: monthly cost, what it needs, what it makes. The professions window says when there are too few laborers or builders, and how many laborers the game recommends. Placing a building says how it would change the desirability of the homes in reach.
    - Left as they are: the combat tutorials (drag selecting, rally flags), since the mod has no combat controls before phase 6. The build menu's tooltip also shows how many of the building are built, which is still not read.
    - `docs/dev.md` says what to update when a key changes.
    - Checked by build and tests, and the texts in the owner's running game. To do on the rig: the build menu, the professions window, placing near homes (and its time, since every home in reach is asked for twice), the guided start.
  - The intro film's subtitles are no longer spoken when its voice says them. The game ships one film with one sound track, marked English, so that is English only; every other language still hears the subtitles, and so does English with the game's volume at zero. The mod compares the track's language with the game's, so a film in another language would work by itself.
  - The first Town Center no longer takes the map over from the start. The map is bare, for scouting, and "Enter starts placing the Town Center" is said once with the cursor's cell. Enter takes the building up, Escape puts it down, and Escape on the bare map is the game's menu again. The game's own placing state is never touched: it waits, and only the mod's `PlacementMode` starts and ends. Until the Town Center stands, Enter does not open panels, since the game selects nothing then.
  - R turns a building clockwise and Shift+R counterclockwise, for every building; the game's own R goes the other way. A building that turns by eighths ignores the direction of the game's signal, so a clockwise turn is seven of the game's.
    - Both checked by build and tests only. To do on the rig: a new settlement (prompt, scouting, Enter, Escape, No in the confirmation), and a turned door.
  - What a thing has left is said as "Small Thicket x1, 0, 0", as the game's own detailed icon writes it: a bare number ran into the coordinates after it. (It was "1 left" for a while; the owner chose the x.) Only counts take it; "Unlimited" and "Empty" keep the comma.
  - The big cursor says the ground and water by share before what stands on them: "soil 56%, Water 42%, shallow water 2%, 5 trees, 12 Button Bush". The land's figures (overlays, then ground) are now together.
  - Until the first Town Center is placed the game keeps its calendar stopped (`TimeManager.simulationPaused`) and swallows the pause key. The status line said "Speed 1" and Space "Resume". Both now say "clock stopped until the Town Center is placed".
  - A Shoal of Fish is said by its name alone. Its "+50%" is the bonus to fish yield for a fishing shack in reach, and it is the same for every shore school: the only kind the game spawns, and one whose bonus never wears off. The panel on Enter still says it.
  - Deer herds. The game marks each herd with an icon and its count, at the middle of the ground the herd keeps to, on the map and the minimap; the mod only had the deer themselves. "Deer Herd x6" is now a place in the scanner (Places, Herds), and is said on the marker's cell and by the big cursor. Enter opens the game's window. Like a den it stays known on explored ground out of view (`Herds`). Only deer have such markers: wolves and boars live in dens, which the scanner already had, and bears wander in with neither.
    - Looked for others like it: every other kind of thing the game gives a resource icon, and every other permanent kind on the minimap, is already said by the cursor.
  - Suggested sites for the first Town Center, the owner's idea: moving the big cursor over the whole map to find a place was slow. A scanner category of its own, "Suggested Sites", first in the list and there only until the Town Center is placed (`SitesBackend`). It offers up to five places at least 40 cells apart, best first, each with what it was judged by in plain words: "Site 1, very flat, good farmland, fair groundwater, Deer, Clay and Coal nearby, Iron Ore further off". (The first version gave every figure and distance; the owner found it far too complex.) Nearby is up to 25 cells; what is not said is not within reach. A site says no "1 of 1". It is judged from the middle of the building, and the scanner goes to the south-west corner, which the cursor holds a building by: Enter there puts it exactly where it was judged. The owner did not want a survey key: the big cursor does that.
    - The rules follow a players' guide the owner gave. Never within 36 cells of a wolf den (wolves wander 16 cells from it, and the town's own land is 20 each way), 12 of a boar den, or the game's own warning distance from a raider camp. The order of what counts is the owner's: for a site, flat land most, then groundwater and fertile land close by but not underneath, then food (deer and shoals), then water, then clay, coal and iron; against it, wolves within 60 cells more than anything, and boars somewhat. The figures behind the order are the mod's, to tune with play.
    - Only explored land is judged. The game ignores exploration points until the Town Center is placed, so that is the circle it reveals at the start, 90 cells round it. A site needs 70% of its land explored. The things come from the scanner's own lists, so a den known only by its edge counts.
    - Scanner entries can now carry a rank, which goes before distance.
    - Checked in the owner's running game: five sites, every distance against the scanner's own places. A scan of it takes about 10 ms. Not checked: the keys, and whether the building can always be put down at a site's exact cell.
  - Before the Town Center is placed, 0, 0 is where the settlers start: the middle of the land the game reveals at first (`GameManager.villageStartingLocation`, which the save keeps, so it does not move with scouting). It was the middle of the whole map, which can lie in the fog.
  - Footsteps by what is on the cell, the owner's request: many things shared a sound or had none. Ore had the ground's sound, fish the water's, a sand pit the clay's, and every forage patch the nest's. New from the Against the Storm mod: ore, pond (fish), mushrooms, roots, ruins (ruins, salvage and excavation sites), paved road (cobbled), tall field (greens, crop fields), and its egg shell crunch for nuts. A sand pit has the sand sound. Bird nests keep the nest.
    - What is rare goes before what is common: a pit, a patch, fish and ore are heard through the trees and bushes standing on them.
    - Iron and gold share one sound. The low plants, herbs and blueberries, share the roots' sound, the owner's choice; every taller bush has the bush sound.
  - Suggested sites never put the Town Center over a whole pit of clay, sand or stone: the pit's own building must stand on it. Coal, iron and gold are not lost, since a mine only has to reach the deposit. A site on top of a deer herd still counts in full, the owner's choice: enough buildings move the herd to free ground near by, they do not kill it.
  - The game's click on every step while something is placed is gone: the footstep already says the cursor moved (`GamePointer`). The clicks for a box's corner and for a finished box stay.
  - Ground out of view now has its own sound with the fog's laid over it at half volume, as in the Civilization V mod. The fog alone hid what was there, which is most of the map once the Town Center stands. Each den has its animal: a dog's growl for wolves, a black bear's for bears, a pig's grunt for boars (new CC0 sounds). Coal has the Against the Storm mod's salt.
  - The ruler clicks instead of plucking, which was far too quiet: a low click beside a line, a high one on it, a double high one where the lines cross. A little louder than the footsteps they play with. Ctrl+B on the ruler's own cell clears it; Ctrl+Shift+B still does from anywhere.
  - The HUD's stops are sorted by use and every one has a name: Status (the top bar), Objectives, Tools, Game screens. Checked in the owner's running game: the four stops and the key on each control.
    - Tools holds the build menu, then harvest, clear, manage, flatten, road and exploration point, each with its key. A tool pressed there gives the keyboard back to the map.
    - Game screens lists every window in the order of F1 to F11, by the game's own button where it has one, then the combat settings, which open as a list of their own.
    - Gone from the stops: the minimap and its settings, the overlay buttons, and centering the camera. Highlighting raiders is left out of the combat settings: it only draws.
  - The box tools: F opens the tool's filters, which are no longer behind Tab. Enter takes the box to the cursor, or the one cell with no corner set, and closes the tool. With the clear tool Enter also presses the game's Clear button, which asks nothing, buildings included. With the manage tool there is a choice to make, so Enter goes to the game's panel, and the tool closes once something there is done. Flattening takes one cell on Enter the same way; fields and graveyards need 3 by 3, so there Enter is still the first corner. Not checked in play.
  - S said too much. It is split in four: T the time and speed, S the villagers (housing, happiness, the sick, raiders coming), W the weather, R the critical resources, food, firewood and gold (the rest are in the Status stop). Flattening moves from the game's T to F. While placing a building R still turns it, and with a box tool on F opens its filters. The Status stop has the weather on a line of its own.
  - Three more overlays, the rest of the game's six: fruit tree fertility, livestock grazing and goat grazing, on Shift+5 to 7, after height on Shift+4 (the owner's choice).
  - The soldiers' selection, stances and company banners are a stop of their own, Military, once there is a barracks or a company. It stands in until combat has controls of its own (phase 6), so it names no keys: the game's F6 to F9 for selecting are the mod's window keys. A company says its name and its soldiers by kind, and switches on and off. Not seen yet: the owner's settlement has no barracks.
  - Found in the log of the owner's game: after the question mark opened the key help, no key of the mod's worked until the module was reloaded. The check for a held typing key met a gap in the keyboard's list of keys and threw on every frame.
  - The intro film has an audio description, the owner's words and times: an opening line in place of "Intro film. Escape skips", then eleven lines by the time of the frame on the screen. They queue, as the subtitles do in the languages that hear those. Escape silences what is left. Not heard yet.
  - A new month ("May") and a new season ("Summer") are announced, queued and kept in the history. The game only changes its top bar. A season's early, mid and late parts are left out (the owner's choice); T has them. The year is the game's own New Year notification, the day before spring. Each has a switch in the mod's settings, under Notifications, on by default.
  - W and the Status stop's weather line said only temperature and wind, which is all the game's text has. They now begin with a blizzard, heat wave or drought under way, then rain, a thunderstorm, light snow or snow. The game changes these every 30 to 60 seconds, so they are not announced.
  - A villager's panel was one flat list of 27 lines. It is now three parts for Ctrl+arrows: who they are and what they do, "Villager Needs", and "Villager Storage" (all the game's words). In the storage, clothing, occupation, food and carried items are groups, closed until Right opens them; typing finds what is inside. A worn or broken item is said on its closed group.
  - A build site's "Next builder" was the game's button with no name: each press opens the panel of another villager working there. In its place is a group, "Working now: 3", with every villager on the site and what they are doing; Enter opens one, Escape comes back. The excavation's panel has the same button and now has the same group, and its workers are one stepper. A build site's panel also no longer repeats its title, has "Required Resources" as a heading, and Salvage comes last.
  - A storehouse's goods are groups by kind ("Raw Materials, toggle, some, collapsed"): Right opens one, Enter is still the switch for the whole kind. A home's goods, one long list from the game, are put under the game's own item kinds.
  - The same in the town overview. Settlement items are groups by the game's categories with their totals, always: the game's switches for drawing categories change nothing here and are left out. Professions are the laborers and builders, then a group per category with its count.
    - Each profession's row has the game's unnamed button that selects the next of its villagers. Enter on a row now lists them all with what they are doing, and Enter there selects one.
    - The minimum of laborers to keep back, a number with a plus and a minus drawn inside the laborers' row, was never read. It is now a line of its own.
    - The trading post's goods stay a table, sorted as the game does: what the trader deals in first.
  - Enter on one of the settlement's items opens the game's window with the item's production limits. The mod only knew the storehouse's copy of that window, so nothing was said and the keys went on working in the list behind. It is now read: the year's gains and losses, "Production Limits" with its switch and both quotas, then what the item builds, what is made from it, and which buildings make and use it, each a closed group. Throwing items away is last; its number steps, takes typing, and has the game's Max.
  - A villager's or pet's name was read as a disabled field. Enter now opens it for typing, as the game's click does; the game closed the field on the next frame while the mod held the keyboard, which is stopped (`NameEdits`). The villager panel's time line says what it is ("Time Management: Basic Needs: 100%"), and Follow Villager is left out: it only moves the camera.
  - The town overview's keys land on the page, not on the tabs, and the tabs have a name. Enter on a tab says "selected". The town page has the game's headings (Town Center, Basic Needs, Time Management, diseases); happiness begins with the rates it gives (work, births, immigration, combat) and the count at each mood, never read before; stores are groups; policies and companies are headings; a company can be renamed. "Relocate Building Location" and the hints switch are read.
  - A building's panel, checked on 60 of the rig's building types. It opened on "Previous building" and had stops without names.
    - The first stop is Building Info: how the building stands, what it is, its switches; then its tier, upgrade and what that costs and gives; then relocate, salvage, and the previous and next of its kind. Ctrl+arrows go between the three. A building at its highest tier no longer says "Next Tier: 1".
    - Each folding section is a stop named by its heading, no longer a line in it. The stepper for workers is "Worker Positions". Places with no one in them are one line for all that say the same ("Slot Disabled x4"), with the game's reason on Space, not a disabled button each. A healer's patients stand under "Patients".
    - What a well, healer, rat catcher or beehive adds under its description is a line each. Travel time is with the other shares of time.
    - A barracks' company is a stop of its own, named by the company, with its soldiers and experience read as in the town overview.
    - "Jump to Target" and a herd's grazing area button only moved the camera. Now the map cursor goes there and says the cell.
    - Heavy tools no longer say "Barrel Durability Remaining": the game has the barrels' tooltip on them.
  - The trading post: its places for workers could not be changed, since the game's minus and plus have no names. They are a stepper now. The stops are named, the upgrade button stands with its bonuses, and the Tome of Knowledge is called that, not a whole sentence.
  - The annual report. F9 lands on the page; the three pages are a stop of tabs before it. Each category is a group: its items could not be reached, since only a mouse click opened them. Zeros and dashes are left out. A villager figure is one line, not two. The years before, which the game shows only as a graph, are on Space, a line a year (`ReportGraph`).
  - Achievements: every Mono build of the game has them off and covers the window with "Achievements Disabled". That is all it says now.
  - A resource's panel has the game's "Yields" and "Fruit Produced" as headings.
  - A crop field's panel was 27 flat lines, buttons first. Now: its workers, then the game's headings (Crop Rotation, Yield Factors, Soil Mixture, the yield, Storage), then the buttons. The arrows to the previous and next field were not read; they are the last two buttons.
  - A villager's panel opens on their occupation. The field for their name repeated the title and comes after what they do, with the way to their home.
  - The town page's Upgrade button is no longer said to be a "Cost". An item in the settlement's list no longer says "(Select to set Production Limits)" each time.
  - Small ones from the same walk: the build menu's tiers are headings; the technology screen's points are the stop "Knowledge"; "Speed Controls" is the heading of the combat settings. On a resource, pressing Harvest, Delete, Cull or Salvage goes to the button the game puts in its place, and "Remove As Target" says which order stands.
  - Professions: the number of builders could not be changed, since the game has a second pair of buttons for it. A step reads the new count once, not the old one first; with no laborer to spare it says so, and with refilling on, the game's reason. Enter on a profession, then on a villager, goes to their panel: the town window closes when a line in it selects something, since the game leaves it over the panel.
  - A slider or stepper at its end says "max" or "min", in the game's screens and in the mod's settings.
  - Crops: a choice for a field reads the game's whole tooltip (yield, grow time, tolerances, what it does to fertility), of which only the description was read. The crop summary reads all three years of a field when it is opened; its Expand button, which only folded them, is left out.
  - The cursor missed most animals and every raider. The game's table of what lies where (`TerrainManager.GetObjectsInRect`) follows animals late: 57 of 86 deer were not in it where they stood. Animals, raiders and wagons are now read from the game's lists, as the scanner reads them. Several of a kind on a cell are one count ("2 Raider Brawler").
  - A map tool turned off with its own key, or from the HUD, says so ("Harvest finished", "Dirt Road cancelled"). Only Escape and flattening did. "1 month", not "1 months".
  - A box that took nothing says which kinds the tool takes ("0 selected, Filters: Walls"): the manage tool starts with walls alone, so a shelter in the box was passed over with no reason. After a run of road, "start set" says that the next run starts at its end; Enter there finishes the road instead of saying "placed" with nothing laid.
  - Key help lists the game's own tool keys too (building menu, harvest, clear, manage, road, exploration), with the keys the game has set for them.
  - Space on the Status lines: gold opens its monthly report, which said "No details"; the food stores are a tree by kind; the villagers' page has no doubled colons; the difficulty's multipliers have a comma; windows no longer repeat their title. In every tooltip of rows, a name alone over named values is a heading.
  - "Needs Attention" lists what the game marks and nothing else. The blackboard the mod reads says "no water" of storehouses and statues; the game's own table (`UIWidgetMap.buildingWidgets`) says which icons each kind of building shows. Added the ones that were missing: no entertainment, production limit reached, production off.
  - Key help leaves out the map tool keys the tool in hand has no use for (rotate while harvesting), and lists the map keys that work in their place. The Military stop's buttons say why they are off ("Infantry 0").
  - The new settlement's advanced levels say what the level gives first, and what the category is about last: the same paragraph opened all three. The dash the game starts a list's items with is not read.
  - The credits were 89 lines in a row; each part is a group.
  - The start of a settlement: the map said "Map, unexplored, 0, 0" while the game still faded in, seconds before the scouts' message. It now begins with that message's Confirm. "Town Center placed", not "finished", and leaving after placing buildings says "Done placing Shelter": "finished" sounded like the building was. The difficulty is the one chosen: on the Mono build the game calls every settlement "Custom", to keep achievements off.
  - Loading a settlement read the town centre as "unexplored": the game lifts its fog some seconds after it is ready. The first cell is now read when the fog there has gone. A building's production switch no longer adds "Toggle Building Production".
  - Typing in the building menu finds a building in any category: only the names of the categories and what was open were searched. The search opens the game's own category for the result and closes it again when the next result is elsewhere (`GraphNavigator.OpenFor`, for groups the game opens).
  - A raid said "Predators are attacking!" some 60 times in 50 seconds, over the deaths: the game raises a fight's notification again with every blow. A fight is now said once in half a minute while it goes on; its line in the event history is brought up to date in between (`EventDef.OngoingSeconds`).
  - Panels of the buildings the busy town did not have (temple, academy, cat and dog kennel, mine, clay pit, graveyard), built on the rig for this. A temple's relics are a group after its slots, and each relic in a slot's list is read with what it does. A kennel's two picture buttons are "Divide Herd" and "Herd Size", as a barn's are. "Misc." gives way to the title of the one part in it ("Available Resources", "Foraging Sources In Range"). A graveyard's title is not read twice.
  - A description shared by the lines of a list ("Toggle to set this resource's priority when foraging.") is said on the first and not on each (`GraphAnnouncer.Compose`); Space says it anywhere.
  - A blizzard or heat wave is announced when it begins and when it has passed; the game only shows and hides an icon.
  - A transport wagon's panel had no title and read "Condensed UI Test", a text left over in the game's window. It is named, with its driver, what it carries, what it moved last year, and Salvage. A shoal of fish has its name too. A workshop's recipes are the stop "Production", not "Misc.". A pet's name, which is the title, comes last.
  - The villager picker listed every villager of the town in a row, 486 on the busy town. They are groups by profession, laborers first. Its sort buttons are the stop "Sort", each named by its column. Confirm and Cancel are left out: Enter on a villager confirms, Escape cancels.
  - After filling a worker's place, focus lands on the worker and not on the next place: a new line that stands where the focused one was gets the focus (`KeyGraph.Replacement`).
  - A panel begins with what is wrong with the thing, in the game's words: "Workers are unable to work: Missing Source Item(s): Iron, Coal". The game says it only as icons floating over the thing on the map, each with a tooltip (`src/Panels/Alerts.cs`). Icons for what the panel says anyway are left out (can be upgraded, room for workers, production off). Before, a temple stopped for unpaid costs read as "Production, on" and nothing else.
  - A sentence the game broke by hand to fit its box is read as one, with no comma at the break.
  - Monuments: what they give the town is the stop "Bonus", each bonus with its effect, not "Misc.". Buildings that never work (monuments, statues, plazas) no longer show "Production, on, disabled".
  - After a refused press, Space and back still says "disabled".
  - No panel has a stop "Misc." now: it is named by what is in it, in the game's words (Fishing Resources, Livestock, Trees, Guilds, Production).
  - A building on shallow water or across a field's border was refused with "Invalid Placement": the game has no words for those two. They say "Obstructed By Water" and "Obstructed By Crop Field".
  - The cells of a graveyard said "marked for harvest": its plots are resources to the game.
  - A sick crop field's panel begins with "Field Status: INFECTED" and each disease, named once, with its figures. They came last, after the buttons. "Soil Mixture For" with no crop chosen is "Soil Mixture (Clay/Sand)".
  - The warnings a panel begins with were missing for most buildings: the game draws its icons itself and keeps their objects switched off, all but under the mouse. Each icon's own switch is read now (`Alerts.On`). A theater or a healer stopped for unpaid costs says so.
  - Crop fields are in "Needs Attention": crops lost and to what, low fertility, missing crop rotation. Under one problem a line is the building's name alone; the problem was just said.
  - Banners, on the military monument and in a barracks, can be chosen (the owner's choice): each is described by its colors and pattern (`src/Panels/Banners.cs`). The two arrows are one stepper, and Confirm says the banner taken.
  - Achievements are back (the owner's choice). The game counts every settlement of a version named "Mono" as one with custom options; the version is taken out of that check and the rest of it stands, so a settlement with custom options still earns nothing. F10 lists them by category with their progress, and an unlock is announced. The rig is attached to the owner's own Steam account, so a copy outside `steamapps/common` writes nothing to it. Not yet seen: a real unlock on the owner's copy.
- A villager's summary (occupation, age, bars) is on Space only, in worker slots and homes; the slot speaks the name, what they are doing, and what is wrong, ailments included.
- Raids are announced (`src/Events/Raids.cs`): "Raiders are approaching, 190 ne of town" as the game shows its arrows, "Raiders, 100 ne of town" as a party passes 100, 50 and 25 cells, the top bar's other alerts, and the banner of how it went ("Victory"), which is also the banner of a new tier. The history's jump goes to the raiders. The scanner's Raiders lists a party out of sight by its banner, as the minimap shows it.
  - A fight's notification says how it stands, not its title alone; again within a minute, only how it stands ("11 raiders have been killed!"). Two raids at once are told apart.
  - Enter on a raider opens the game's window for them. A tooltip no longer repeats a name that has a count ("Berries 40, Berries").
  - Several identical notifications said as one keep each one's detail in the history (who died).
  - Checked on the rig with two spawned raids, start to end. A party held for a ransom is silent, and announced once released (set by hand; a real refusal was not played).
- The owner reports achievements on Steam, typing in text fields, and the intro film's audio description all good (2026-12-21).
- The owner builds combat on the map: orders, flags, selecting, following a fight. Leave it to them; the military windows are the mod's to fix (2026-12-21). Replaced on 2026-12-22: the mod builds it, to the choices under phase 6.
- The barracks' windows:
  - Recruit opens a screen of its own (`src/Panels/RecruitScreen.cs`): "Units: 4 / 12 (+3)", then a stepper for each kind with its cost, its upkeep and how many there are, then Recruit. At the end the game's reason is said. The game's plus can name the wrong building ("A Barracks is required" for a kind that needs a Fort), so that reason is made anew. Escape closes it.
  - The button beside a soldier is "Dismiss" and the name. The rows move up under it, so it says how many are left and whom it dismisses now. The game does not ask first.
  - Transfer Soldiers: the company to send to is one stepper, then Confirm, a slider for each kind, Transfer. Focus follows each step and returns to the button. The banner's choice does the same, on the monument too.
  - The military companies' page: each company's "Units: 2 / 12" was missing, and a kind of soldier with what it lacks is one line.
  - Checked on the rig with three barracks, a cavalry stable and a monument. Not tried: a Fort's kinds, cavalry with horses, a transfer of several kinds at once.
- The owner's second test session (2026-12-21):
  - Titled parts of a screen are groups, not headings: `GraphBuilder.PushSection`, closed until Right opens it. A part with one line, or alone in its Tab-stop, stays a heading; an empty one is left out. Use it for any new part with a title. Kept as headings: the name of a whole Tab-stop, the pages Space opens, small panels a button opens in place, and what is wrong with a sick field.
  - Storage: a kind says how much of it is there, items in stock come first, "allowed" and "forbidden". Space on an item opens its window (numbers, limits). Unlimited is the top of the maximum, where the game puts it below 0.
  - The town page's eject switch was named after the tier beside it. It and the two bells are named by their tooltips. "Relocate Building Location" is "Relocate".
  - None of this was tried on the rig, which stays off while the owner plays: built, tested, and loaded into their game.
  - An item's production limits: the switch holds the two quotas, and only while it is on. 999999, the game's first maximum, is "Unlimited". The game has two status texts swapped (no building that makes the item says "Missing Workers", no workers in them "Production Unavailable"); the mod says the right one.
  - An audit for more of the same kinds of bug. The game's "--" for no value is never spoken; a good's price is "Buy 12, Sell 8", not "12/8". The trading post's Hints, which the mod did not read, are a group after the building's buttons; those and the crop field's no longer say to click. A forager's switches say "prioritized". A home's stored items put what is in stock first.
  - The same audit, in other languages: names are cut from the game's texts at any language's dash or colon (`TextUtil.BeforeDash`, `BeforeColon`). Before, the price's mouse hint stayed in eight languages, and Keep In Stock kept its "off" in Chinese.
  - The town's two bells were missing. The game hides them when the town page opens before the town center is built, which F1 allows, and then never shows them again until a load; `TownBells` shows them. They and eject stand after the Town Center group, not in it.
  - The technology window has the overview's tabs as a stop. Enter on one closes the tree, with the game's question about unconfirmed points, and opens that page (`KnowledgeScreen.Leave`); the function keys of those pages do the same. In the overview, only Enter opens Technology, not passing over its tab.
- An audit of every panel and every thing Enter can open, for the owner's two kinds of bug: something shown only as a picture, and an entry in the Enter list that does nothing (2026-12-22):
  - Enter on a wild tree nobody had touched did nothing the first time. The game makes the tree an object at the press, and its panel is only ready a frame later; the mod opened it in the same frame (`CellOpen.Tick`).
  - The Enter list holds only what opens something. Drinking water along a shore (five nameless entries on one cell), bodies and tree planting sites are out.
  - A villager, animal or raider picked from the list opens even when they have walked off the cell meanwhile.
  - The settlement's own destroyed buildings were not on the map at all, only in the scanner. The cell says "Tannery (Destroyed)", with the ruins footstep, and Enter opens the window: why it fell, "Rebuild Cost: Logs 13, Stone 3", Rebuild, Clear.
  - Loot, from a raider camp or a salvage site, is named ("Logs 12"), and both windows have "Jump to Target", which moves the cursor there. The relic window has a button to the temple. The game puts these buttons inside OK, where the reader did not look.
  - A hunter's trap slider is "Animal Trapping, yield 2 of 4", the yield being the game's chevron. A berry bush has Relocate. A pet has a button to its home, and its slot there says what it is doing and what is wrong; an empty slot is a line, not a button.
  - A work camp's ratio said nothing at either end of the slider: "Logs 0, Stone 6". The game's sign for endless is "Unlimited" everywhere.
  - "Misc." was left in three buildings: the academy's is "Knowledge", the temple's "Spirituality", the doghouse's "Occupants".
  - The wagon's "Pickup Now" is left alone: the game never reads the order. Not seen on the rig: a real raider camp's loot (the window was opened by hand), a town center's ruins, a crypt, a bridge's panel. The combat flag's window is still not read.
- Unit control and fight notices built, to the owner's choices under phase 6 (2026-12-22). The code is in `src/Combat/`.
  - Orders: right bracket is the game's right-click on the cursor's cell and left bracket attack-move, both through the game's own click with the pointer aimed. A raider on the cell is aimed at by its body, the one nearest the cell's middle; a tree at its trunk (the game's tree probe slants and misses on the mod's straight-down ray, so the tree is made an object first, as the press does). What is said is read back from the units: "10 moving", "10 sent" for work, "10 attacking Raider Brawler", the real spot when the game moved the destination, who was skipped.
  - Selecting: Ctrl+A and Ctrl+Shift+A over the big cursor's square; comma and period step the units there by name, Space toggling the one landed on; Shift+F1 to F4 by kind; Escape clears; a selected unit's cell says "selected". Control groups on Ctrl+Alt with a digit, selected directly rather than by the game's key, whose second press within 1.5 s moves the camera instead; Ctrl+Alt+Shift sets one, working round the game adding the selection once per soldier.
  - Stances: semicolon and apostrophe choose, backslash gives ("Hold Position, 10"). Retreat presses the bottom bar's button.
  - Notices: soldiers wounded and killed by name, a raid party retreating in the game's unused wording, a company engaged after 20 s of quiet. Each spoken raid update beeps toward the raid.
  - Formations: a screen per company, from a barracks' company ("Formation") and beside each company in the HUD's Military list. Width, spacing and facing are sliders; the ranks follow as a grid, front first, Up and Down keeping the column, with the empty rank the game leaves between front, middle and back lines. They are set on the formation the company's next move would take, as the game's Ctrl drag sets them (a direct call, since that is a mouse drag). The game keeps them only while the company is ordered as a whole: a move with others joins them to it, and a move of part of it starts a new one of the default shape.
  - The combat flag: the map's flag mode follows any of the game's flag modes, named by the button that started it ("Flag Combat Area", "Move Flag", the game's rally key); the flag's cell no longer says "marked for harvest" (the game marks every flag available); its window is read with the exploration point's.
  - The combat tutorial's drag selection is replaced with the mod's keys.
  - Checked on the rig in the busy town: every key above; move, attack-move and attack on spawned raiders through the game's click; "Vanguard Company engaged", "Belda killed", "A raider is retreating!"; a company's formation set to 3 abreast, 4.5 m, facing west, then moved, arriving facing west with the shape kept; a combat flag set from the barracks and its window read; placing a building, a field and a road after the pointer change. Not seen: the wounded notice, the raid beep (not readable from the dev client), cavalry.
- The gaps after it, closed with the owner's answers (2026-12-22):
  - A fight's notification is said once in 30 seconds in the same words, even when the game starts it over as a new one when it runs out (it did: "1 predator is attacking villagers!" four times in two minutes). Repeats still go to the history. The rule is the event pipeline's, for every ongoing event.
  - Selecting a control group also says the stance most of it holds ("group 1, 4 Light Infantry, 4 Archers, 3 Horsemen, Defensive Stance"). No key of its own to say the selection, as the owner chose.
  - Walls and gates: the owner wants nothing said about whether the town is sealed.
  - An attack names what the game's click took, which can be another raider in front of the one aimed at.
  - A combat flag's Select Units says what it selected.
  - A tower's guards are counted apart in the selection ("1 guard, 1 villager").
  - Battering rams and catapults were missing from their cells and nameless in the scanner: their objects carry no name. They take the game's terms ("Battering Ram", "Catapult").
  - Moving a work area from a building's panel left the panel holding the keys, so the cursor did not move: broken since the panels came in phase 5, after work areas. The panel now stands aside while the area follows the cursor, and comes back after.
  - Checked on the rig: cavalry recruited and selected ("3 Horsemen"); attacks on a raider camp, a battering ram and a catapult; the wounded notice ("Loana wounded", the soldier wounded by the game's own cheat field); the raid beep (read through the dev client: full right for a raid to the east); an exploration point, a work area and the storage cart moved after the pointer change; a guard selected and moved; the key help listing every combat key; the combat tutorial read with the mod's keys; Select Units on a combat flag. Seen once and not again: soldiers sent at a catapult standing on a ruined building's cell only moved; three more tries attacked it.
  - Not tried: a real ransom (the window was read in the research), the unpaid and desertion flow (not announced, by the owner's choice).
- The open checks after that (2026-12-22):
  - The catapult miss: a target was aimed at the cell's middle when that point lay inside its collider's box as the world's axes draw it. A catapult's box turns with it, so the corners of that box are outside the catapult and the game's thin cast missed it. Each point (the cell's middle, the body's middle, then a grid across the body) is now tried with the game's own look under the pointer (`GetEnemyObjectUnderMouse`) before the click, and the first the game takes for the target is used. A cell's enemies are also only those whose own object has the shape that was hit, as the game's click takes no other. Checked: "8 attacking Catapult" from its cells; on two of them an escort stood nearer and was attacked instead.
  - A real ransom, with an invading army spawned by the game's debug call: the demand ("You have 8 months left to pay 1552 gold to the invaders or they will attack."), Pay Them (off without the gold, as the game draws it; with it, the gold taken), Attack! (the army charges, "Raiders are approaching, 240 ne, 292 sw of town"), Wait, and the army that comes back for the second demand, Pay and Attack! only.
  - The unpaid flow, by the game's own routine for an unpaid month (`MilitaryCompany.OnExpensesUnpaid`) run twice: "Soldiers Are Unpaid!" spoken once, not every 20 seconds; after the second month a soldier deserted, and the game's text ("A soldier has left the village after being unpaid.") is in the history after the title. A month left to run at the game's top speed in the busy town ended it: its no-starvation cheat is not saved.
  - Found: after Wait, the game's side icon that opens the ransom window again was out of reach, and so were all the side icons. They are now the HUD's stop "Waiting" (the owner's name), after the top bar: each icon by the game's title (the army's and the arrivals' have none, and take their window's), Enter the icon's click. The ransom window and the arrivals' are read as before; the others open the game's popup, read as its own screen: title, text, Find, Rebuild All. Find moves the cursor where the game sent the camera (a trader's opens the trading post). Escape clicks the icon again, which is how the game closes it.
  - The ransom window opened from its icon said "You must pay" for a frame before the game wrote the months left: it is read a frame later.
  - Checked on the rig: the stop with the army, a trader and the unpaid soldiers; the ransom window opened from it; the trader's Find opening the trading post and Escape back to the stop. Not seen: Rebuild All (the game made no icon for two houses destroyed).
- The owner's third test session, on their own copy with fixes hot-reloaded (2026-12-24):
  - The town page has no Settlement Status group: it held only Basic Needs and Time Management, which now stand on the page.
  - Traveling is measured apart from the other shares of time, which add up to 100% without it (a villager can be working and traveling at once). It stays last in the group and says so: "Traveling: 53%, counted separately". The same in a building's panel.
  - A value's tooltip is no longer only on Space, the owner's choice: its sentences are spoken after the value, on every screen ("Working: 40%, Time spent manufacturing goods..."), under the Description setting. Its rows of further figures (the ages behind the villager count, a price's parts) stay on Space. A sentence is told by its closing stop (`TextUtil.IsSentence`), checked on the needs' and time shares' texts in all 15 languages. New value lines use `WithValueDetails`.
  - A description after a line that ends a sentence is joined with a space, not ".,". The happiness page leaves out the game's dashes for a need that does not count yet.
  - The Hints switch: turning it on lists the window's hints right after it, and nowhere else in the window (`src/Panels/HintsSwitch.cs`). The same in the professions and items pages, a storehouse's panel, the crop field and the trading post with its small windows. Before, a hint was read where the game draws it, far from the switch, and the crop field's hint on choosing a crop not at all. Hints that leaned on their place name their button now. Checked by reading every window's hints without turning them on; not seen: the switch turned on in the windows themselves.
  - The box tools (harvest, clear, manage) with the big cursor. Space sets a corner on the cursor's cell whatever its size, and a second Space takes the box between. Enter with no corner set takes the cursor's whole square. Clear marks at once, as before. Shift+Enter, new, takes the square (or the box from the corner) back out. Settled after a try with the tool staying on for the big cursor: Enter always closes the tool, and Space is the key for going on with another box. Shift+Enter closes it too, unless something is still selected for clearing or managing.
  - The readout leads with what Enter would take: "Harvest: 12 trees, 3 Rock", or "nothing to harvest", then the usual summary. Only what the filters let through, what is explored, and what is not marked or selected already. With a corner set it is about the box from the corner, after its size, for the one cell too. For harvest the few rules are followed in `src/Map/BoxPreview.cs`; for clear and manage the game's own selection routine is run with nothing added (`GamePointer.WouldSelect`), but for roads, which it looks for too slowly to repeat at every step.
  - The clear tool has no way to lift a mark for clearing; Shift+Enter does what each thing's own window does. A building being demolished is not called back.
  - Checked in the owner's own play: the preview following the filters, and Enter with a 9 by 9 cursor marking the square. The preview of all three tools was read over larger areas (a few ms at most, nothing selected by it). Not seen: Enter and Shift+Enter with the clear and manage tools, and the preview over roads, walls and build sites (none in the new settlement).
  - What a box did is told by name, not as a bare count, and only what that box changed: "9 by 9, marked: 2 trees", where it said "9 by 9, 4 marked", two of them marked before. The same for unmarking, clearing, selecting and taking out; clear and manage end with all that is selected now. This replaces the counts settled after phase 4. A box that changed nothing says "nothing to harvest", with the filters if some are off.
- Audited UI sounds on 2026-12-24. The [action list](research/ui-sounds.md) separates silent actions from ones that share a click or depend on how the player opens a window. Checked the mod, the game's code and Unity button wiring, and listened to 14 effects from the rig. Box tools click before the result is known. Knowledge has clicks for Confirm, Undo and Cancel but no opening sound on F7. No sounds added yet.
  - Placing a building says which way its front faces, "facing north", at the start and first thing after R, where only doors were told: the Firewood Splitter, the shrine, storehouses and everything else without a door said nothing but its size. The game's models face north unturned (read from the doors of every building that has one: a lone door is on that side, but for the clay and sand pits, whose doors the game does not show). For buildings without doors this is taken from the same rule, not seen. Not said when the building's one door is on its front, since "door north" says it; nor for gates, fields, graveyards and planted trees.
- Prepared 62 reusable UI sounds for listening outside the mod on 2026-12-24. The [audit](research/ui-sounds.md) now flags two replacements, the 3.54 millisecond general click and the 13.52 millisecond build menu close. The Sound plugin supplied the original effects. The edited WAVs and MP3s were checked by ear and decoded, with an index and a listening track. How they sit under the screen reader and game audio is still untested.
- Revised all 62 UI sounds on 2026-12-24 after listening to Against the Storm. The [audit](research/ui-sounds.md) describes the softer second pass, two extra takes each for focus and tree marking, and a 14 second test of repeated actions. Listened to both tracks and verified the WAV and MP3 copies. Both sets remain outside the mod. Playback with speech in the game still needs testing.
  - An upgrade's requirements, cost and bonuses are a line each: "Upgrade Cost: 24 Bricks, 5 Iron, 10 Wood Planks". They were titled parts, which fold when they hold more than one line, so the cost had to be opened. The same for the town centre and the trading post.
- Rebuilt all 62 cues and four variations for listening on 2026-12-24. The second pass sounded muffled. The [third pass](research/ui-sounds.md) keeps the natural attack and adds nine new Sound plugin recordings. Checked all 69 WAV and MP3 pairs, including a comparison of six actions at matched levels. The mod still uses its original audio.
  - Too little of a good is said by the Against the Storm mod's rules, the owner's choice (`src/Game/Costs.cs`): a good there is enough of is only its amount, one there is not says "10 Logs, not enough". In the build menu, an upgrade's cost, and the cost to rebuild ruins. After Space places a building and another is in hand: "Shelter placed. Not enough: 10 Logs". What an upgrade requires says "not met" where the game marks it red; a researched technology and one still to research read the same before. The manage tool's upgrade and rebuild costs were bare numbers, their goods only pictures: they are a line each, "Upgrade Cost: 12 Logs, not enough".
  - Announcements for what the game does not notify of, picked by the owner from a list of sixteen (all but a policy unlocked): construction complete, upgrade complete, a building that stops working, storage full, a fire put out, goods stolen, goods spoiled, rats in a building, a trader gone, a harvest in, a pasture grazed out, an exploration point done, the last of the marked work done, healer beds full, a villager wounded. Each has a switch in the mod's settings, under Notifications, on by default. What comes as an event is in `src/Events/News.cs`, what has to be watched for in `src/Events/Watch.cs`.
    - A building's state is told of once it has lasted two days, and again only after it has been gone for twelve: a workshop short of iron stops and starts with every bar. What stands when a settlement opens is not said.
    - A wall is told of once, with its count of pieces, when none of its kind is left to build or after a minute without a new piece. Roads and bridges are told of whole. The town centre's upgrade is left to the game's banner.
    - Goods stolen or spoiled are gathered into one line, under the annual report's headings ("Spoiled: 5 Meat, 3 Berries"). The game spoils goods once a month.
    - Marked work: what a work camp or a build site clears for itself is not counted, nor goods lying on the ground, which villagers carry off unasked. Taking the marks off says nothing.
    - Checked when written: the patches go on and the watchers run in the owner's game. None of the lines had been heard in play yet.
- Selected 40 of the 62 third pass sounds with the owner on 2026-12-24. The [playback decisions](research/ui-sounds.md#playback-decisions) cover controls, windows, orders and results. Focus and hover stay silent. All successful harvest boxes use 29 Mark plants once. Kept the original sets and verified the selected files and listening track outside the mod. No playback changes yet.
  - A building's middle cell named it twice, the second time "marked for harvest" ("Firewood Splitter, Firewood Splitter, marked for harvest"): the game keeps a building's upkeep, the work of repairing it, as a thing of its own standing there. It is left out, and so are the other things the game keeps only as work to do: a fire to put out, a field's tilling, burning and store (`CellScope.IsJob`). Those four were found in the code, not heard.
- Updated the [UI sound plan](research/ui-sounds.md#playback-decisions) on 2026-12-24. Removed the eleven window themes. All settlement windows use 11 and 12. The remaining 29 sounds include 07 Limit reached, which also replaces the old wrap sound. Verified the files and shortened listening track. Copied the 29 WAVs into `assets/sounds/interface` and added their methods to `InterfaceSounds`. Wrap now uses Limit reached. The remaining action handlers are separate work.
  - A pet without a home, as the settlers' first cat is, had a button with no name in its window: the game's button to the pet's home, which the mod names by the home. The game shows it all the same and it does nothing, so it is left out until the pet has one.
- The 29 interface sounds are wired as the [playback decisions](research/ui-sounds.md#playback-decisions) say (2026-12-24).
  - One sound for one key (`src/Audio/SoundChoice.cs`, tested). A key brings several over a few frames: the button, the window it opens, the tool, what came of it. Each is offered with a rank, and the one that says most is played: a button waits two frames for something better, a result is heard at once and drops what says less just after it.
  - A control's own sound comes from its kind and from what the press or step changed, in one place for every screen (`src/UI/Controls/ControlSounds.cs`). A step whose number has not moved within ten frames was at its end. Refusals sound where they are spoken.
  - Windows are compared once a frame (`ScreenManager.WindowSounds`): anything over a scene, and every list, prompt and details page. Not the game over and victory screens, which have the game's own. The knowledge tree and the town overview are one window: going between them is a page turned.
  - What the game carries out is told by patches, only for the length of the player's own press (`src/Audio/GameActions.cs`): salvage, clear, upgrade, repair, rebuild, trade, goods, compost, soil. The game's own voices, selection effects, building placement, build menu opening and profession clicks count as the answer, and nothing but a result is played over them. Its general click and its build menu closing, too short to hear, are silenced where the mod's sound stands for them.
  - A tree placed from the build menu keeps the game's placement sound; the planting sound is for a crop put in a field's year. A road, wall or bridge the game lays without a sound has the button's.
  - Heard once each on the rig, by the list of what was played: menus, tabs, switches, sliders and their ends, wraps, windows by key, pause, the big cursor, overlays, the event history, search with no match, harvest, clear, manage, filters, an exploration point, a road, flattening, a tree, turning a building, professions, workers, demolition, the town centre's upgrade, a transfer of goods, a crop. Not run: a sale or purchase with a trader, compost, sand and clay, repair and rebuild, a wall rectangle stopped half way, a move order that no voice answers.
- The repository on GitHub has the MIT license (2026-12-24, the owner's choice). Sounds, shipped libraries and the mods the code comes from keep their own, under `licenses/`.
- The settlement goes on sounding while the game is paused, asked by the owner (2026-12-24, `src/Audio/SettlementSounds.cs`). A switch in the mod's settings, General, "Game sounds while paused", on by default.
  - The game's pause stops no sound: it mutes the Ambient and Effects volumes, and music and interface sounds go on. Those two mutes are held back. The game over and victory windows still silence the ambience.
  - Every pause counts, the game's menu and the tutorial messages included. Work, animals and voices are silent all the same, since nobody moves. The single ambient sounds the game's code has for the season and the town are switched off in the game itself, paused or not.
  - Checked on the rig by the mixers' values and the sources playing: paused with the switch on and off, the switch turned while paused, a hot reload while paused. Not heard: the rig has no audio device. Not run: game over and victory.
- "Game sounds in the background", a switch beside it, off by default (the owner's choice, 2026-12-24). The game turns all its sound off when its window loses the focus; with the switch on it does not. The game's own Run In Background has to be on, as it is by default, or the game stops. Checked on the rig by sending the game its focus messages with the switch on and off, not by changing windows.
- A list of jobs on Shift+W, asked by the owner (2026-12-25, `src/Hud/JobsScreen.cs`). Every villager, in groups with their counts: the idle first, then laborers, then the other professions by name.
  - Enter opens a group. A line is the villager's name, what they are doing, at what, and where they are; while they are on the way, where they are going too ("Ada, Building, 8, 3, to Homestead Build Site, 12, 4"). Enter there puts the cursor on them.
  - The idle of every profession are one group. What the game says they pass the time with ("Pondering Existence") is heard only inside it, with their profession. Idle is what the game counts as idle time, less guards, soldiers holding a place, the wounded, the sick and those under the player's orders. Children and the disabled are never in it.
  - The list is live: a villager who takes up work leaves the idle, and the focus goes to the next one.
  - Checked on the rig in the busy town, 512 villagers: groups, lines, going to a villager, a focused villager leaving the group. The list takes 5 ms at worst. Not seen: a town with nobody idle, soldiers, the bedridden.
