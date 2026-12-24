# Working on Farthest Sight

How to build, test and run the mod. Everything here runs on the Mac.

## Build and test

- `dotnet build host/FarthestSight.csproj -c Debug` and the same for `module/FarthestSight.Module.csproj`. A build only compiles; it stages into `build/Debug`.
- `dotnet test tests/FarthestSight.Tests.csproj` runs the unit tests. They compile the mod's plain C# parts (the UI graph, settings, text helpers) with no game.
- `python3 tools/strings/loc.py check` checks the string tables against the code: every key the code uses exists, and every key in a table is used.
- The .NET SDK is in `~/.dotnet`; set `DOTNET_ROOT=$HOME/.dotnet`.

## The test rig

The rig is a private copy of the game's Mono build in `~/ff-rig`, with its own Wine prefix. It never touches the owner's game in the Steam folder; the scripts refuse to.

- `sh tools/rig/setup.sh ~/ff-rig` makes the copy. Run it again after the first launch: that switches the prefix's audio off.
- `sh tools/rig/deploy.sh ~/ff-rig` copies the build in. With `--module-only` it copies only the module and string tables, which is safe while the game runs.
- `sh tools/rig/launch.sh ~/ff-rig` starts the game unfocused and silent, with the dev server on, and waits for it.
- `sh tools/rig/stop.sh ~/ff-rig` stops it.
- `sh tools/rig/saves.sh` handles the rig's saves. `~/ff-rig/saves/busy-town` is the busy town below; `small-town` is a settlement of four buildings.
- `python3 tools/rig/busytown.py setup buildings save fruit villagers=500 save fields save` grows the loaded settlement into a busy town with the game's cheats and the mod's own placing: free buildings that finish at once, no starvation, the map revealed. Each word is a step; the file says what each does.
- `python3 tools/rig/perfrun.py` times the mod on the loaded settlement: it presses the mod's keys across the map, the scanner, the HUD, the windows and the panels, and prints the worst and mean time of each key, each screen's read and each scanner backend. `perfrun.py scanner big` runs only those parts; `--over 5` leaves out what stayed under 5 ms. `idle` runs the game at top speed and prints the tick's stages. A debug build only.

The rig runs windowed at 1280 by 800 with run-in-background on. Speech goes only to the dev server's log (the `dev-mute` marker), never to the owner's screen reader.

## The dev client

`python3 tools/ff.py` talks to the dev server on port 8781. `--help` lists every command. The main commands:

- `status` says running, starting, hung, crashed or stopped.
- `launch --build`, `deploy` (builds, then hot-reloads the module if the game runs), `stop`.
- `speech`, `log --grep TEXT`, `graph` (the focused screen as the mod sees it), `gui --path NAME` (the game's UI tree), `state`, `game`.
- `input ui.down ui.activate` injects mod actions; `key DownArrow Enter` presses real keys. Both print what was spoken after.
- `eval 'C# expression'`, or `eval -` with the code on stdin. Multi-statement code with `foreach` over generics sometimes trips the evaluator; a `for` loop works.
- `shot` saves a screenshot to `build/shot.png`.
- The rig has no audio device. `FarthestSight.Audio.InterfaceSounds.TakePlayed()` in `eval` gives the interface sounds played since it was last asked, each with its frame: a key should bring one at most.

## The game's texts

`~/ff-rig/game-texts/en.tsv` holds every English term of the game as term, tab, text. To reuse a game string in a table, write the value as `@Term English words`.

## The tutorials

The game's tutorials, window hints and guided start tell the player to click, drag and press the game's keys. `src/Game/AdaptedText.cs` changes only the lines that clash with the mod; its strings are `settlement.tutorial.*`.

- Key names in them are filled in as they are read, so moving an action to another key needs nothing.
- When an action is renamed or removed, or a key comes to do something else, update the sentence that describes it, in every language. They describe: the harvest tool's corners, removing, finishing and filters (Space, Shift+Space, Enter, F, and the big cursor's square with Enter and Shift+Enter), moving a work area (cursor, Space, Escape), the function keys for professions, policies, the technology tree and items, selecting units and ordering them (Ctrl+A, the brackets), stepping a number (Left, Right, Shift, Ctrl), Space for details and for an item's storage limits, and Enter on a technology.
- A new way of doing what a tutorial describes needs the same: check the tutorial texts (`grep ^TutorialScreen_ ~/ff-rig/game-texts/en.tsv`).
- After a game update, check that the terms in `AdaptedText` still say what they did, and have the same lines in every language.

## The owner's copy

The owner tests on their own Steam copy, with the rig stopped. The scripts refuse Steam's folder, so this is done by hand, and only when the owner asks.

- Always a debug build, with the `dev-server` marker and without `dev-mute` or `dev-fps`: the owner hears speech, and `ff.py` drives their game on port 8781.
- Files: the host to `Mods/FarthestSight.dll`; the module and its pdb to `UserData/FarthestSight/module/`; `assets/`, `prism.dll`, `loadstar.dll` and Sommelier's `prism_orca_bridge.dll` to `UserData/FarthestSight/`; `vendor/Mono.CSharp.dll` to `UserLibs/`. All under `Farthest Frontier (Mono)` in the game's Steam folder.
- While the game runs, replace a file by copying to a new name and moving it over, never by writing into the open file.
- Steam launch option: Sommelier's `sommelier-run` with `--dll version` (MelonLoader's proxy), then a small `sh -c` that swaps the standard `Farthest Frontier.exe` in Steam's command for the one in `Farthest Frontier (Mono)`, then `%command%`.
