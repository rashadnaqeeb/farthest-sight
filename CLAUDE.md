# Farthest Sight

A screen-reader mod for Farthest Frontier, for blind players. A MelonLoader mod in C#, on the game's Mono build.

`docs/devlog.md` is the plan: what is built, what comes next, and the decisions behind both. Read it before starting work, and add to it when a piece is done or a decision is made. `docs/dev.md` says how to build, test, and drive the test rig.

## The owner

The owner is blind and uses a screen reader. Everything written here, in the docs and in replies, is read that way: headings, plain lists, short sentences. No tables, no diagrams, no ASCII art.

## Game facts

- Farthest Frontier by Crate Entertainment, Steam app 1044720. Unity 2022.3, closed source.
- Two builds ship side by side. The default one is IL2CPP and cannot be modded. The mod targets the other, in the `Farthest Frontier (Mono)` folder, which comes with MelonLoader preinstalled. The Mono build turns Steam achievements off; the mod turns them back on (`src/Overview/Achievements.cs`), and never writes to the account from a copy outside a Steam library, the rig's included.
- Game code is in the global namespace of `Assembly-CSharp.dll`, plus `Assembly-CSharp-firstpass.dll`.
- The decompiled game is in `decompiled/`, which is gitignored and never redistributed. `tools/decompile.sh` makes it again after a game update.
- The owner plays the Windows build on a Mac, through Steam with NotProton and Sommelier for speech. MelonLoader loads through a proxy `version.dll`, so Wine needs the override `version=n,b`.

## Where the code comes from

- The core comes from the Wrath of the Righteous mod (`../wotr-access`): host and module split, input, screens, the UI graph, settings, localization.
- Speech and audio go through Loadstar (`../loadstar`), as in the Wrath mod.
- Dev tooling follows the Grim Dawn mod (`../gdaccess`).
- The Against the Storm mod (`../stormwatcher`) is the closest game in shape. Trust its ideas; treat its code with caution, since it was written fast.
- The tile cursor follows the idea of VisionNotIncluded (`../VisionNotIncluded`): small sections that each read one thing about a cell, joined by a composer. The idea only, not the code.

## Rules

- Read the game's own code before writing anything that touches it.
- Press the game's controls. A screen clicks the live control or sets the live toggle, slider or field, so the game's sounds, checks and refusals come along. Calling a service directly is an exception, and a comment says why.
- Read live. Take state from the game at the moment of speaking. Cache nothing the game can change, and hold ids, not object references, across frames.
- Localize every string the mod speaks. Text that comes from the game is already localized: pass it through.
- English is the source table. Every other language's table is machine-translated from it and kept in step: a change to an English string changes it in every language in the same commit.
- Prefer the game's own text. When the game has a string for something, speak it, or use its localization key; never invent wording where the game's exists. Use the game's words for things, never the names in its code.
- Never hide information from the player. No list is cut short and no count stands in for what is there. Leave out only what repeats what was just said or says nothing. Developer tools are not the player's and stay out of what the player is shown.
- When a mod key changes, or what it does, update the tutorial text with it: `docs/dev.md`, "The tutorials".
- Speech values the player's time: terse and professional. "max", not "cannot increase this value". No filler, no repeating what was just said.
- Only speech that answers a key the player just pressed may interrupt. Everything the game starts queues.
- Everything the module hooks is undone when it is disposed, or a hot reload doubles it.
- Development runs on the test rig, never on the owner's own copy of the game, and the rig never speaks over the owner's screen reader. Launch and drive the rig freely, unless the owner has said they are playing or testing: then they are on their own Steam copy and the rig stays stopped.
- Commit on main. The repository is public on GitHub, under the MIT license; never push or publish without the owner's word.
