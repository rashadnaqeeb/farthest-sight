# UI actions that need sound

Farthest Frontier v1.1.2a, Mono build, with Farthest Sight. Checked 24 December 2026.

This list covers player actions the mod exposes. I grouped repeated controls by what they do. “Silent” means I found no dedicated UI sound on that path. Speech, a footstep on arrival, and workers making noise later are separate. Some actions already click but give no clue what changed. Those are called out below.

## Existing sounds that need replacing

- The general click lasts 3.54 milliseconds. The game uses it for both buttons and grid movement. It is easy to miss under speech and gives the same answer to different actions. Give buttons a latch, grid movement a softer wooden step and the first corner a peg tapping into place.
- The build menu close lasts 13.52 milliseconds. Replace it with a short slide that settles against wood. The 185 millisecond opening and 374 millisecond category sounds are useful references.
- The HUD uses that same tiny click on several window, troop and stance buttons. Replace it with the relevant action sound. Check the key and the HUD button separately.
- A clip under 50 milliseconds deserves a listening check. Padding it with silence will not help. Listen for an audible body and decay under speech, especially during repeated key presses.

## Third pass for listening

Start with `Compare` in `Documents/farthest sounds/Third pass`. Each pair plays the second pass followed by the third. The loudest 80 milliseconds of each cue have the same average power for this comparison. The six pairs are focus, button press, increase, panel opening, tree marking and Knowledge.

The second pass sounded distant and muffled. Filtering out the high frequencies and smoothing the attack removed the detail of fingers, wood and paper making contact. The third pass keeps the attack and uses lighter gestures and lower playback levels for frequent actions. Nine new Sound plugin recordings supplied material including a wooden bead, a key switch, leaves and a book page.

Use `Repeated actions` to judge the relative levels and `All sounds` to hear each numbered file once. Playback with the screen reader and game still needs testing.

## Second pass reference

Start with `Repeated actions` in `Documents/farthest sounds/Second pass`. The first pass sounded scratchy when repeated. The new 14 second track runs through focus, a button, adjustments, panels, grid movement, marking and three different outcomes. Tree marking starts at 8 seconds.

I listened to the UI and marking sounds from Against the Storm and checked how the game plays them. The hover is a rounded tap. Stormwatcher restarts it when focus moves. Against the Storm uses three leaf rustles for marking at 8 percent volume before mixing. The game avoids repeating the same take immediately. The new effects use Sound plugin recordings throughout.

- For 01 Move focus and 27 Mark trees, try the main file and the two extra takes in folder 05. Avoid playing the same one twice in a row.
- Let a new focus sound cut off the last one. Keep the screen reader speaking. Skip focus when another sound already describes the result.
- Listen with speech before choosing final levels. Check a held arrow key, several changes to a quota and a run of harvest boxes.

## File numbers

All three sets cover the same 62 actions in the same order. Numbers 01 to 22 cover controls, 23 to 46 tools and the map, 47 to 51 selections and orders, and 52 to 62 the eleven windows. The window sounds last about half a second. The effects are outside the mod for review.

- Replace the general click with 02 Button press, 25 Move on grid or 26 Set corner, according to the action.
- Use 12 Close window for the build menu close.
- Choose 27 to 30 by what was newly marked. Use 31 for removing marks and 32 for clearing.
- Use 16 for no change, 17 for a refusal and 18 for a partial result.

## Priorities

1. Mark trees. A soft movement of leaves with a little wood underneath. Save the axe for actual felling.
2. Remove marks. A short rustle that draws back.
3. Nothing changed. A soft, hollow tap, distinct from the harder knock of a refused command.
4. Move focus. A quiet, rounded tap, short enough to repeat under speech.
5. Press a button. A muted wooden click with a little more weight than focus.
6. Turn a switch on or off. A catch seating and releasing.
7. Open Knowledge with F7. A brief quill stroke on parchment.
8. Close a window. A short paper slide with a muted wooden stop.

Use one sound per result. A themed window opening can do the work of the button click. A box of 30 trees should make one sound. Keep the spoken counts, names and reasons.

## Harvest, Clear and Manage

The first corner and the completed box already click. Both use the same roughly 4 millisecond clip. The second click happens before the mod knows what changed. It also plays on an empty box. These outcomes need distinct feedback.

- Start a tool, switch tools, finish with Enter or leave with Escape.
- Set the first corner or back out of just that corner.
- Open filters with F and close them again. Include or exclude a resource or building type.
- Mark trees or loose logs for harvest. Use one leaf rustle for the whole box.
- Mark stone. Use a soft rattle of pebbles.
- Mark bushes or berries. Use a quick leafy pluck.
- Mark mixed resources. Use one broad brush through twigs.
- Remove harvest marks with Shift+Space or Shift+Enter.
- Select for clearing, take things out of the selection or cancel it.
- Commit Clear. A short rake through debris would distinguish the order from selection.
- Lift existing clearing marks with Shift+Enter.
- Add to or subtract from a Manage selection.
- Prioritize, salvage, upgrade or rebuild the selected objects.
- Find nothing eligible, nothing new or nothing to remove.
- Issue or withdraw the same orders from a single resource's panel. Include culling a fruit tree and ordering an excavation.

Two presses of Space take a box and keep the tool running. Enter finishes a box or takes the cursor’s cell or square. Use the actual change reported by the tool for all three. In particular, a tree already marked should never sound like a new order.

## Controls shared by all screens

These are silent by default unless a specific control below already plays something.

- Move between rows, columns, buttons or list entries. Preserve the existing wrap sound.
- Jump to a heading, first or last entry, or another section with Tab or Shift+Tab.
- Enter the HUD, switch HUD sections or return to the map.
- Activate a button or its secondary action.
- Toggle a checkbox, choose an option or change a tab.
- Expand or collapse a group, including closing a build category.
- Open a dropdown, choose a value or dismiss it.
- Increase or decrease a number, drag a slider by keyboard or reach a limit.
- Enter a text or number field, accept the edit or cancel it.
- Search by typing, move through matches, clear the search or find no match.
- Open and dismiss details, hints, a tooltip, a picker or a confirmation.
- Accept, decline, cancel or go back one screen.
- Try a disabled action, enter an invalid value or have the game refuse a command.

## Settlement windows

The function keys have no dedicated opening or closing sounds. Each line suggests a short opening cue. Use a quiet wooden tap when switching between tabs inside the same window. Play it once when the page actually changes.

- F1 Town. A heavy ledger opening onto a desk.
- F2 Happiness. A brief, soft gathering of voices without words.
- F3 Policies. A seal pressed into wax.
- F4 Professions. Wooden tally pieces sliding together.
- F5 Settlement Items. A small crate lid lifting.
- F6 Crop Summary. Dry grain brushing through a hand.
- F7 Knowledge. Quill on parchment.
- F8 Military. Leather straps shifting with one buckle clink.
- F9 Annual Report. A sheaf of pages flicked square.
- F10 Achievements. A single medal touching wood.
- F11 Tutorials. A lighter booklet opening.

The HUD buttons for Professions, Items, Crops, Knowledge and Achievements already play a generic click. Their function keys bypass those buttons. Make the theme follow the window, including when opened from the HUD. Avoid adding a third sound for focus.

## Inside the windows

- Town. Start an upgrade or relocation, change garrison orders or eject villagers. The bell itself already rings in the world.
- Policies. Adopt, change or repeal a policy.
- Professions. Set the laborer minimum or builder limit, toggle automatic refilling or open a profession’s list of people. Ordinary assignment buttons click even when there is nobody to assign.
- Items. Change view options, open an item, set or reset production and storage quotas, or dispose of a quantity.
- Crops. Expand a field, collapse it or go to its panel.
- Knowledge. Switch grid and tree navigation, cross a tier or category, follow a prerequisite or unlock, or reach a dead end.
- Knowledge. Spend a point provisionally or increase a rank. Use a single pen stroke. A locked node or insufficient points should sound different.
- Knowledge. Open the unsaved changes question. The actual Confirm, Undo and Cancel buttons have their own click.
- Report. Change pages, unfold a category or open the history for a row.
- Tutorials. Open an entry and return to the list.
- Top bar. Open or dismiss food, health, happiness, knowledge, monthly gold and difficulty details.

## Building, terrain and flags

- Take up the initial Town Center for placement or return to scouting.
- Start relocation, turn a footprint clockwise or counterclockwise, or cancel placement.
- Set or release a starting point for a road, bridge or wall.
- Switch between a wall line and a rectangle. The rectangular wall's first corner already ticks.
- Set or clear a corner for a field, field expansion, graveyard or flattening job.
- Submit a terrain job or finalize a run. Distinguish continuing from leaving the tool where the placement sound alone is ambiguous.
- Reject a blocked site, bad slope, invalid size, unreachable spot or incomplete run. Only sound an attempted action, never every invalid preview.
- Retarget a work area or grazing area, set it or restore the old location.
- Send a mobile building such as the storage cart to a new location.
- Place, move, remove or clear exploration and combat flags. A stake in soil and a short cloth flick would fit.

## Selection and building panels

- Open the chooser when several things share a cell. Choose one, cancel or find the target gone.
- Open a panel for an object without its own selection sound, such as ordinary wild resources. Check for a native sound before adding one.
- Close a panel, cycle buildings or fields, or follow a link to a home, workplace, worker, builder or excavator.
- Rename a building, villager, pet, company or religion.
- Enable or halt production, pause construction, prioritize a site, upgrade or salvage.
- Salvage a wagon, rebuild a ruin or clear the remains.
- Adjust worker, builder or excavator slots. Open the villager list, sort it, hire someone or remove them.
- Toggle recipes, heavy tools or barrel stocking. Change production ratios or the work camp's wood and stone balance.
- Allow or exclude a storage category or item. Distinguish partial selection.
- Choose forage priorities, set traps or order fruit trees planted.
- Assign or remove a temple relic. Choose a military monument or company banner.
- Follow a villager or send one to shelter.
- Adjust herd size, split a herd, slaughter animals, manage a kennel or choose a destination barn.

## Farming and trade

- Open a rotation year, select a crop, plant it, move it by a month or clear it. Try a pinch of seeds for planting.
- Add clay or sand, choose a field for compost, queue compost or change automatic composting.
- Switch visiting traders. Open or dismiss Buy/Sell, Transfer Items, Transfer Gold, relic or tome windows.
- Set a quantity, change between buying and selling, choose all or reset the trade.
- Complete a purchase or sale. Reserve the coin sound for a successful transaction.
- Transfer goods or gold, cancel stocking, toggle Keep In Stock or request an item.
- Refuse a trade for lack of gold, space, a suitable building or a willing merchant.

## Time, navigation and events

- Pause, resume or change speed. The game changes the ambient mix on pause. A latch closing and opening would make the state clear even in a quiet settlement.
- Grow, shrink or reset the map cursor.
- Toggle fertility, groundwater, desirability, height, fruit trees, grazing or goat grazing.
- Cross into a work area or out of the last one. An optional border cue could accompany the footstep.
- Set or clear the ruler. Its movement cues already exist.
- Set or replace a bookmark, or try an empty slot.
- Change scanner category, subcategory, item or instance. The optional directional beep and the wrap sound already cover some moves.
- Open, submit, leave or cancel scanner search. Signal no matches or a vanished target.
- Jump to a result, bookmark, town, control group or event, and return. Landing already plays the cell sound where available. A failed jump needs more help than a successful one.
- Step through event history, reach either end or try an event without a location.
- Open or dismiss a Waiting entry, warning or event question. Keep the original notification sound separate.
- Use Find or Rebuild All from a Waiting popup.
- Admit or turn away arrivals, answer a ransom, find loot or a temple, or acknowledge a raid, salvage or excavation result.

## Soldiers and orders

- Select units in a box, select by troop type with the keyboard, toggle a company or clear the selection.
- Step through units and add or remove just one.
- Save, recall or replace a control group, or recall an empty one.
- Browse stances and apply Offensive, Defensive or Hold Position by keyboard.
- Open formation settings and change width, spacing or facing.
- Open Recruit, adjust the numbers by type, recruit or dismiss a soldier.
- Choose another company and transfer soldiers by type. Disband a company.
- Select a flag's units or send them back to barracks.
- Change combat slowdown settings.
- Give a move, attack-move, attack or civilian work order. Native voices and charges can already answer. Prioritize orders nobody took, partially accepted orders and redirected destinations.

## Main menu, pause menu and mod

- Open or close New Settlement, Load, Settings, Credits, Achievements, the pause menu and its subpages.
- Continue, start, resume, restart, reroll, return to the main menu or quit.
- Set the settlement name, terrain, size, seed, difficulty, guided start and other world options. Open advanced or custom settings and apply or restore them.
- Randomize the name or map seed. The game ships three suitable effects. The Randomize button I found has a missing playback target, so check these in play before making anything new.
- Confirm the scouts' message or skip the introduction.
- Create, overwrite, load or delete a save. Distinguish a submitted request from completion or failure.
- Change game settings, language, notifications or key bindings. Apply, reset or resolve a conflict.
- Open or close the mod menu, key help, settings, voice list and key bindings.
- Capture, replace, add, clear or restore a binding. Cancel capture, encounter a conflict or press again to take a key.

## Sounds to leave alone

- The build menu opening and its category opening sound.
- Building placement and the first Town Center question and placement.
- Profession assignment clicks and the five Knowledge confirmation buttons.
- Existing building and animal selection effects. The game maps 96 selection tags, including the Trading Post, crop fields and some livestock.
- Villager and pet voices, combat charges, bells, existing alerts, objective sounds, raid direction, victory and defeat.
- Footsteps, fog, map edges, height and warning tones, ruler crossings and list wraps.

I would also keep pure readouts speech-only. That includes time, people, weather, stores, coordinates, directions, repeated descriptions and individual typed letters. Keep unexplored terrain quiet.

## Where to check during implementation

- `BoxMode.Select` plays the click before the result. `BoxMode.Report` compares what was marked or selected before and after. Use that difference, including the marks lifted by Clear.
- `FocusShow.Moved` is empty. `FocusShow.Wrapped` already plays the wrap sound. Only sound a move the player made.
- `WindowKeys` and `BottomBars` reach the same windows through different routes. Check the page that actually opened, especially when leaving Knowledge prompts about pending points.
- `GameClock.Tick` checks whether pause took effect. The game mutes ambient audio and effects while paused, so test both directions with the UI volume in use.
- `AudioManager` can play selection and order voices. `EffectsAssetMap` handles object selection by tag. A generic sound on every panel open would overlap these.

## How I checked

I traced the mod's input bindings, screen registrations, controls and result handlers against the local game code. I checked the Unity scenes and shared assets for direct Play callbacks, including callbacks with no type name. I also read the game's audio and selection effect maps. This was a static audit. An assigned sound may be muted, interrupted or out of range in play.

I listened to 14 extracted effects from the private test copy. The tiny general click is almost a pin tick. The button press and building menu have a woody mechanical snap. The category opens with a heavier clack. The chopping samples have a sharp attack and a softer wooden tail. The library and academy mix paper with voices. For new sounds, keep the material detail and omit speech, music and long tails.

Design repeated focus sounds to be clear at low volume. Keep them lighter and shorter than activation sounds. No game recordings belong in the mod.
