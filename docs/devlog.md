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
- Overlays (fertility, desirability and the rest) are probably not going to be needed as a mode. The tile cursor still gets the infrastructure for them, so adding one later is cheap.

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

### Phase 5: the game's screens

The HUD, building panels, the town overview, villagers, trade, knowledge, notifications and events, tooltips, items.

### Phase 6: combat

Raids and their direction, towers, walls and the bell, then unit control: selection, control groups, orders, stances, the barracks flag, raider camps.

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

- Data that lives in game assets, not code: the default key bindings, the pathfinding node size, building footprints and costs, whether translated text holds icon tags. Needs an asset extractor or a look in the running game.
- How the Mono build performs in a large town.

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
