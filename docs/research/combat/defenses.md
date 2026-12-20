# The town's defenses: code reading for the combat slice

Game version 1.1.2a, Mono build. Everything here comes from `decompiled/Assembly-CSharp` and `~/ff-rig/game-texts/en.tsv`. Nothing was run. Things the code could not settle are in the last section, "To check live".

File names are given without the folder. Pathfinding files are in the `AIPathfinding` folder.

## The short version

- Towers, the town centre and the barracks share one base class, `CombatResidence`. The building does the shooting, not the people inside. It shoots only with someone inside, at one target per occupant.
- The bell is two flags. `TownCenter.isGarrisoning` is the plain bell. `CombatManager.isUberTownBellActive` is "Shelter Inside". There is no hotkey for either.
- The bell has two sets of controls: icons floating over the town centre on the map, and toggles in a panel. Both call the same methods. All are icon only, with tooltips set in prefabs.
- Gates have no player control at all. They close by themselves when a raider enters their trigger.
- The game never tells the player whether the town is enclosed. The pathing grid holds the answer as flood-fill area ids, which a mod can read.
- Building repair after combat is automatic. The player's only lever is to send selected villagers to repair faster.

## Guard towers

### Classes

- `GuardTower : CombatResidence` in `GuardTower.cs` (98 lines).
- `CombatResidence : Residence, ICombatQuerier, ITaskReceiver, ISimpleReserver` in `CombatResidence.cs` (644 lines). Abstract. Its subclasses are `GuardTower`, `TownCenter` and `Barracks`.
- The shooting part is the building's `CombatComponent`, field `combatComp`.

### The three tiers

They are one building with upgrades, told apart by name.

- Lookout Tower, `BuildersData_DisplayName_TowerLookout`.
- Watch Tower, `BuildersData_DisplayName_TowerLookout_Tier2`. Unlocked by tech, text `TechTree_DescriptionOverride_098`.
- Battlement Tower, `BuildersData_DisplayName_TowerLookout_Tier3`. Unlocked by tech, text `TechTree_DescriptionOverride_114`.

### Model

- Registered in `resourceManager.guardTowersRO` through `AddOrRemoveGuardTower`, in `GuardTower.Start`.
- Range: `CombatResidence.circleRadius => combatComp.attackRange` (`CombatResidence.cs:89`). The number is a prefab value per tier, read live from `combatComp.attackRange`.
- The radius shows while placing (`showCircleOnPlaceable => true`) and while selected (`OnSelected` turns on `selectionCircle` and `combatRadiusDisplay`).
- Who mans it: guards. `GuardTower.Awake` adds `ResidentsAreWorkersComponent`, so the tower's residents are its workers. Guards live in the tower. The mod's existing worker and occupancy reading covers the slot count.
- A policy adds slots: `Policy_DescriptionOverride_09`, "Lookout towers can hold +{0} additional guard(s), but their upkeep is increased by {1}%."
- It shoots only when occupied. `CombatResidence.UpdateCombatComponent()` (`CombatResidence.cs:204-210`) sets `combatComp.maxNumTargets = Max(occupancyComponent.numOccupants, 1)` and `SetCanAttackBack(numOccupants > 0)`. One target per occupant.
- It does not need line of sight. `AttackTargetSearchEntry.cs:93-96` gives buildings a `StationaryAttackSubTask` with `withinDistModule.lineOfSight = false`.
- It does not shoot at buildings. `PerformCombatQuery` (`CombatResidence.cs:212`) sets `doNotAttackBuildings = true`. Targets are scored by distance, minus 30 if retreating, plus 20 for the current target.
- Towers ignore boars when there is nothing else: `teamsToFilterWithNoTarget = Team.Boars`.
- Team: `combatManager.guardTowerTeamDefinition`.
- Height bonus. Ranged damage gets a bonus from height: `combatManager.projectileDamageBonusByHeight.Evaluate(projectileStartHeight - (groundY + 1.2))`. See "The height bonus display" below.
- Raiders avoid defended ground. `_withinRadiusOfThisDefenseScoreModifier = 130` (`CombatResidence.cs:31`). On `ConstructionComplete` (`CombatResidence.cs:249`) the tower finds buildings and gates in its radius with `Physics.OverlapSphere` and calls `Building.AddCombatResidenceInRange(this)`. Each such building reports the penalty through `Building.GetDefensesWithinRadiusScoreModifier()` (`Building.cs:7427`). A gate halves it.
- Items a tower stocks. Melee: Weapon, SimpleWeapon. Ranged: Bow, Crossbow. No armor. Food stock is scaled by `villagerHealthSetupData.foodStockMultiplierWorkResidence`.
- Crossbows for guards need the policy effect `hunterAndGuardCrossbows`, text `Policy_DescriptionOverride_11`.
- Attack speed tech: `GE_BuildingAttackSpeedModify` sets `combatComp.attackSpeedModifier2` by building tag. Text `TTE_BuildingAttackSpeedModify_MarksmanTraining`.
- Info window flags: `GuardTower.GetInfoWindowFlags()` returns `ShelterLayout | Deactivation | Garrison`.

### How guards behave

From `VillagerOccupationGuard.cs`.

- `canGarrisonAtTownCenter = false` and `usesDefaultRetreatSearchEntry = false`. Guards ignore both bells.
- `InCombatGarrisonSearchEntry(villager, -30, 160)` with `requireBow = true`. A guard with a bow or crossbow goes into the tower when there is a target; the priority rises to 160. A guard without a bow fights on foot outside.
- Search range is 40 when the guard works at a `CombatResidence` and has a bow.
- `GuardRetreatSearchEntry` (priority 110) sends the guard back to the tower when its target retreats and the guard is over 80 metres away.
- Arrows are fetched 10 at a time: `SeekItemEntry(ItemID.Arrow, 10u, ...)`. State text `VillagerState_GatheringArrows`, "Gathering Arrows".
- Inside a combat garrison the villager itself stops fighting: `Villager.OnEnteredStructure` (`Villager.cs:3375-3390`) calls `SetCanAttackBack(false, CantAttackBackReason.InCombatGarrison)`.
- Related task classes: `IdleInGarrisonSearchEntry`, `InCombatGarrisonTask`, `GarrisonSubTask` (at least 5 seconds inside, stays while the building has a target), `ArcherCantShootGarrisonSubTask` (soldiers; other fork).

### Missing weapons and ammunition

From `CombatResidence.cs:309-643` and `DefensiveBuildingWidgetBlackboard.cs`.

- Four flags on `defenseWidgetBlackboard`: `hasNoAmmo`, `hasNoArmor`, `hasNoMeleeWeapon`, `hasNoRangedWeapon`. Bits 33 to 36.
- A flag is true only when the unit lacks the item, the building's storage lacks it, and the town's storage lacks it.
- `MissingAmmo()` compares soldiers' `soldierTypeData.arrowCapacity` with `resourceManager.arrowItemInfo.unusedCount`.
- The player sees these only as icons over the building (`UIDefensiveBuildingAlerts.cs`), with tooltips. A mod reads the blackboard flags and speaks the game's strings.
- Strings: `UIWidget_MissingAmmo`, `UIWidget_MissingMeleeWeapon`, `UIWidget_MissingRangedWeapon`, `UIWidget_NoFunds_DefensiveBuilding`. Text is in the strings section.

### The height bonus display

`CombatRadiusDisplay.cs` (141 lines).

- While a tower is selected, the game draws "+N" numbers at points inside the radius. Each is the ranged damage bonus the tower gets against a target standing there.
- Colour bands: 0, up to 3, up to 6, more.
- It is purely visual. There is no control and no text object a reader could find.
- A mod can compute the same number per cell from `combatManager.projectileDamageBonusByHeight`, the tower's projectile start height (`combatComp.rangedProjectileSpawnPointIndicator.transform.localPosition.y` plus the tower's position) and the ground height at the cell.

## The town centre as a defense

`TownCenter : CombatResidence, IManuallyInteractable` in `TownCenter.cs` (385 lines).

- Team: `combatManager.townCenterTeamDefinition`.
- `alertBuildingsInRadiusAsDefensiveStructure = false`. It does not give nearby buildings the raider penalty.
- No radius is shown: `showCircleOnPlaceable => false`. Selecting it opens the town overview (`uiManager.windowManager.OpenTownCenterMenu()`), not a selection panel.
- It shoots like a tower: only when occupied, one target per occupant.
- Capacity is `Residence.maxTemporaryResidents`, a prefab value per tier. The vacancy check is `ResidencyComponent.HasTemporaryVacancy` (`ResidencyComponent.cs:102`).
- Live reads: `occupancyComponent.occupantsRO`, `numOccupants`, `numVacancyClaims`, `maxVacancyAvailable` (`OccupancyComponent.cs`).
- Strings for the count: `ResidencePanel_GarrisonedVillager` "Garrisoned Villagers:", `UITownCenter_GarrisonedVillagers` "Garrisoned".

## The bell

### The two states

- Plain bell: `TownCenter.isGarrisoning` (`TownCenter.cs:33-55`). Saved (`TownCenter.cs:75-85`). Setting it calls `resourceManager.SetTownCenterGarrisoning`. Read town-wide as `resourceManager.townCenterIsGarrisoning`.
- Shelter Inside: `CombatManager.isUberTownBellActive` (`CombatManager.cs:564-577`). Saved (`CombatManager.cs:814, 974`). Setting it raises `UberTownBellToggledEvent`.
- The code calls Shelter Inside the "uber bell". The game's words are "Shelter Inside".

### Every way to ring it

There are exactly three callers of `TownCenter.ToggleGarrison()` outside `TownCenter` itself, found by grep. There is no hotkey: no bell term among the `Hotkey_*` strings and no bell signal in the input code.

1. Icons over the town centre on the map: `UIBuildingSubWidgetTownCenter`.
2. Panel toggles: `UITownCenterGarrison`.
3. Right-click with villagers selected: sends those villagers in, without ringing the bell. See "Sending villagers in by hand".

### `TownCenter.ToggleGarrison()`

`TownCenter.cs:181-208`.

- Flips `isGarrisoning`.
- Starts `GarrisonRoutine`, which calls `SpawnFX()` every `fxInterval = 2f` seconds. `SpawnFX` makes a particle effect and an `AudioSource` prefab. So the bell sound repeats every 2 seconds while the bell is on.
- Raises the C# event `onGarrisoningToggled`.
- Updates the widget blackboard:
  - `showTownBell = (isGarrisoning || isVillageAttackAware) && !isUberTownBellActive`
  - `showUberTownBell = isUberTownBellActive || (isVillageAttackAware && !isGarrisoning)`
  - `showEject = !isGarrisoning && occupancyComponent.numVacancyClaims > 0`
- `UpgradeInternal` stops garrisoning when the town centre upgrades.

### What villagers do: the plain bell

- `GarrisonGlobalTaskSearch.cs` runs only while `resourceManager.townCenterIsGarrisoning`.
- Villagers who are not starving and not dangerously exposed to weather go to a garrisoning town centre with a temporary vacancy.
- The task is `TCGarrisonSubTask` with `considerAsRetreating = true`. Villager state `VillagerState.State.Garrisoning`, text `VillagerState_Garrisoning` "Garrisoning".
- It is wired per villager in `VillagerOccupationWantsAndNeeds.OnTownCenterIsGarrisoningChanged` (lines 294-309), as a proxy entry at priority 120.
- They stay while the town centre garrisons and their spot is claimed. They leave if starving or dangerously exposed.
- Only as many as fit. The rest carry on. The tutorial says so: "While there is not room for all".
- Those inside make the town centre shoot.

### What villagers do: Shelter Inside

- `ShelterGarrisonSearchEntry.cs`, priority 119. Added in `SetupSearchEntries` when `usesDefaultRetreatSearchEntry` is true. Children get it too.
- While `isUberTownBellActive`, a villager goes into its own home or its work residence. Task `ShelterGarrisonSubTask`, state Retreating, text `VillagerState_Retreating` "Retreating".
- Inside, the villager restocks food. It leaves when the bell ends, or when starving or exposed.
- Both controls that set the uber flag also call `ToggleGarrison()`, so Shelter Inside rings the plain bell as well. The town centre fills first (priority 120 against 119), everyone else goes home.

### What soldiers, guards and livestock do

- Guards ignore both bells (`canGarrisonAtTownCenter = false`, `usesDefaultRetreatSearchEntry = false`).
- Soldiers: not settled here. `SoldierRetreatSearchEntry.cs:21` uses `ArcherCantShootGarrisonSubTask`, and the stance `SoldierStance_Retreat` is "Retreat to Garrison". Both belong to the soldiers fork. No bell reference was found in the soldier code that I read.
- Livestock: no bell reference found. `LivestockSeekShelter*` follows `herd.wantsToBeInside` (set at `Herd.cs:818`), which is about weather and season, not the bell.
- Wagon drivers leave the wagon when raiders or bears are within 20 metres (`KickOutAroundThreatSearchEntry`), bell or no bell.

### How the player is told

- The repeating bell sound and particle at the town centre.
- The icons over the town centre change.
- Villagers' state text changes to "Garrisoning" or "Retreating".
- No blurb, message or event-log line for the bell was found in code.
- On a villager's death the log adds `Event_VillagerDeath_03A` "{0} was garrisoned at the time." or `Event_VillagerDeath_03B` "{0} was not garrisoned at the time."

### How it ends

- Only the player ends it, by pressing the same toggle again, or by pressing Eject, which stops garrisoning first.
- An upgrade of the town centre also stops it.
- It does not end by itself when the raid ends. Nothing in `TownCenter`, `CombatManager` or `VillageAttackAwareness` turns it off.
- Both flags are saved, so a save made with the bell on loads with the bell on.

### Eject

- `TownCenter.Eject()` (`TownCenter.cs:288-299`): stops garrisoning if it is on, then `occupancyComponent.ClearOutEnterableBuilding()`.
- Available only when `showEject` is true: bell off and at least one vacancy claim.

### Sending villagers in by hand

- `TownCenter.PerformManualInteraction` (`TownCenter.cs:320-369`). With villagers selected, a right-click on the town centre sends them in.
- Task `TCGarrisonSubTask` with `manuallyInstructedToGarrison = true`, at priority `Input_Default.playerInputTaskPriority`.
- A hand-sent villager stays until the bell has been seen on and then goes off. So with the bell never rung, it stays until ejected.
- The cursor changes to `uiAssetMap.cursorGarrison`. That is the only sign the game gives before the click. There is no text.
- This crosses the orders fork.

### A destroyed or unbuilt town centre

- `TCBuildingRuins.cs` and `TCBuildsiteWidgetHelper.cs` show the Shelter Inside icon on a ruined or unbuilt town centre, and listen to `UberTownBellToggledEvent`.
- For an unbuilt town centre, `UIBuildingSubWidgetTownCenter.OnToggleGarrison` sets only the uber flag.

## The bell's controls

All three toggles are `CEToggle`. `CEToggle.OnPointerClick(PointerEventData)` (`CEToggle.cs:205`) needs `isActive`, `button == Left` and no drag. It flips `isToggledOn` and invokes `onClick`. It does not read the mouse itself.

### Icons over the town centre on the map

`UIBuildingSubWidgetTownCenter.cs` (271 lines).

- `bellToggle` (`CEToggle`): the plain bell.
- `uberBellToggle` (`CEToggle`): Shelter Inside.
- `ejectButton` (uGUI `Button`): eject.
- Handler for both toggles: `OnToggleGarrison(CEToggle)` (lines 102-114). It does `combatManager.isUberTownBellActive = uberBellToggle.isToggledOn; townCenter.ToggleGarrison();`.
- Handler for eject: `OnEject()` calls `townCenter.Eject()`.
- Hover handlers only show highlights.
- Visibility comes from the blackboard (`TownCenterWidgetBlackboard.cs`): bit 37 `showTownBell`, 38 `showUberTownBell`, 39 `showEject`, 40 `isGarrisoning`. The bell icons appear only when the village is attack-aware or a bell is already on. Outside an attack, the map icons are not there.
- Icon only. No text. Tooltips are prefab-set: `BuildingTooltip_Bell` "Toggle Garrison Villagers", `BuildingTooltip_UberBell` "Toggle Shelter Inside", `BuildingTooltip_Eject` "Eject Garrisoned Villagers". These terms are not referenced in code.

How a click reaches them. World widgets are not ordinary canvas controls.

- A world widget is a pooled `UIWidget` (`UIWidgetParent.widgetInstance`), drawn as `SpriteDisplayQuad` quads.
- `UIWidgetParent.GetDynamicSpriteMouseData` (`UIWidgetParent.cs:573-622`) collects the pointer handlers under each interactable sprite into `quad.onPointerClick`, `onPointerDown`, `onPointerUp`, and the `CursorOverTooltip` into `quad.displayTooltip`.
- `Input_Default.cs:215-300` does the dispatch. It reads the real mouse: `Input.GetMouseButtonDown(0)`, `Input.GetMouseButton(0)`, `Input.GetMouseButtonUp(0)`, and the quad under the mouse position. On release over a pressed quad it calls each handler's `OnPointerClick` with a new `PointerEventData` whose button is Left (`ProcessHoveredSpriteDisplayQuads`, lines 266-303).
- `WidgetRaycaster.cs` is an empty class.
- So the map icons need a real mouse position and press to work through the game's own route. A mod cannot press them through the event system. It can call `CEToggle.OnPointerClick` on the widget's toggle with a Left `PointerEventData`, which is what the game's dispatch does. The panel toggles below are the simpler target.

### Panel toggles

`UITownCenterGarrison.cs` (155 lines). A prefab component; no code references it. The devlog says the mod already reads "the town centre's bell toggles" in the town overview, which is where this presumably sits.

- `garrisonToggle.onClick -> OnToggleGarrison`: calls `townCenter.ToggleGarrison()`.
- `uberBellToggle.onClick -> OnToggleUberBell`: sets `combatManager.isUberTownBellActive = toggleChanged.isToggledOn`, then `townCenter.ToggleGarrison()`.
- `UpdateToggles`: while garrisoning, only the active kind's toggle is shown. The other is hidden until the bell is off.
- Ordinary canvas controls. A press through `CEToggle.OnPointerClick` works with no mouse position.
- Icon only. Tooltips are prefab-set, presumably the same three terms.

`UITownCenterEject.cs` (126 lines).

- `ejectToggle` (`CEToggle`). Disabled when `showEject` is false.
- `OnEjectToggled -> townCenter.Eject()`.
- Enabled and disabled icons only. No text.

### What a reader of text and tooltips would miss

- The state of each bell. It is shown by the toggle's look and by which toggle is visible. Read `townCenter.isGarrisoning` and `combatManager.isUberTownBellActive`.
- Why eject is disabled: the bell is on, or nobody is inside.
- How many are inside against how many fit.
- That the map icons exist only during an attack.
- The garrison cursor for the right-click order.

## Knowing the town is under attack

This crosses the raids fork; here is the part the defenses use.

`VillageAttackAwareness.cs` (248 lines), held at `CombatManager.villageAttackAwareness` (`CombatManager.cs:187`).

- Raiders only: `includeRaiders = true`; wolves and bears false.
- Attackers are added from `VillagerAttackedEvent`, `BuildingAttackedEvent` and `PlayerFoundCombatTarget` (raiders with no `defendable`).
- Every 3 seconds of real time it keeps attackers within 300 metres of the town centre (`minDistanceFromVillageSq = 90000f`) in `selectableAttackerObjects`.
- `isVillageAttackAware` raises `VillageAttackAwarenessChangedEvent(bool isAttackAware)` when it changes.
- `SelectNextAttacker()` cycles through attackers. `UITopBar.SelectNextAttacker()` (`UITopBar.cs:1897`) moves the camera to the next one. `CombatManager.SelectNextAttackerVillageIsAwareOf()` is at `CombatManager.cs:2021`.
- The top bar's `attackAlertPanel` shows one of: `UITopBar_AttackAlertDescription` "Your village is under attack", `UITopBar_EarlyAttackAlertDescription` "Raiders are approaching" (on `RaiderGroupSpawnedEvent`, hidden after `earlyAttackAlertDuration`), `UITopBar_ExcavationAttackAlertDescription` "Your relic excavation site is under attack".
- This flag is also what makes the bell icons appear over the town centre.

## Villagers hiding without the bell

- `VillagerRetreatSearchEntry`: a villager retreats to its residence when damaged in the last 10 seconds or near raiders or bears. `timeBetweenRetreats = 10`, `distFromClosestShelterToRetreat = 60`.
- `StayInShelterSubTask.cs` (used at `VillagerRetreatSearchEntry.cs:62`): hides in its own home. `minWaitTimeToLeave = 10f`. Every 5 seconds it checks for `Team.Raiders | Team.Bears` within `villager.enemySearchDistanceInBuilding`. It stays while raiders are near. Around non-raiders it stays at most `maxWaitTimeAroundNonRaiders = 90f`.
- Who fights back: `VillagerAttackTargetSearchEntry.VillagerStateAllowsFightingBack`. Never children or infants. Hunters, guards and soldiers always. Others only when carrying nothing or standing still.
- A villager who finds a target calls for help: `VillagerAcquiredTargetCallForHelp(villager, instigator, callForHelpDistance)`.

## Shelters that are not defenses

- `TemporaryShelter`, `TemporaryShelterWidgetBlackboard` (bit 33, occupied), `UISubWidgetTemporaryShelterAlerts`, `UIShelterTierInfo`, `SeekShelterSearchEntry`, `SeekShelterService`, `SeekShelterTask`: weather exposure and housing. Not combat.
- `ShelterConstructedEvent` and `ShelterListUpdatedEvent` belong to housing.
- `UIModuleUpdateRadiusFlag.cs` and `UIModuleUpdateRemoveAsTargetButton.cs` are unreferenced and unrelated to combat.

## Walls

### Model

`Wall.cs` (614 lines).

- One `Wall` building per cell. Tag "Wall". Listed in `resourceManager.wallsRO`.
- `[Flags] ActiveSubSegments`: Single, StraightNS, StraightEW, DiagNESW, DiagNWSE, N, NE, E, SE, S, SW, W, NW, and ramp flags.
- `initialActiveSubSegments`: the direction it was laid in, from `ActiveSubSegmentsForRot`.
- `activeSubSegments`: its current connections to neighbours.
- `GetActiveSubSegmentsCompassComponents()` (`Wall.cs:365`): the compass directions this cell connects in.
- `IsDiag()`.
- `hasShoreBlocker`: a wall end at water is sealed by a "ShoreBlocker" nav volume (`WallBuilder.BlockShoreline`).
- Saved: rotation, both segment masks, pillars, shore blocker.
- Info window flags: `GateLayout`, which is Salvage, HideCapacityPanel, NoStorage.
- Raider target limits come from `combatTargetLimitSetupData.walls*`.
- `ResourceManager.AddOrRemoveWall` (`ResourceManager.cs:3260`): `hasBuiltWalls` turns true only for walls with `baseMaxLife >= 350f`. It feeds achievements only (`Monitor_PopulationNoWalls`, `NoWallsIntStat`).

`WallBuilder.cs` (1082 lines).

- `UpdateSegments` recomputes neighbours' connections (`TrimSegments`, `UpdateIntersection1`, `UpdateIntersection2`, over 8 directions), ramps, gate tilt, pillars and shore blockers.
- `UpdateAllSegments()`.
- `BuildManager.GetSegmentNeighbors(pos, list, "Wall")` (`BuildManager.cs:1290`), `SegmentUpdated` (1295), `wallAndGateTags`.

### Names

- Palisade Wall `BuildersData_DisplayName_WallPalisade`.
- Fortified Wall `BuildersData_DisplayName_WallFortified`. Tech text `TechTree_DescriptionOverride_106`: unlocks fortified wall and gate, and palisade walls and gates can upgrade.
- Health techs: `TTE_BuildingStatsModify_MaxLife_FortificationEngineering`, `TTE_BuildingStatsModify_MaxLife_MortarReinforcedPalisades`.
- The bottom-right toolbar has a walls mode: `ToolbarBottomRight_Walls` "Manage Walls", `Hotkey_ToggleWallsMode` "Toggle Walls Mode", `SelectionMode_Walls` "Walls", `SelectionMode_Towers` "Towers".

## Gates

`Gate.cs` (183 lines).

- Tag "Gate". Listed in `resourceManager.gatesRO`.
- `isWide`: a wide gate covers two cells. Cells come from `WallBuilder.GetPositionsForGate(gate, out list, cellSize)`.
- Rotation snaps to 45 degrees.
- No player control. No lock, no open button, no close button.
- `OnTriggerEnter` and `OnTriggerExit`: the gate closes when an object on layer "Raiders" enters its trigger. It opens when the last one leaves or dies (`RaiderDestroyedEvent`). The state is only two visual objects, `open` and `closed`. A mod can read which is active.
- `GetDefensesWithinRadiusScoreModifier()` halves the tower penalty for a gate. Raiders are steered toward gates rather than walls near towers.
- Panel: `GateLayout`.
- `UIBuildingSubWidgetAlerts.cs:1434`: gates never show the upgrade icon in the widget.
- `GateBuildSite.cs`: placing a gate destroys the wall cells or wall build sites under it.
- Placement refusals: `InvalidPlacement_Overlap_Walls`, `InvalidPlacement_Overlap_Gates`, `InvalidPlacement_Walls_Required`, `InvalidPlacement_Gates_Required`.

## Pathing, enclosure and gaps

### The grid

`AIGridNode.cs`.

- `PathableFlags`: InWater 1, InternallyNotPathable 2, BuildingBlockedInternally 4 (walls), BuildingNotBlockedInternally 8 (other buildings), Gate 0x10, Bridge 0x20, BridgeStartOrEndPoint 0x40.
- Area fields per node: `areaWallsBlock`, `areaWallsAndGatesBlock`, `areaWithoutBuildings`, `areaBridgesOnly`.
- `occupantsAtNode`.

`AIGridGraph.cs`.

- `FloodFillType { IgnoreBuildings, WallsBlock, WallsAndGatesBlock, BridgesOnly }`.
- `RescanNodesPathableFlags` (lines 343-355) sets the wall and gate flags.
- `FloodFillJob` (lines 952-978). WallsBlock treats unpathable nodes and walls as blocked. WallsAndGatesBlock also blocks gates.
- `GetAreaForNode(node, type)` (line 889). An area id of -1 means blocked.
- `IsFloodFillProcessing(type)`. The fills run asynchronously in LateUpdate after any change, so an answer read right after placing a wall may be stale.

`FloodFillGraphForVillagers.cs`.

- A 4-way fill. A diagonal step is allowed only when an adjacent orthogonal neighbour was reached. So a diagonal wall line seals.

### Who walks through what

`AICrateNavMeshAgent.pathCheckAreaType`, per unit kind.

- Villagers: `WallsBlock`, the default (`AICrateNavMeshAgent.cs:58`). Gates are open to them.
- Raiders: `WallsAndGatesBlock` (`Raider.cs:388`).
- Battering rams (`BatteringRam.cs:316`) and catapults (`Catapult.cs:256`): `WallsAndGatesBlock`.
- Land animals, meaning wolves, bears, boars, deer: `WallsAndGatesBlock` (`LandAnimal.cs:359`).
- Livestock switches between types (`LivestockAnimal.cs:402, 711, 716`).
- Foxes and groundhogs: `WallsBlock`. Gates do not stop them.

Path queries.

- Raiders (`Raider.cs:917-921`, `BatteringRam.cs:517`, `Catapult.cs:459`, `CombatManager.cs:1932`): `treatOccupiedNodesAsPathableByDefault = true`, `treatGatesAsBlockingInternally = true`, `defensesWithinRadiusPenaltyMultiplier = persona.defensesWithinRadiusPenaltyMultiplier`. They path through what blocks them, at a cost, and break it on the way.
- The cost per obstacle is `RaiderPersona.pathPenaltiesByTagDict` (`RaiderPersona.cs:42, 95`), a prefab list per raider kind, with a default for tags not listed.
- `AIPathfinder.cs:40-46` holds debug penalties only: Gate 80, GateStone 250, WallStone 500, Wall 200. They show the intended order: a wooden gate is cheapest to break, stone wall dearest.
- Wolves, bears, boars and foxes do not path through occupied nodes. A full wall stops them.
- `AIPathfinder.GetDebugPathQuery` (lines 377-412) lists the three shapes: Raider, AggressiveAnimal, Villager.

### What the game tells the player

- Nothing about enclosure. There is no "town is enclosed" state, string or check.
- The one path warning is for villagers. `AIPathfinder.OnWallsBlockAreaJobFinished` (line 672) calls each occupant's `OnWallsBlockPathExistsToTownCenter()` or `OnWallsBlockPathDoesNotExistToTownCenter()` (`Building.cs:7213-7218`). That feeds the warning `UIWidget_NoPath`, "Villagers may not be able to reach this building!". It fires when walls with no gate cut a building off.

### What a mod can read

Is the town enclosed.

- Take the town centre's node and a node on the playable map edge.
- Compare their `areaWallsAndGatesBlock` ids, through `AIGridGraph.GetAreaForNode(node, FloodFillType.WallsAndGatesBlock)`.
- Same id: there is an open way in that needs nothing broken. Different id: enclosed against raiders and land animals.
- `AIPathfinder.DoesGeneralPathExistToTown(area, type, ...)` (line 708) already compares an area id with the town centre's node. `GetPathAreaForObject(obj, type)` gives an object's area. `DoesPathExist(...)` is the general form.
- Wait for `IsFloodFillProcessing(type)` to be false.
- Water counts as blocked in the fill, so a wall that ends at the shore with a shore blocker seals.

Where the gap is.

- Walk `resourceManager.wallsRO`. For each cell take `GetActiveSubSegmentsCompassComponents()`.
- A wall cell with only one connection is a wall end. It is a gap unless the next cell in the laid direction (`initialActiveSubSegments`) holds a gate or the cell has `hasShoreBlocker`.
- `BuildManager.GetSegmentNeighbors(pos, list, "Wall")` gives the neighbours the game itself uses.
- A second method that needs no wall logic: flood from the town centre over `areaWallsAndGatesBlock` nodes and report where that area touches the outside area's nodes. The cells where inside meets outside with no wall between are the gap.
- Destroyed wall cells leave `BuildingRuins`, not a `Wall`, so a breach shows as a gap by either method. `RoadWallGateDestroyedEvent` says when one opens.

## Building damage, repair and destruction

This crosses the damage-model fork. Here is what applies to defenses.

### Health

`DamageableComponent.cs` (1109 lines), on every building as `Building.damageableComp`.

- `life`, `maxLife` (base plus item and tech modifiers), `baseMaxLife`, `lifePercentage`, `isAlive`.
- `lastDamagedBy`, `lastDamagedTimestamp`.
- `damageHistory`, a list of `DamageHistoryEntry`: time, amount, causer, type.
- `unitsTargetedByWithNoPenalty` and `unitsTargetedByOverCapacity`: who is targeting this thing right now. Useful for "under attack by N".
- C# events `onDamageTaken`, `onDeath`, `onLifeChanged`.
- `DamageableWidgetBlackboard`: `healthPct`, `showHealthbar` (life below max), `healthIsCritical` (30 percent or less).
- On screen: a bar over the object (`HealthBarUI`, `DamageableHUDUI`), hidden at full health and under fog. And in the info window: `UIBuildingInfoWindow_New.healthSlider` (line 118) and `healthValueText` as "life/maxLife" (lines 605, 1049), tooltip `BuildingInfo_HealthTooltip` "Health: {0:N0}/{1:N0}".

### When a building is hit

`Building.cs`.

- Awake (lines 2364-2381): `teamDef = villagerTeamDefinition`, `combatEntityType = CombatEntityType.Building`.
- `OnDamageTaken` (line 3266): combat damage calls `TryToCallForHelp` (line 4153), at most every `secondsBetweenCallsForHelp = 5f`. It raises `BuildingAttackedEvent(building, attacker, callForHelpDistance = 200f)`.
- Raiders steal from a building once its life is at or below `lifePercToBeStolenFrom = 0.75f` (`damagedEnoughToStealFrom`, line 1386).
- Combat never starts a fire. Fires come only from `CatastropheManager.StartFireAtBuilding` and from spreading.

### Repair

- `CheckWorkUnitCountForRepair()` puts work units into storage: `ceil((maxLife - life) / lifePerWorkUnitForRepair)`, with `CombatManager.lifePerWorkUnitForRepair = 5f` (`CombatManager.cs:161`).
- `CheckWorkAvailabilityForRepairs` (line 3786) puts the building in `WorkBucketIdentifier.BuildingToRepair` while units remain and reservers are fewer than `numRepairersAllowed` (default 1).
- Laborers do it. State text `VillagerState_RepairingBuilding` "Repairing a building".
- `CheckRepaired` (line 3736) heals as units are worked off.
- Not while on fire: `isRepairable = !onFire`.
- It is automatic. There is no button for combat damage.
- The player can speed it. `Building.PerformManualInteraction` (line 7537): with villagers selected, a right-click on a damaged building adds `Input_Default.extraWorkersForManualInteraction` repairers and sends them. The cursor becomes `uiAssetMap.cursorRepair`. No text. Crosses the orders fork.
- `BuildingInfo_ButtonRepairNow` and `hasRepairNow` belong to upkeep (structural integrity), a separate system.

### Destruction

- `OnCombatDeath` (line 4010): `DestructionReason.Combat`. The enum is Unknown, Fire, Combat, Upkeep.
- `BeginDestruction` leaves a `BuildingRuins`.
- OnDestroy (lines 3215-3225) raises `RoadWallGateDestroyedEvent` for wall, gate and road tags, and `BuildingDestroyedEvent` for everything else.
- Ruins panel text: `RuinsPanel_Destroyed` "Destroyed", and the reason: `BuildingDestruction_Combat`, `BuildingDestruction_Fire`, `BuildingDestruction_Upkeep`.
- `UIBlurb_RebuildAllButton` "Rebuild All Destroyed Buildings" sits on the destroyed-building blurb.

## Dogs

Small, but it is a defense of a kind.

- `Doghouse.cs`: `_guardRadius = 60f`, `circleRadius => guardRadius`, selection circle when selected, `maxDogCount = 1`, `defenders`, panel `PassiveLayout`.
- `DogWanderAtDefendableSearchEntry`: the dog wanders within the radius.
- `DogDefendTargetSearchEntry`: the dog idles at an `IP_Defend` point of a hunter or rat catcher (`maxReservers = 1`).
- `IDefendable`: Doghouse, VillagerOccupationHunter, VillagerOccupationRatCatcher. `IDefender`: Dog.
- Strings: `UIPetState_Doghouse` "Guarding Territory", `UIPetState_HunterProtection` "Guarding Hunter", `BuildersData_Description_Doghouse`.

## Interfaces, for the record

- `IGarrisonsSoldiers`: Barracks only. `UIGarrisonInfo.cs` reads it (barracks fork).
- `IRaiderDefendable`: RaiderCamp, RaiderEscortTarget, SalvagingResource, RelicExtractionResource (raids fork).
- Guard towers list guards as ordinary workers and residents.

## Events and blurbs

`EventManager` events, with payload fields.

- `BuildingAttackedEvent`: `Building building`, `GameObject attacker`, `float callForHelpDistance`.
- `BuildingDestroyedEvent`: `Building building`, `Building.DestructionReason deathReason`.
- `RoadWallGateBuiltEvent`: `Building building`.
- `RoadWallGateDestroyedEvent`: `Building building`, `DestructionReason deathReason`.
- `UberTownBellToggledEvent`: `bool isUberTownBellActive`.
- `VillageAttackAwarenessChangedEvent`: `bool isAttackAware`.
- `VillagerAcquiredTargetCallForHelp`: villager, instigator, call-for-help distance.
- `VillagerAttackedEvent`, `RaiderGroupSpawnedEvent`, `RaiderDestroyedEvent`, `PlayerFoundCombatTarget`: used here, owned by the raids fork.
- `ShelterConstructedEvent`, `ShelterListUpdatedEvent`: housing, not combat.

Not an `EventManager` event.

- The plain bell has no global event. It is the C# event `TownCenter.onGarrisoningToggled`, plus `resourceManager.townCenterIsGarrisoning` to poll. Only Shelter Inside has a global event.

Blurbs and log lines.

- `RaiderCombatBlurbContainer.CountEnemiesInCombat` (lines 257-299) counts raiders attacking walls or gates apart from those attacking other buildings. It drives `Blurb_Combat_WallAttacked_Raider_Entry`.
- Building destroyed blurb: `BlurbType_Building_Destroyed`, `Blurb_BuildingDestroyed_Title`, `_Title_C`, `_Desc01`, `_Desc01_C`.
- Event log: `Event_BuildingAttacked`, `Event_VillagerAttacked`, `Event_VillagerDeath_03A`, `Event_VillagerDeath_03B`.

## Strings

Term, then English text.

### Bell and garrison

- `BuildingTooltip_Bell`: Toggle Garrison Villagers
- `BuildingTooltip_UberBell`: Toggle Shelter Inside
- `BuildingTooltip_Eject`: Eject Garrisoned Villagers
- `ResidencePanel_GarrisonedVillager`: Garrisoned Villagers:
- `UITownCenter_GarrisonedVillagers`: Garrisoned
- `VillagerState_Garrisoning`: Garrisoning
- `VillagerState_Retreating`: Retreating
- `VillagerState_Guarding`: Guarding
- `VillagerState_GatheringArrows`: Gathering Arrows
- `VillagerState_RepairingBuilding`: Repairing a building
- `SoldierStance_Retreat`: Retreat to Garrison
- `Event_VillagerDeath_03A`: {0} was garrisoned at the time.
- `Event_VillagerDeath_03B`: {0} was not garrisoned at the time.
- `TutorialScreen_TownBell_Title`: Town Center Bell
- `TutorialScreen_TownBell_01`: More than just the heart of the town, the Town Center acts as a formidable defense on its own. When there is an attack, you can press the bell button to rally the villagers to garrison inside. While there is not room for all, those that are inside will fire arrows at nearby enemies. This can often be enough to take down lesser threats, such as wolves or a bear, but a Town Center cannot take on entire raids on its own. Alternatively, you can issue the Shelter Inside command to have the entire settlement also seek shelter during a raid, but this will put a pause to all activity while the bell is ringing.

### Towers and guards

- `BuildersData_DisplayName_TowerLookout`: Lookout Tower
- `BuildersData_DisplayName_TowerLookout_Tier2`: Watch Tower
- `BuildersData_DisplayName_TowerLookout_Tier3`: Battlement Tower
- `BuildersData_Description_TowerLookout`: The lookout tower defends the surrounding area against hostile threats. It must be manned by guards, who do extra damage when attacking from this high vantage point.
- `ProfessionsWindow_Guard` and `VillagerOccupation_Guard`: Guard
- `ExpenseManager_Type_GuardTraining`: Guard Training
- `Policy_DescriptionOverride_09`: Lookout towers can hold +{0} additional guard(s), but their upkeep is increased by {1}%.
- `Policy_DescriptionOverride_11`: Hunters and Guards can use crossbows... (full text in en.tsv)
- `TTE_BuildingAttackSpeedModify_MarksmanTraining`: +{0}% attack rate for Lookout Towers, new line, +{0}% attack rate for the Town Center
- `TTE_BuildingStatsModify_FowRange_Spotters`: +{0}% view distance for Lookout Towers, new line, +{0}% view distance for the Town Center
- `TechTree_DescriptionOverride_098`: Lookout Tower can upgrade to Watch Tower
- `TechTree_DescriptionOverride_114`: Watch Tower can upgrade to Battlement Tower
- `UITemple_Relic_DescriptionOverride_09`: Bows, Crossbows and Towers deal {0}% more damage.
- `LoadingTips/LT_011`: Guard towers can help protect work sites outside of town from animal attacks.
- `LoadingTips/LT_016`: Towers can be an effective defense against smaller early raids but soldiers are needed to take out more armored enemies.

### Missing gear alerts

- `UIWidget_MissingAmmo`: Missing ranged ammunition! Ranged combat may be impossible at this building until more ammunition is made available in your settlement!
- `UIWidget_MissingMeleeWeapon`: Missing melee weapon(s)! Close combat effectiveness will be reduced until more melee weapons are made available in your settlement.
- `UIWidget_MissingRangedWeapon`: Missing ranged weapon(s)! Ranged combat may be impossible at this building until more ranged weapons are made available in your settlement!
- `UIWidget_NoFunds_DefensiveBuilding`: This building has periodic expenses that could not be paid! Unpaid soldiers may eventually abandon their post, or desert the village altogether!
- `UIWidget_VillagerStatus_NoAmmo`: Villager has no ammo for their ranged weapon! Ranged attacks will be impossible until more is collected!
- `UIWidget_VillagerStatus_NoArmor`: Villager has no armor! Incoming damage will not be reduced at all!

Each of the first three has a line break after the first sentence in the game's text.

### Walls and gates

- `BuildersData_DisplayName_WallPalisade`: Palisade Wall
- `BuildersData_DisplayName_WallFortified`: Fortified Wall
- `BuildersData_DisplayName_WallPalisadeGate`: Palisade Gate
- `BuildersData_DisplayName_WallPalisadeGateWide`: Wide Palisade Gate
- `BuildersData_DisplayName_WallFortifiedGate`: Fortified Gate
- `BuildersData_DisplayName_WallFortifiedGateWide`: Wide Fortified Gate
- `BuildersData_DisplayName_WallFenceGate`: Fence Gate
- `BuildersData_DisplayName_WallHedgeGate`: Hedge Fence Gate
- `BuildersData_DisplayName_WallIronGate`: Wrought Iron Fence Gate
- `BuildersData_Description_WallPalisade`: Palisade walls obstruct the approach of enemies, making it difficult for raiders to enter your village and giving defenders time to react. Costs are per 5m length of wall.
- `BuildersData_Description_WallFortified`: Fortified walls obstruct the approach of enemies, making it difficult for raiders to enter your village and giving defenders time to react. They are stonger than any other wall type. Costs are per 5m length of wall. (The misspelling "stonger" is the game's.)
- `BuildersData_Description_WallPalisadeGate`: The palisade gate allows friendly forces to enter and exit the village freely but closes to keep out enemies.
- `TTE_BuildingStatsModify_MaxLife_FortificationEngineering`: +{0}% health for Barracks, new line, +{0}% health for Lookout Towers, new line, +{0}% health for Walls and Gates
- `TTE_BuildingStatsModify_MaxLife_MortarReinforcedPalisades`: +{0}% health for Palisade Walls and Gates
- `TechTree_DescriptionOverride_106`: Unlock Fortified Gate, Unlock Fortified Wall, Palisade Gates and Walls can upgrade to Fortified
- `Hotkey_ToggleWallsMode`: Toggle Walls Mode
- `ToolbarBottomRight_Walls`: Manage Walls
- `SelectionMode_Towers`: Towers
- `SelectionMode_Walls`: Walls
- `InvalidPlacement_Overlap_Walls`: Obstructed By Wall
- `InvalidPlacement_Overlap_Gates`: Obstructed By Gate
- `InvalidPlacement_Walls_Required`: Must Be Placed On A Wall
- `InvalidPlacement_Gates_Required`: Must Be Placed On A Gate
- `UIWidget_NoPath`: Villagers may not be able to reach this building!

### Health, damage and destruction

- `BuildingInfo_HealthTooltip`: Health: {0:N0}/{1:N0}
- `BuildingDestruction_Combat`: Building destroyed during combat.
- `BuildingDestruction_Fire`: Building destroyed by a recent fire.
- `BuildingDestruction_Upkeep`: Building destroyed due to neglect.
- `RuinsPanel_Destroyed`: Destroyed
- `UIBlurb_RebuildAllButton`: Rebuild All Destroyed Buildings
- `BlurbType_Building_Destroyed`: Building Destroyed
- `Blurb_BuildingDestroyed_Title`: Building Destroyed!
- `Blurb_BuildingDestroyed_Title_C`: {0:N0} Buildings Destroyed!
- `Blurb_BuildingDestroyed_Desc01`: A building has been destroyed and reduced to ruin! Select the ruins to rebuild them for a portion of the original building's cost.
- `Blurb_BuildingDestroyed_Desc01_C`: {0:N0} structures in your settlement have been destroyed and reduced to ruin. Select the ruins to rebuild them for a portion of the original building's cost.

### Attack notices

- `Blurb_Combat_WallAttacked_Raider_Entry`: 1 raider is attempting to breach the walls!
- `Blurb_Combat_WallAttacked_Raider_Entry_C`: {0:N0} raiders are attempting to breach the walls!
- `Event_BuildingAttacked`: A building is under attack!
- `Event_VillagerAttacked`: A villager is under attack!
- `UITopBar_AttackAlertDescription`: Your village is under attack
- `UITopBar_EarlyAttackAlertDescription`: Raiders are approaching
- `UITopBar_ExcavationAttackAlertDescription`: Your relic excavation site is under attack
- `Blurb_RaidFinished_Desc01`: the raid summary (raids fork)

### Dogs

- `BuildersData_DisplayName_Doghouse`: Doghouse
- `BuildersData_Description_Doghouse`: A shelter for dogs. Dogs living in a Doghouse wander the nearby area to scare away pests.
- `UIPetState_Doghouse`: Guarding Territory
- `UIPetState_HunterProtection`: Guarding Hunter

### Strings the game does not have

The mod would need its own words for these, since no game string exists.

- Bell on, bell off, as a state.
- Town enclosed, or not enclosed.
- Gap in the wall here.
- Gate open, gate closed.
- The height damage bonus at a cell.
- Send selected villagers to garrison, or to repair, as an action name.

## To check live

The bell.

- Where `UITownCenterGarrison` and `UITownCenterEject` sit in the town overview, and what the mod's reader says on them now. The tooltip terms are prefab-set, so confirm they are the three `BuildingTooltip_*` terms.
- Which toggle is visible in each state: bell off, plain bell on, Shelter Inside on. `UpdateToggles` hides one while the other is active.
- Whether `isUberTownBellActive` can be left true after the plain bell is toggled off, and what the panel then shows.
- Press the panel toggles from the mod through `CEToggle.OnPointerClick` and confirm the bell rings, the sound plays and villagers move.
- The bell's sound: that it repeats every 2 seconds, and how loud it is against speech.
- Confirm no blurb or log line accompanies the bell.
- Confirm the bell stays on after a raid ends.
- Whether the map icons over the town centre can be reached at all outside an attack.

Who obeys.

- Whether soldiers obey either bell.
- What livestock does under Shelter Inside.
- Whether a tower with a bowless guard inside ever fires.
- What a hand-sent villager does in the town centre when the bell was never rung.

Numbers held in prefabs.

- Town centre: garrison capacity (`maxTemporaryResidents`) and attack range per tier.
- Towers: range (`combatComp.attackRange`), guard slots and `baseMaxLife` per tier.
- Walls and gates: `baseMaxLife` per kind, and which kinds pass the 350 threshold.
- The real `RaiderPersona.pathPenaltiesByTag` values per raider kind.
- The shape of `projectileDamageBonusByHeight`.

Walls and enclosure.

- A reliable map-edge node to compare area ids against, and whether raiders' spawn points serve better.
- How long the flood fill takes after a wall is placed or destroyed.
- Whether fences and hedges count as walls in the pathing grid (`BuildingBlockedInternally`), and whether fence gates count as `Gate`.
- Shore blockers: that a wall ending at water reads as sealed in `areaWallsAndGatesBlock`.
- That a diagonal wall line reads as sealed.
- That a gate's `open` and `closed` objects can be read, and that it closes for raiders only.
- That a breached wall cell shows as a gap by the area comparison at once.

Panels.

- Whether the health slider and value appear in the wall and gate panels (`GateLayout`).
- What the tower's panel shows for guards: workers, residents, or both.
- How a building reaches its `UIWidgetParent` and widget instance, if the map icons are ever wanted.
