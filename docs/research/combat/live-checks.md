# Combat research: what the rig showed

Run on the rig on 2026-12-20, game version 1.1.2a (Mono), in the busy town: 452 villagers at load, year 2, one Barracks, three Lookout Towers, no walls or gates, six raider camps. No code was written. The other files in this folder are the code reading; this one is what was tried live, and what the mod does today.

Each check says PASS, FAIL, or what was seen. "Through the mod" means read with the mod's own screens and keys. "By eval" means read or called from the dev evaluator.

## How the rig was set up

- Gold and gear added by `MiscUtilities.AddItemsToSettlement(new ItemGoldIngot(), 5000)` and the like: weapons, bows, arrows, shields, hauberks. Counts update only after the game runs a few seconds unpaused.
- Twenty villagers spawned, then five Light Infantry and five Archers recruited into the one company, "Vanguard Company".
- Raids spawned by `combatManager.DebugSpawnRaidGroup(group, count)` (a real edge spawn) and `DebugSpawnRaidGroupAtLocation(group, count, position)`.
- Wolves by `animalManager.DebugSpawnWolvesAtPoint(count, position)`.
- The ransom window by raising `AskForRansomEvent` on the event manager. The console cheat `ShowRansomUI` does the same.
- None of this was saved by hand. The rig's snapshots in `~/ff-rig/saves` are untouched. The game may have autosaved into the rig's live save folder.

## The game's combat keys

Read from `HotkeyManager.Instance.hotkeys`. These are the defaults.

- Stances: Offensive is Semicolon, Defensive is DoubleQuote, Hold is Quote.
- Rally is Slash.
- Select infantry F6, archers F7, cavalry F8, all military F9. The mod's window keys take all four.
- Control groups: 1 to 9 recall, Left Ctrl with 1 to 9 sets. The mod uses 1 to 4 and Ctrl with digits on the map, so these clash.
- Soldier menu M. Toggle unit widgets F3. Attack-move is Left Alt held. Formation editing is Left Ctrl held. Select town centre Z. Explore flag V. Follow villager has no key.

## Numbers that live in assets

Soldier types, read live:

- Barracks and its second tier (the Fort) take Archer, Light Infantry, Heavy Infantry and Pikeman. The Cavalry Stable takes Horseman and Lancer. The player has no catapult.
- Archer: 20 gold, upkeep 6, 40 arrows, back line, search range 80 m in every stance, training 18.
- Light Infantry: 25 gold, upkeep 8, shields, front line, search ranges 50, 20 and 12 m for Offensive, Defensive and Hold, training 20.
- Heavy Infantry: 60 gold, upkeep 15, needs the Fort to train, training 28.
- Pikeman: 32 gold, upkeep 10, needs the Fort, no shield, training 28.
- Horseman: 60 gold, upkeep 15, mounted, shields.
- Lancer: 180 gold, upkeep 31, mounted.

Buildings:

- Barracks tier 1: 12 soldiers, range 60 m, life 4000, the panel shows "Armor: 12".
- Lookout Tower: 2 guards, range 70 m, life 500, monthly cost 5.
- Town centre: range 60 m, garrison 10, life 1800.

Combat numbers:

- Veterancy at 4, 8, 15 and 25 kills. Each level gives 5% damage and 10% life.
- Wounded time before death: 250 seconds (the code default is 75).
- Chance to be wounded and not killed: 0.48 at 10 villagers, 0.42 at 50, 0.26 at 150, 0.10 at 450.
- Repair: 5 life per unit of work.
- Height bonus for projectiles: 0 at 0 m, 1.25 at 5 m, 4.3 at 10 m, 13 at 20 m.
- Life seen on units: Archer 150 to 165, Light Infantry 280, Raider Brawler 140, Raider Archer 100. A Raider Archer's window showed armor 7 and damage 29.

Raids: all of it is in `raid-data.md`. In short:

- Easy: 32 to 48 months apart, 2 raids in 9 years, first raid in year 8.
- Medium: 24 to 48 months, 2 in 7 years, first raid in year 5, invading armies from year 68.
- Hard: 12 to 48 months, 3 in 8 years, first raid in year 3, armies from year 40.
- A raid's size is 10 to 30% of the villager count. Ransom chance is 0.3 to 0.5 for large raids and 1.0 for armies.
- Camp life is 1500 to 4000, a camp tower 700 to 900.

End-of-raid ranks, in the game's order, each with banner text and a sound:

- Crushing Defeat, Massacre, Major Losses, Significant Losses. Sound `UI_Combat_Defeat_01`.
- Pillaged! and Pyrrhic Victory. Sound `UI_Combat_PyrrhicVictory_01`.
- Victory, Major Victory, Resounding Victory, Flawless Victory. Sound `UI_Combat_Victory_01`.
- The banner prefab holds its name as live text (`TextMeshProUGUI`), so the mod can read it. `RankShownToPlayerEvent` carries the rank; `rankName` is the English name used in code, the banner text is what the player sees ("Major Losses" on a banner whose prefab is called Major Defeat, "Pillaged!" on Robbed).
- The rules are in `combatManager.endOfRaidRanksRO`: shares of villagers and soldiers lost, buildings destroyed, gold and items stolen, and the raid's size. They are not shown to the player.

## Recruiting

The barracks panel through the mod, today:

- Relocate, Salvage, "Health: 4,000/4,000", "Armor: 12", Upgrade.
- "Retreat", "Flag Combat Area", "Jump to Target" (disabled with no flag).
- "Enter text..., text field, Vanguard Company, disabled", then "Rename Military Company".
- "Monthly Cost: 70", "Combat Efficiency: 100%". The game's label is Combat Efficiency, not morale.
- "Veterancy:" with no value. The value is stars, drawn only.
- "10 / 12" with no label. It is the company's count.
- Recruit, Military Companies Window, Disband Company, Transfer Soldiers, Change Company Banner.
- Per division: "Archer", "5", then each soldier as "Name, Idle, button" followed by an unnamed "button". The unnamed one dismisses the soldier.

The Recruit popup through the mod: FAIL.

- It reads "Soldier Recruitment", "Capacity: 0 / 12", each type's name twice, "Recruitment Cost", "Monthly Cost", a count, and "0, toggle, on, disabled".
- The plus and minus buttons (`Buttons/Increase`, `Buttons/Decrease`) cannot be reached.
- The queued count reads as loose texts: "Capacity:", "0", "12", "(+ 10 )".
- The Train button reads "Recruit, button" and keeps a stale tooltip, "A Fort is required in order to train this unit", even when enabled.
- It needs its own handler: one stepper per soldier type, the reason a type is off, the totals, Train.
- Reasons seen in `maxReason`: "Not enough villagers are available for training" and "A Fort is required in order to train this unit".
- With counts set by invoking the plus button's handler, pressing Train through the mod worked.

What recruiting does:

- Recruits are soldiers at once, state "Idle". There is no trainee stage.

## Selecting

All by signal, all PASS, and all silent in the mod today:

- `SelectAllMilitaryUnitsSignal`: 10 selected.
- `SelectAllRangedSignal`: 5. `SelectAllInfantrySignal`: 5.
- `SetControlGroupSignal(0)` then `ControlGroupSignal(0)`: 10 back.
- A control group's `members.Count` was 100 for 10 soldiers. `SetControlGroup` adds duplicates, as the code reading said. Count distinct members.
- A right-click move leaves the selection as it was. A left click clears it.

## Stances

- `SetSelectedSoldierStanceSignal`: Hold then Defensive, PASS. Read back from `soldier.stance` and `GetProminentStance()`.
- An attack-move and a direct attack order both switch the soldiers to Offensive, and they stay there.
- Nothing is spoken and no control shows the current stance as text.

## Moving

- Move: aim `GamePointer` at the cell, push `Mouse1ReleasedSignal` inside `GamePointer.Clicking`. PASS.
- States go "Moving To Destination" then "Waiting For Command". About 30 seconds for 25 cells at speed 1.
- The destination shifts silently when the cell cannot be walked. A water cell sent the soldiers about 16 m away. The mod must read back where they were really sent.
- On open ground the ten stood as a block: five columns 4 m apart, infantry in the south row, archers 8 m north, all facing south (yaw 180).
- Attack-move through the game's own path, with `InputGate.SimulateKey` holding Left Alt: PASS. `commandedToPointIsAttackMove` was true.

## Attacking

- The game's right-click with the mod's pointer aimed at a raider's exact position did NOT pick the raider. It became a move order to that spot. So the attack order cannot go through the pointer.
- The direct call `CommandUtility.CommandSelectedUnitsToAttack(raider.combatComp, Input_Default.playerInputTaskPriority, selectedObjs)`: PASS. Seven of ten took it. This is a direct call the mod will need, with a comment saying why.
- Their target source was `PlayerCommand` and `targetIsInputSpecified` was true. After the kill they went on as `PlayerCommandContinualSearch`. State "Attacking".
- After the fight they walked back to the last point they were ordered to.
- Kills are counted per soldier for veterancy.

## The company flag

- "Flag Combat Area" in the barracks panel puts the game in `Input_ExploreMode` and closes the panel. The mod says nothing: its explore mode does not know combat flags.
- Placing with the pointer aimed and `Mouse0PressedSignal` then `Mouse0ReleasedSignal`: PASS. The flag stood on the cell. Soldiers went "Meeting at point" then "Guarding".
- The left click cleared the unit selection.
- The flag's cell reads "Combat Flag, marked for harvest". The mark is wrong: a mod bug.
- Enter on the flag opens the game's `UIExploreFlagWindow` (state `Input_SelectGameObject`), but no mod screen reads it and nothing is spoken.
- The window holds: "Combat Flag", "A meeting point for soldiers.", Retreat To Barracks, Select Units, Move Flag, Clear All Flags, Exit.

## The rally flag

- The Slash key ("Rally Stance") made a `CommandFlag_Rally` flag, and the soldiers walked to the company flag, not to it. It draws no one, as the code reading said. Do not build on it.

## The bottom bars

Through the mod, today:

- "Combat Settings", "Toggle Military Banners".
- The company button reads as an unnamed "toggle, off", twice, with one control id used for both. It stayed "off" after select-all.
- "Select Infantry Units, F6", "Select Archer Units, F7", "Select Cavalry Units, F8, disabled", "Select All Military Units, F9". These name keys the mod has taken. "Crop Summary, F6" shows too.
- With soldiers selected four more appear: "Offensive Stance", "Defensive Stance", "Hold Position", "Retreat to Garrison". No key is named and the current stance is not marked.

## The military overview

Through the mod (F8), today:

- "Capacity: 10 / 12", "Monthly Cost: 70", then infantry and cavalry totals: "5 Light Infantry", "0 Pikemen" and so on.
- Per company: the Rename button, the name field, "Monthly Cost", "Combat Efficiency: 77%", "Veterancy:" with no value.
- Divisions: "5 Archers" reads joined; "5" and "Light Infantry" read split.
- Alert icons read by their tooltips: "Villager has no shield!...", "Villager has no melee weapon!...".
- Missing: the company's own count line, the button that finds its barracks, the veterancy value.

The Town tab:

- "Toggle Garrison Villagers, toggle, off", "Toggle Shelter Inside, toggle, off", "Eject Garrisoned Villagers, toggle, off, disabled" are read.
- There is no count of who is inside.

## The bell

Rung by `townCenter.ToggleGarrison()`.

- Ten villagers went "Garrisoning". Nine were inside after 12 seconds, and the town centre's `maxNumTargets` was 9: it shoots one target per occupant.
- Soldiers ignored it. They stayed "Guarding".
- No blurb, and the mod said nothing.
- The sound is the prefab `Sound_Temp_Garrison_Bell`, a 3D source: spatial blend 1, minimum 25 m, maximum 250 m, linear rolloff. So it fades with the camera's distance from the town centre.
- The bell was turned off again by the same call. It does not end by itself.

## A raid, start to end

Raid 1: fourteen raiders of the group `RaidGroup_MostlyThieves`, spawned at the map edge.

- They appeared about 190 cells from the town centre.
- The mod said nothing at spawn.
- "The village is being raided!" was spoken on first sighting, about 28 seconds later.
- The raiders formed up for about 30 seconds, then marched at about half a cell a second at speed 1.
- `isVillageAttackAware` stayed false all through: the fight was more than 300 m from the town centre. So the "under attack" state cannot be the mod's only sign of a raid.
- Eleven were killed. The end blurb was spoken as "Village Was Raided!".

What the mod's event history held afterwards:

- "The village is being raided! A party of 14 raiders is attacking! 1 raider is damaging buildings!"
- Then one "The village is being raided! 1 raider has been killed!" for each kill. The same title was spoken 12 to 15 times.
- "Building Destroyed! ..."
- "Village Was Raided! Raid Size: 14, Raiders killed 11, Villagers killed: 3, Structures destroyed: 1, Items pillaged: None, Train guards and build towers..."

Raid 2: six raiders of `RaidGroup_BrawlerMix`, spawned at a cell near the barracks.

- The top bar's alert, "Raiders are approaching", showed at once. S says it at the end of the status line. Nothing is spoken unprompted.

What this means for notices:

- The blurb is updated in place and its title never changes, so the mod speaks the same title again and again. Speak the line that changed, not the title.
- "A raid camp has attacked your villagers!" (description "1 raider is attacking villagers!") is spoken every few seconds in this town. The mod's repeat rule does not hold it back.
- The same with wolves: four wolves in the town gave "Predators are attacking!" about fifteen times in 40 seconds, some as "x2" and "x3", with the description "1 predator is attacking villagers!".
- Combat notices need their own rule: say what changed, and hold repeats back for a while.
- The spawn itself (`RaiderGroupSpawnedEvent`) should be spoken. The game shows it for 10 seconds on the top bar and with arrows; the mod says nothing.

## Raiders on the map

- A raider's cell read only the ground: "soil, 73, 101". Raiders are not named. Enter said "Nothing to open".
- Wolves are named: "soil, Wolf, Wolf, Wolf, Wolf".
- A raider's `widgetBlackboard.displayName` is the localization tag, such as "RaiderUnit_Archer". Raiders have no `SelectableComponent`.
- The raider window, opened by `inputManager.SelectRaider(raider, false, false)`: the mod's selection screen reads it well. "Raider Archer", the description, "Health: 100/100", "Armor: 7", "Damage: 29".
- So the cell readout and Enter need raiders added, and Enter can open the game's own window.

## Sound

- A raider's and a soldier's `AudioSource` are 3D: spatial blend 1, minimum 1 m, maximum 500 m, custom rolloff.
- The `AudioListener` is on the main camera, about 82 m up and about 100 m south of the cursor's cell. So what is heard is placed around the camera, not the cursor, and everything near the cursor sounds ahead.

## The wounded

- `resourceManager.woundedVillagersRO` held two farmers, state "Wounded", `canBeSelected` false, with `woundedTime` at 16 and 166 seconds.
- A wounded villager's cell named her ("Cara") with no word that she is wounded. Enter offered the cell's list (a birch tree and so on), not her.

## A soldier on the map

- A soldier's cell reads "soil, Everand": the name, with no soldier type or state.
- Enter opens the villager panel: the name field, Follow Villager, Shelter, "Occupation: Light Infantry", "Status: Waiting For Command", Age, Education, Ailments, Hunger, Warmth, Happiness, "Health: 100%", then storage with the occupation items "Shields, Weapons, Hauberks".
- Not there: stance, target, armor, damage, veterancy.

## The ransom window

- The mod already reads it, through the generic `EventWindowScreen`: screen `settlement.event.ransom`, titled "An Invading Army Demands Payment". The text and buttons are the game's own.
- It was spoken as "An Invading Army Demands Payment. You have 0 seconds left to pay 809,900 gold to the invaders or they will attack." The figures are nonsense here because no ransom was pending; the wording is what matters.
- The game's text says "seconds", but the number the game puts in it is months (`UIRansomEvent.UpdateDecisionTimer` divides the time left by a day's seconds and by 30). That is the game's own slip, and the mod passes it through.
- The text changes as the timer runs. The screen reads it live when focused; nothing speaks the time running out.
- Its list a moment later: the text "You must pay 0 gold to the invaders or they will attack.", "Pay Them, button", "Wait, button". "Attack!" is hidden in wait mode, which is what a forced open gives.
- Closed by the window's own `Close()`. Not tried: a real demand, with its timer, Attack and the second raid.

## A raider camp

- Its cell reads "Raider Encampment".
- Enter opens the game's panel through the mod: the name, and "Raiders encampments are a threat to your settlement. Clearing them out will yield spoils and delay future attacks on your people." Nothing else: no health, no raider count.
- By eval: the camp has a `SelectableComponent` and a `CombatComponent`; `raidersRO` gave its raiders by name (six Raider Brawlers at the small camp nearest the town). The busy town has five small camps and one large, 305 to 997 m from the town centre, with 6 to 13 raiders each.
- `respawnTime` was negative at five camps and positive at the one that had lost raiders.

## A Lookout Tower

The panel through the mod reads well already:

- Previous and Next building, Relocate, Salvage, "Monthly Cost: 5", "Health: 500/500", "Armor: 12".
- Upgrade with its line, the description, the upgrade bonuses ("Increased Durability", "Additional Ranged Damage", "Increased Attack Range"), "Current Tier: 1 / Next Tier: 2", the Production toggle.
- Occupancy: "0/2, 1 open", "Unfilled", "Slot Disabled".
- The towers in the busy town had no guards, so a guard's line was not seen.
- The panel shows no range and no damage. Range is 70 m in the asset.

## Walls and enclosure

- The busy town has no walls or gates, so nothing about them was seen live.
- The area ids work as the code reading said: `gridGraph.GetAreaForNode(node, FloodFillType)` gave 2 near the town centre and 2 at cell (500,500), for all four fill types, and minus 1 at cell (5,5), which is in the unwalkable border. `FloodFillType` is nested: `AIPathfinding.AIGridGraph.FloodFillType`.
- So the test "is the town sealed" needs a walkable node outside the walls to compare with. A raid's spawn points are the natural choice.

## Not checked

These wait for the build, or need a town made for them:

- A real ransom demand: the timer's wording, Pay, Attack, Wait, and the raid that returns.
- The rank banner as it shows after a raid, and whether the mod's blurb hook or `RankShownToPlayerEvent` is the better place to speak it.
- A destroyed camp's loot window (`UIEnemyDefeatedEvent`). The generic event screen is registered for it; the loot's names are only in tooltips, so check that they are read.
- A tower with guards in it: the panel's guard lines, and a tower shooting.
- Walls and gates: their panels, a gate's open and closed state, the sealed test with real walls, a breach, fences and hedges, a wall that ends at water.
- Shelter Inside: what villagers and livestock do. Eject.
- The scanner with raiders on the map, in fog and out.
- The transfer and banner pickers. Disband. Renaming a company (the rig cannot type into text fields).
- The unpaid flow and a desertion. A company left without a barracks.
- The canvases that show only during an attack (`UIVisibleOnRaidSpotted`).
- Whether edge arrows and minimap banners need the Spotters technology.
- The military monument and its taunt.
- A formation set through `Formation` members: facing, width, spacing.
- Retreat, by the barracks button and by the bottom bar.
- A battering ram or a catapult: its cell, its window, its sound.
- Cavalry, and a selection that mixes cavalry and foot.
- Tower guards and ordinary villagers under orders.
- Bears and boars. A dog in a fight.
- Whether the wounded timer stands still while the village knows it is attacked.
