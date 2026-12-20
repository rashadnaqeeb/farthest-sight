# Unit control: selection and orders

Research for phase 6, from the decompiled game (v1.1.2a Mono). Code reading only; nothing here was run. File names are in `decompiled/Assembly-CSharp`.

## The short version

- There is one selection set: `inputManager.selectedObjs`, an `ObservableHashSet<ISelectable>`. Only villagers are in it. Any villager can be selected and ordered, not only soldiers.
- `combatManager.soldierControls` (`SoldierControls`) is a view over that set: the soldiers in it, the companies picked, the nine control groups, stances, retreat.
- Selection is plain public API: `inputManager.SelectSelectable`, `DeselectSelectable`, `DeselectAllSelectedObjects`. No mouse needed.
- Select all, by type, control groups and stances are signals the game's own hotkeys push. The mod can push the same signals.
- A move order reads the mouse ray for a ground point. The mod's `GamePointer` already stands in for that ray, so a right-click release signal on the cursor's cell gives a move order.
- An attack order finds its target with a thin sphere cast down the mouse ray (0.05 m). A ray aimed at a cell's middle will usually miss a unit. Attacking a named target needs a direct call: `CommandUtility.CommandSelectedUnitsToAttack`.
- There is no stop, no patrol, no guard order and no waypoint queue. The orders are: move, attack-move, attack target, stance (offensive, defensive, hold), retreat to barracks, and the company flag.
- The game gives almost no feedback but pictures: a ring under each selected soldier coloured by stance, a pulse on the ground, a voice clip. Every confirmation must be the mod's own speech.

## The pieces

### The selection set

- `InputManager.selectedObjs` (`InputManager.cs:72`). Events on it: `onSetEmptied` (used by `SoldierControls.Init`, `SoldierControls.cs:87`). `InputManager.onSelectNew` and `onDeselectAll` are plain `Action`s.
- `InputManager.SelectSelectable(ISelectable)` (`InputManager.cs:1429`): adds it if `canBeSelected` and not already in, calls `OnSelected()`.
- `InputManager.DeselectSelectable(ISelectable)` (`:1439`), `DeselectAllSelectedObjects()` (`:1448`).
- `ISelectable` is implemented by `Villager` (and by `PlayerUnit`, spawned only by `StartMode.Explore` in `InitialSetupManager` and by a cheat). Raiders are not `ISelectable`; `Input_SelectRaider` checks for it and the check never passes.
- `resourceManager.allSelectablesRO` is every selectable in the settlement (the villagers). Box selection walks it.
- `Villager.canBeSelected` follows `canBeSelectedFlags` (`Villager.cs:1208`). A villager cannot be selected while any flag is set: `Bedridden`, `Vomiting`, `Wounded`, `Deserter`, `Disabled`, `Infant`, `DrunkenFall`, `Death` (`CanBeSelectedFlags.cs`). When the flag comes on, the villager drops out of `selectedObjs` on its own.
- `Villager.OnSelected()` (`Villager.cs:4482`): for a soldier, adds to `soldierControls.selectedSoldiers` and sets the ring's material by stance. `OnDeselected()` takes it out.
- `inputManager.selectedObject` (a `GameObject`) is a different thing: the one object whose info window is open. A box selection does not set it.

### SoldierControls

`combatManager.soldierControls`, `SoldierControls.cs`.

- `selectedSoldiers` (`:43`): `List<VillagerOccupationSoldier>`, kept in step by the villagers' `OnSelected` and `OnDeselected`.
- `haveSoldiersSelected` (`:60`). `GetSelectedSoldierCount()` (`:139`).
- `selectedMilitaryCompanies` (`:37`): companies picked through a company button. Cleared when the selection empties and by box selection.
- `controlGroups` (`:47`): nine `ControlGroup`s, each a `List<ISelectable> members`. Saved with the game (`CombatManager.cs:772`, loaded at `:1042`).
- `archerType` (`:45`): the `SoldierTypeData` whose `typeName` is "Archer". Ranged means this type only.
- `SelectAll()` (`:334`), `SelectRanged()` (`:288`), `SelectInfantry()` (`:304`), `SelectCavalry()` (`:321`): each clears the selection, then selects from `resourceManager.villagersRO`. Infantry is every soldier that is not the archer type and not mounted. Cavalry is `soldierTypeData.usesMounts`.
- `SelectAllOfType(SoldierTypeData)` (`:233`): every soldier of one type on the map.
- `SelectMilitaryCompany(MilitaryCompany)` (`:468`): selects every soldier in the company's divisions. With Shift held (read straight from `Input.GetKey`, left or right) it adds to the selection. A second call on the only selected company moves the camera to its banner holder.
- `DeselectMilitaryCompany` (`:520`) deselects everything.
- `SetControlGroup(int)` (`:408`), `SelectControlGroup(int)` (`:426`), `AddToControlGroup` (`:399`), `RemoveFromAnyControlGroup` (`:131`).
- `SelectStance(SoldierStance)` (`:157`), `GetProminentStance()` (`:204`), `CommandSelectedSoldiersToRetreat()` (`:189`), `HaveSelectedSoldierWithGarrisonBuilding()` (`:145`).
- `UpdateSelectionFlags(out infantry, out ranged, out cavalry)` (`:349`): whether the town has any of each, from `villagerManager.infantrySoldiers`, `rangedSoldiers`, `cavalrySoldiers`.
- `CustomUpdate()` (`:357`) raises `SoldiersSelectedChangedEvent` when the count crosses zero, and spins the rings.

### The input states

Signals go to the top state first and fall through to its parent while `handled` is false (`State.ProcessSignal`, `StackState.PushGlobalSignal`). `Input_Default` is the root, so its combat handlers answer under most other states.

- `Input_Default`: clicks, right-click orders, every combat signal.
- `Input_SelectVillager`: pushed by a single click on a villager. Opens that villager's window. Does not handle the right mouse button, so orders still reach `Input_Default`.
- `Input_SelectUnits` (extends `Input_SelectArea`): the drag box.
- `Input_FormationDrag`: Ctrl with a right drag, for facing, width and spacing.
- `Input_ExploreMode`: the game's "command mode". It places one flag at a clicked point for whatever `ICommand` it holds: `ExploreCommand` (explore flag, already followed by the mod's `ExploreMode`) or `CombatMoveCommand` (combat flag or rally flag).
- `Input_SelectGameObject`: a building or flag window is open. It handles `Mouse1ReleasedSignal` itself (`CancelSelect`, marks it handled and exits when the pointer is not over UI). So a right-click release while a building's window is open closes that window and gives no order. Close windows first, or call directly.
- `Input_SelectRaider`: pushed by a click on a raider or from a raid blurb. Opens the raider's window. Not unit control.
- `Input_MoveFormation`, `FormationAnchor`, `FormationGrid`, `UIFormationWindow`: an old test system ("Use this to test formations."). Only `CheatManager` reaches it. Ignore.

### Dead or unused code in this area

- `SoldierRallySignal`: declared, never pushed, never handled.
- `MoveCommand`, `Command`, `CommandReceiver`, `CommandStatus`, `IReceivesCommands`: a command queue that only `PlayerUnit` owns. Villagers are not ordered through it. There is no order queue to read.
- `WaypointFlagResource`: `EnableMoveMode` logs "unimplemented".
- `SoldierSelectionType.Siege`: logs an error if ever used.
- `hotkeys.formationEditing`: defined, never read. Formation drag reads `KeyCode.LeftControl` directly.
- `SelectAllOfType` is the only "select all of this kind" besides the three classes.

## The hotkeys

All in `HotkeyManager.Hotkeys` (`HotkeyManager/Hotkeys.cs:140`), read in `InputManager.Update` (`InputManager.cs:482` to `:585`). Default keys live in the prefab, not in code; the player's changes are in PlayerPrefs. Names are the `Hotkey_` terms.

- `toggleSoldierManagementMenu`: "Toggle Military Companies Menu". Pushes `ToggleSoldierMenuSignal`, which calls `uiManager.windowManager.ToggleSoldierManagementMenu()`. The mod already has this window on F8.
- `offensiveStance`: "Offensive Stance". Pushes `SetSelectedSoldierStanceSignal(SoldierStance.Offensive)`.
- `defensiveStance`: "Defensive Stance". Pushes `SetSelectedSoldierStanceSignal(SoldierStance.Defensive)`.
- `holdStance`: "Hold Position". Pushes `SetSelectedSoldierStanceSignal(SoldierStance.Hold)`.
- `rallyStance`: "Rally Stance". Calls `InputManager.ToggleCommandMode(new CombatMoveCommand(null))`, which pushes `ToggleCommandModeSignal` and so enters `Input_ExploreMode`. See "Rally" below: from the code this flag looks half-built.
- `selectInfantryUnits`: "Select Infantry Units". Pushes `SelectAllInfantrySignal`.
- `selectRangedUnits`: "Select Archer Units". Pushes `SelectAllRangedSignal`.
- `selectCavalryUnits`: "Select Cavalry Units". Pushes `SelectAllCavalrySignal`.
- `selectAllUnits`: "Select All Military Units". Pushes `SelectAllMilitaryUnitsSignal`.
- `controlGroup1` to `controlGroup9`: "Control Group 1" to "Control Group 9". Push `ControlGroupSignal(0)` to `(8)`.
- `setControlGroup1` to `setControlGroup9`: "Set Control Group 1" to "Set Control Group 9". Push `SetControlGroupSignal(0)` to `(8)`.
- `toggleUnitWidgets`: "Toggle Unit Widgets". Pushes `ToggleUnitWidgetsSignal`, which calls `UIWidget.ToggleUnitWidgets()` (the icons over units). Visual only.
- `selectTownCenter`: "Center Camera on Village". Pushes `FocusNextTarget("TownCenter")`. `UIObjectSelection.FindNextTarget(tag)` (`UIObjectSelection.cs:828`) cycles the camera through objects with a tag. It is used for the town centre and supply wagon only. There is no "next idle soldier" key.
- `followVillager`: "Follow Villager". Read in `Input_SelectVillager.OnUpdate`. Camera only.
- `attackMove` (cannot be rebound): held while right-clicking. Read as `Input.GetKey(hotkeys.attackMove.key)` in `Input_Default.ProcessMouseOverCommand` (`Input_Default.cs:767`). The key only; no modifier check. Shown to the player as "Attack Move:" in the on-screen control hints.
- `formationEditing` (cannot be rebound): never read. The real check is `Input.GetKey(KeyCode.LeftControl)` (`InputManager.cs:221`).

The devlog says the game's F6 to F9 select soldiers and that the mod's window keys took them. So the four select keys have no key under the mod now. The stance, rally and control group defaults are not known from code.

`HotkeyManager.GetKeyComboDown` (`HotkeyManager.cs:166`) needs the exact modifiers: a combo with no modifier does not fire while any modifier is down.

## Each player action

For each: what a real click or key does, what it reads from the mouse, and what the mod can do.

### Select one unit

- Path: left press and release on a villager. `Input_Default.OnLMBPressed` (`Input_Default.cs:556`) stores `inputManager.GetVillagerUnderMouse()`; `OnLMBReleased` (`:648`) checks the same villager is still under the mouse and emits `SelectVillagerSignal(villager, false, false)`. That pushes `Input_SelectVillager`, whose `OnEnter` calls `selectableComponent.Select()` (opens the villager window), `DeselectAllSelectedObjects()`, `SelectSelectable(villager)`, and raises `VillagerSelectedMaleEvent` or `VillagerSelectedFemaleEvent`.
- Reads from the mouse: `GetVillagerUnderMouse` (`InputManager.cs:921`), a raycast along `MiscUtilities.ScreenPointToRay(Input.mousePosition)` against the Villagers layer, tag "Player". Also `gameManager.pointerIsOverUI` and `pointerIsOverDynamicDisplayQuad` must be false.
- Mod: `inputManager.SelectVillager(villager, focus, follow)` (`InputManager.cs:731`) pushes the same signal. The mod already selects villagers this way on Enter. That is the game's own path, not a bypass.
- Feedback: the villager's voice clip (`AudioManager.OnVillagerSelectedMale` / `Female`), the ring, the villager window.
- Refusal: a villager with any `canBeSelectedFlags` is skipped silently.

### Add to or take from the selection

- Path: in `OnLMBReleased`, Shift with a click on a villager calls `inputManager.SelectSelectable(villager)`; Ctrl calls `inputManager.DeselectSelectable(villager)`. Left Shift and left Ctrl only (`Input.GetKey(KeyCode.LeftShift)`, `KeyCode.LeftControl`). No window opens.
- Mod: call `SelectSelectable` and `DeselectSelectable` directly. They are the whole of what the click does. Needs a comment as a direct call, or hold the modifier through the host's input patch and push the mouse signals with the ray on the unit (unreliable, see attack).
- Feedback: the ring only.

### Deselect everything

- Path: a left click release on anything that is not a villager runs `Input_Default.ClearSelectedUnits()` (`:718`). So does a plain click on a different villager. Escape does not deselect a box selection: in `Input_Default` it closes a menu or opens the options menu.
- Mod: `inputManager.DeselectAllSelectedObjects()`.
- Warning for the mod: every left click the mod pushes while `Input_Default` is on top (it pushes `Mouse0PressedSignal` and `Mouse0ReleasedSignal` for some tools) clears the unit selection as a side effect when the ray is not on a villager.

### Box select

- Path: a left drag of 10 pixels held for more than 3 frames, not started over UI (`InputManager.cs:230`), pushes `StartSelectDragSignal(startScreenPos)`. `Input_Default.StartSelect` pushes `Input_SelectUnits`. Its `OnEnter` clears the selection. Each frame `HandleConsideredObjectsInRect` (`Input_SelectUnits.cs:66`) marks what is inside. On left release `OnAreaSelected` selects them and emits `AreaSelectedSignal`. Right release or Escape cancels.
- The rule (`PerformPriorityCheck`, `:102`): if the box holds any soldier, only soldiers are taken. If it holds none, every villager in it is taken. With left Shift held, everything in the box is taken, soldiers or not. Shift does not add to the old selection: the box always replaces.
- Reads from the mouse: screen positions only. `MiscUtilities.GetViewportBounds(start, end)` then `camera.WorldToViewportPoint(unit position)` for each selectable. The start is kept as a world point and reprojected each frame. Nothing goes through the mouse ray, so `GamePointer` does not cover it. The mod's box tools patch `GetHighlightRect_WorldSpace`, which this state does not use.
- Mod: do it directly. For the cells of the mod's box: `inputManager.DeselectAllSelectedObjects()`, `soldierControls.ClearSelectedMilitaryCompanies()`, then `SelectSelectable` for each villager standing in the rectangle, with the soldiers-only rule applied by the mod. A patch on `Input_SelectUnits.IsWithinSelectionBounds` would let the game's own state run, but it still needs a real drag to start it.
- Feedback: a yellowish "considered" ring while dragging (`unitConsideredMaterial`), then the selected rings. No sound. No count anywhere.

### Select all, or all of a class

- Path: the hotkeys above push `SelectAllMilitaryUnitsSignal`, `SelectAllInfantrySignal`, `SelectAllRangedSignal`, `SelectAllCavalrySignal`. `Input_Default` handles them (`:342` to `:360`) by calling `soldierControls.SelectAll()` and the rest. The same four are buttons on the bottom right bar (`UIBottomRightBar.ClickAll`, `ClickInfantry`, `ClickRanged`, `ClickCavalry`, `:496` to `:514`).
- Note: the handlers do not set `signal.handled`. Harmless at the root.
- Reads from the mouse: nothing.
- Mod: push the signals through the input state machine (as the mod already does for other game keys), or press the bar's buttons. Buttons are greyed when the town has none of that class (`UIBottomRightBar.Update`, `:554`).
- Feedback: rings only. No sound, no count.

### Select all of one type (the second click)

- Path: with one soldier selected through a click (`Input_SelectVillager` on top), a second left click release on the same soldier calls `soldierControls.SelectAllOfType(soldier.soldierTypeData)` (`Input_SelectVillager.cs:161`). This is the game's "double click": every soldier of that exact type on the whole map, not only on screen. No timing window.
- Mod: call `SelectAllOfType(type)` directly.

### Select a company

- Path: the company buttons on the bottom middle bar (`UIMilitaryCompanyButton.OnToggleClicked`, `UIMilitaryCompanyButton.cs:197`) call `soldierControls.SelectMilitaryCompany(company)`. Shift adds a company. A second click within 0.6 s selects it again, and `SelectMilitaryCompany` then moves the camera to the banner holder (`militaryCompany.bannerHolder`). Turning the toggle off waits 0.6 s and then calls `DeselectMilitaryCompany`, which deselects everything.
- `UIBottomMiddleBar.UpdateSelection` (`:246`) keeps each button's toggle in step with `soldierControls.GetSelectedMilitaryCompanies()`.
- Hovering a button shows a panel with the company's unit counts: total, infantry, archers, cavalry (`UpdateUnitCounts`, `:140`), from `militaryCompany.rangedCount`, `infantryCount`, `cavalryCount`. The button shows the banner image and a class icon from `militaryCompany.primaryType`.
- Also: a combat flag's window has "Select Units" (`UIExploreFlagWindow.SelectAllUnits`, `:259`), which selects the flag's company, adding to the selection when Ctrl is held.
- Mod: press the toggle (the game's control), or call `SelectMilitaryCompany` directly. The devlog already notes the bar turns off buttons that do not fit and scrolls (`scrollLeftButton`, `scrollRightButton`, `startScrollIndex`).
- Shown only as pictures: which company a button is (its banner), and its class icon.

### Control groups

- Set: `SetControlGroupSignal(n)` runs `soldierControls.SetControlGroup(n)` (`SoldierControls.cs:408`). It clears the group, then for each selected soldier adds the whole of `selectedObjs`. So the group holds the entire selection, non-soldiers included, and holds it once per soldier selected (duplicates). A selection with no soldier leaves the group empty. `SelectSelectable` ignores repeats, so the duplicates do no harm on recall, but `members.Count` is not a head count.
- Recall: `ControlGroupSignal(n)` runs `SelectControlGroup(n)` (`:426`): drops dead members, deselects all, selects the members. Pressing the same group again within `combatManager.controlGroupDoubleKeypressPeriodInSeconds` (1.5 s) moves the camera to the group's centre instead (`CenterCameraOnControlGroup`).
- A soldier who changes profession or dies leaves every group (`RemoveFromAnyControlGroup`).
- Reads from the mouse: nothing.
- Mod: push the two signals. Read a group's people from `soldierControls.controlGroups[n].members` (distinct them).
- Feedback: none at all on set. Rings on recall. An empty group recalled just deselects everything.

### Move

- Path: right button release with something selected. `Input_Default.OnRMBReleased` (`:736`) requires the pointer not over UI, closes the most recent menu (`uiManager.windowManager.CloseMostRecentMenu()`), then `ProcessMouseOverCommand` (`:756`). That refreshes the enemy under the mouse; if there is none, it tries a non-combat interaction with the object under the mouse (`ProcessNonEnemyMouseOver`); if that does nothing, it calls `CommandUtility.GroupMoveSelectedUnits(priority, selectedObjs, count, PathfindingManager.GetAllPathableAreas(), attackMove, manuallyCommandedMove: true)`.
- `GroupMoveSelectedUnits` (`CommandUtility.cs:19`) reads the ground point with `terrainManager.GetTerrainWorldPointUnderCursor(out point, includeBridges: true)`, which is `MiscUtilities.ScreenPointToRay(Input.mousePosition)` against the terrain (`Terrain2Manager.cs:1241`). It snaps to the walkable mesh, searching back toward the first unit (`GetClosestNavMeshSampledPointFromDestToStart`, 30 m then 10 m steps). Then `Formation.AssignFormation(selectables)`, `SetFormationDestination(point)`, `MoveFormationToDestination(priority, true, attackMove)`.
- Each unit gets `CommandUtility.MoveSelectableUnit` (`:51`): a `Task` of type `WorkTaskType.CombatCommand` with a `PathToSinglePointSubTask`, priority `Input_Default.playerInputTaskPriority` (1000), queued with `taskReceiverComponent.EnqueueManuallyCommandedTask`. It calls `formationEntry.OnCommandedToMove(destination, attackMove)`, which for a soldier stores `commandedToPoint` (`VillagerOccupationSoldier.SetCommandedToPoint`, `:151`).
- A right drag of 10 pixels starts a camera drag instead (`StartCameraDragSignal`), but the order on release still happens in `Input_Default` only if no drag state ate the release.
- What the unit does after: a soldier stays at the point for good (`timeToIdleOnArrival` is -1) and comes back to it after a fight (`GoToLastCommandedToPointSearchEntry`, priority -3, above the company flag at -4). A hunter or guard waits 20 s and goes back to work; any other villager 10 s (`HandleTimeToIdleForManualPath`, `:312`).
- Reads from the mouse: the ray, and `pointerIsOverUI`.
- Mod: aim `GamePointer` at the cell and push `Mouse1ReleasedSignal`, as placement pushes its clicks. Or call `CommandUtility.GroupMoveSelectedUnits` directly: it still reads the ground point from the ray, so the pointer must be aimed either way. Mind the side effects of the signal: it closes the most recent menu, and if a building or resource sits on the cell and the selection holds ordinary villagers, they are sent to work on it instead of moving (see "Right-click on things").
- Feedback: a ring pulses on the ground at the point, and with more than one unit a preview ring per unit shows the formation (`VisualIndicator.Pulsate(point, formation, attackMove)`). One villager's acknowledgement voice clip, at most once per 3.33 s (`AudioManager.OnVillagerCommandedToMove`, `AudioManager.cs:331`). `VillagerCommandedToMoveEvent` fires once per unit.
- Refusal: silent. If the ray hits no terrain, or no walkable point is found, nothing happens and nothing is shown. There is no "cannot reach" message. A point across a wall is still accepted if it is on the mesh; the unit paths as far as it can (`allowTeleportToDestinationOnPartial = false`).

### Attack-move

- Path: the same right click with the `attackMove` key held. Priority drops to `playerInputAttackMoveTaskPriority` (50), below the soldier's own attack search (`VillagerOccupation.sharedAIAttackGlobalPriority`, 100), so the unit breaks off to fight on the way. `SetCommandedToPoint(point, isAttackMove: true)` also switches the soldier to the Offensive stance and recolours its ring. The stance stays Offensive afterwards.
- While on an attack-move and not yet arrived, a soldier does not chase retreating targets (`IsTargetValidForChaseRetreatingTargetRules`, `VillagerOccupationSoldier.cs:926`).
- Mod: hold the attack-move key for the game through the host's `Input.GetKey` patch while pushing the release, or call `GroupMoveSelectedUnits(Input_Default.playerInputAttackMoveTaskPriority, ..., attackMove: true, manuallyCommandedMove: true)` with the pointer aimed.
- Feedback: the same pulse with a different material (`unitSelectedPreviewAttackMoveMaterial`). Colour only.

### Attack a target

- Path: right click with an enemy under the mouse. `InputManager.UpdateEnemyMouseOverObject` (`:191`) calls `GetEnemyObjectUnderMouse(teamsToIgnore, forceTransformSync)` (`:965`): a sphere cast of radius 0.05 m along the mouse ray, 500 m, against the Raiders, Units and Buildings layers. It takes the nearest `IDamageable` that is `ableToBeATarget`, is on explored ground, is not `CombatEntityType.Location`, and is not on an ignored team. Ignored teams: `Team.Player`, `Team.LivestockAnimal`, `Team.Dogs`, and `Team.PassiveAnimalToHunt` unless a hunter is in the selection.
- Then `CommandUtility.CommandSelectedUnitsToAttack(target, playerInputTaskPriority, selectedObjs)` (`CommandUtility.cs:343`). For each selected unit with a `CombatComponent` for which `IsValidAsTarget(target)` holds (the target's team is in the unit's `teamDef.enemyTeams`): `combatComp.SetTarget(target, CombatAction.Attack, TargetSourceIdentifier.PlayerCommand, null, targetIsInputSpecified: true)` and a `WorkTaskType.AttackTarget` task with an `AttackSubTask`, queued as a manual order.
- The cursor turns to the combat cursor when something is selected and an enemy is under the mouse (`OnUpdateCursor`, `Input_Default.cs:380`). That is the only "this can be attacked" sign.
- Reads from the mouse: the ray, as a 5 cm wide cast. A ray straight down a cell's middle hits only what stands on that exact spot.
- Mod: a direct call. `CommandUtility.CommandSelectedUnitsToAttack(IDamageable, Input_Default.playerInputTaskPriority, inputManager.selectedObjs)` is public and static and is all the click does after picking. The mod picks the target from its own cell or scanner entry (`gameObject.GetComponent<IDamageable>()`), and should apply the game's own picking rules above so it refuses what the game refuses. An alternative that keeps the game's path: aim the ray at the target's own position rather than the cell's middle, then push the release.
- Feedback: a marker pulses on the target (`unitTargetedInstance.Pulsate(target.transform)`). `audioManager.SoldierCharge(selectables)`: with 5 or more soldiers selected and none already attacking, a company charge shout; otherwise one acknowledgement clip.
- Refusal: silent. Units for which the target is not valid are skipped; the marker still pulses on the target even when no unit took the order.

### Attack a building or a raider camp

- The same path. `enemyClickMask` includes the Buildings layer, so a raider camp, a raider tower or any enemy `IDamageable` building is picked like a unit, if its team is an enemy of the selected units. What counts as attackable among raider buildings is the camps fork's ground.
- A direct call works the same way with the building's `IDamageable`.

### Right-click on things that are not enemies

`ProcessNonEnemyMouseOver` (`Input_Default.cs:773`) calls `IManuallyInteractable.PerformManualInteraction(selectedObjs, allowAborts: true)` on the object under the mouse (or under a hovered widget). This is how ordinary villagers are told to work on something. `CommandUtility.EligibleForNonCombatManualInteraction` (`:467`) shuts out soldiers, guards and children, so for a soldier selection these all fall through to a move.

- `TownCenter.PerformManualInteraction` (`TownCenter.cs:320`): eligible villagers garrison in the town centre (`TCGarrisonSubTask`, state Garrisoning) if it has room and they are not starving. Cursor: `cursorGarrison`.
- `Building`: repair. `BuildSiteResource`, `CropFieldBuildSite`: build. `TreeResource`, `StoneResource`, `ForageableResource`, `CarcassResourceBase`, `DroppedResource`, `SalvagingResource`, `StoneRuinsResource`, `RelicExtractionResource`: gather. `DeceasedVillagerResource`: bury. `LivestockAnimal`, `Pet`: fetch.
- `Villager.PerformManualInteraction` (`Villager.cs:4972`): a wounded villager waiting for an escort is carried by an eligible selected villager ("Escorting Wounded Villager").
- On success the object flashes (`VisualIndicator.HighlightFlashIndicator`).

This is outside combat proper, but it is the same right click, and it is how "garrison these villagers in the town centre" is done by hand. Soldiers cannot be garrisoned this way.

### Stance

- Path: hotkey, or the bottom right bar's three buttons. Both end in `soldierControls.SelectStance(stance)` (`SoldierControls.cs:157`), which sets `soldier.stance` on every selected soldier and recolours its ring. The hotkey goes through `SetSelectedSoldierStanceSignal`; the buttons call `SelectStance` directly (`UIBottomRightBar.ClickOffensiveStance` and the others, `:476`).
- What a stance does (`VillagerOccupationSoldier.OnStanceChanged`, `:696`), with the code defaults of `SoldierTypeData` and `CombatManager` (the assets may differ):
  - Offensive: search range is a random value between `soldierTypeData.offensiveStanceSearchRangeMin` and `Max` (both 45 m by default). Chases retreating targets up to 120 m or 30 s (`combatManager.generalTargetRetreatDistanceToIgnoreMin/Max`, `generalTargetRetreatTimeToIgnoreMin/Max`). Answers calls for help within 40 m (`offenseStanceIgnoreCallForHelpDist`).
  - Defensive (the default for a new soldier): `defensiveStanceSearchRangeMin/Max`, 20 m. Chases 60 m or 15 s (`defenseTargetRetreat...`). Calls for help within 20 m.
  - Hold: `holdStanceSearchRangeMin/Max`, 12 m. The chase limits are left as the last stance set them. `combatComp.stationary = true` at the soldier's current position. Cancels its `CombatCommand` tasks (so it stops walking to a point or flag). Then `HoldStanceSearchEntry` keeps it standing, state "Holding Position". Calls for help within 10 m.
  - The ranges are per soldier type and may differ in the assets.
- Other things that change stance: an attack-move sets Offensive. Retreat turns Hold into Defensive. A combat flag's "Return to Barracks" (remove) turns Hold into Defensive.
- Reads from the mouse: nothing.
- Mod: push `SetSelectedSoldierStanceSignal(stance)`, or press the bar's buttons. The buttons are on a canvas that is enabled only while soldiers are selected (`stancesCanvas`, `UIBottomRightBar.cs:170`) and are not interactable with none selected.
- Feedback: the ring's colour, and on the bar an overlay on the button of the stance most selected soldiers have (`GetProminentStance`). No sound, no text. With mixed stances only the majority shows.
- Read back: `soldier.stance` per soldier; `soldierControls.GetProminentStance()` for the group.

### Hold as "stop"

There is no stop order. Hold is the nearest thing: it cancels the walk and plants the soldier where it stands. `stationaryIdlePosition` is where it stood when Hold was set; a later move order while in Hold updates it (`Villager.OnCommandedToMove`), so a soldier in Hold can still be moved and holds at the new place.

### Retreat

- Path: the bar's Retreat button calls `soldierControls.CommandSelectedSoldiersToRetreat()` (`SoldierControls.cs:189`). For each selected soldier: destroy the company's combat flag if it has one, then `CommandUtility.CommandVillagerToRetreat(villager)` (`CommandUtility.cs:415`).
- `CommandVillagerToRetreat` needs the villager's `residence` to be a `CombatResidence` (its barracks) and a path to it. It clears `commandedToPoint`, turns Hold into Defensive, and queues an `IdleInsideStructureSubTask` (state Garrisoning) at priority 1000 that drops to -30 on arrival.
- The button is interactable only when a selected soldier's company has a `garrisonBuilding` (`HaveSelectedSoldierWithGarrisonBuilding`).
- Other ways in: a barracks window's "Retreat" (`UIBuildingInfoWindow_New.Retreat`, `:2101`, term `BuildingInfo_Retreat`), for every resident; a combat flag window's "Retreat To Barracks" (`UIExploreFlagWindow.OnRetreatToBarracksClicked`, `:170`), which also removes the flag.
- No hotkey.
- Mod: press the button. Destroying the flag is a side effect for the whole company, even when only some of its soldiers are selected.
- Feedback: none but the soldiers walking. `retreatActiveOverlay` exists on the bar but is only ever turned off.
- Refusal: silent, per soldier (no barracks, or no path).

### The company flag (the barracks flag)

- Path: a barracks window's "Flag Combat Area" button calls `UIBuildingInfoWindow_New.FlagCombatLocation()` (`:1716`): `inputManager.ToggleCommandMode(new CombatMoveCommand(company))`. That enters `Input_ExploreMode`. A left press on the map runs `TryIssueCommand` (`Input_ExploreMode.cs:104`): ground point under the cursor, snapped to the walkable mesh within 10 m, and `command.IssueCommand(point)` if the town can reach it (`aiPathfinder.DoesGeneralPathExistToTown(point, WallsBlock)`); otherwise it issues at the raw point with an alternative reachable point (which `CombatMoveCommand` ignores). The mode exits after one flag (`exitAfterPlacement` is true). Right release, Escape or the toggle again cancels.
- `CombatMoveCommand.IssueCommand` (`CombatMoveCommand.cs:21`) spawns `uiAssetMap.combatFlagPrefab`, sets `flag.commandGiver = company`, and calls `company.OnSuccessfulCombatMoveCommand(flag)` (`MilitaryCompany.cs:818`): the old flag is destroyed, `currentCombatFlagResource` is the new one, every soldier's `commandedToPoint` is cleared and `OnCommandFlagMoved(flag)` queues an "idle at flag" task (states "Meeting at point", then "Guarding").
- Soldiers stand in a block around the flag (`CombatFlagResource.GetFormationPosition`, 4 m spacing). When the company mixes formation groups, the block is turned along the line from the flag back to where the soldiers stood when it was first worked out (`originCenterToUseForFormationDirection`); a company of one group is not turned. The soldiers are given no facing at the flag.
- The flag is a `CombatFlagResource` (a `Resource` with a `SelectableComponent`, tag "CombatFlag", selectable through fog). Clicking it opens `UIExploreFlagWindow` (window type `Type_CombatFlag`), the same window class the mod's `ExploreFlagScreen` reads. For a combat flag it shows: title "Combat Flag", description "A meeting point for soldiers.", "Retreat To Barracks", "Move Flag", "Clear All Flags", "Select Units", and "Disband Company" in place of the remove buttons when the flag cannot be removed (a company with no barracks: `isRemoveEnabled` is false).
- "Move Flag" (`CombatFlagResource.EnableMoveMode`, `:121`) enters the same command mode for the same company.
- "Clear All Flags" destroys every combat flag except those of abandoned companies.
- A barracks window's jump button moves the camera to the flag (`JumpToTarget`, `:2090`).
- Reads from the mouse: the ground ray on a `Mouse0PressedSignal`, and `pointerIsOverUI`.
- Mod: this is exactly the explore flag flow, which `ExploreMode` already follows over `Input_ExploreMode`. Aim the pointer, push the left press. The mode needs to know which command it holds (`Input_ExploreMode.command`, private) to say the right words.
- Feedback: the flag appears with the company's banner. No sound, no text.
- Refusal: `TryIssueCommand` returns false only when no town position exists; otherwise a flag is always placed, even where the town cannot reach. Unlike the explore flag, nothing tells the player the spot is unreachable.
- Warning from the game's own tutorial: soldiers stay at the flag even when hungry and can starve there.

### Rally (the "Rally Stance" key)

- Path: `rallyStance` enters the command mode with `new CombatMoveCommand(null)`. On a click, `IssueCommand` spawns `uiAssetMap.rallyFlagPrefab` and, having no giver, calls `flag.SetReceivers(selected soldiers)`. With no soldiers selected the flag is destroyed at once.
- What the code does with it: `SetReceivers` calls `Villager.SetCommandGiver(flag)` on each soldier. That only cancels a soldier's "idle inside the barracks" task (`IdleInsideStructureSubTask.OnReceiverCommandGiverSet`). Nothing then sends the soldier to the flag: the search that walks soldiers to a flag (`CombatCommandSearchEntry`) asks `Villager.GetCurrentCombatCommandGiver()`, which always answers the soldier's company, and so its company flag. From the code a rally flag is a flag soldiers do not go to. It looks unfinished.
- The flag's own "Move Flag" re-enters the mode with the flag's receivers.
- To check live before building anything on it.

### Formation: facing, width and spacing

- Default layout (`CommandUtility.GetFormationLocations`, `:98`): a block centred on the target, `ceil(sqrt(count))` columns (one more when the selection mixes formation groups), 4 m apart. Rows are filled by group: Frontline first, then Midline, then Backline (`FormationGroupID`, from `soldierTypeData.formationGroupID`; an ordinary villager is Backline), each group starting a new row, sorted within a group by `formationGroupSortPriority`. A part-filled row is centred.
- Default facing: a plain move never sets a direction, so `Formation.groupDirection` stays as it was last set, identity at first. Units are told to face `groupDirection.y + 180` degrees, which is south, with the front line on the south side. So after a plain move a fresh group faces south whatever way it came from.
- `Formation.AssignFormation(selection)` (`Formation.cs:240`) reuses an existing formation when the selection contains all of it, so width, spacing and facing set once are kept for later plain moves by the same group. Formations of two or more are saved with the game.
- Editing: hold left Ctrl, press the right button and drag, with at least two soldiers selected (`InputManager.cs:221`). That pushes `StartFormationDragSignal(startScreenPos)` and `Input_FormationDrag`.
  - The press point is the formation's centre.
  - The direction from the press point to the cursor is the way the formation faces.
  - Dragging further than 35 m (scaled by zoom) starts changing the width: columns = (distance - 10) / 4, counted up from one column.
  - The mouse wheel changes spacing by 0.5 m, between 3 and 10 m.
  - Releasing the right button sends the formation there as a plain move (priority 1000, no attack-move) with the new shape (`MoveFormationToPreviewLocations`, `Input_FormationDrag.cs:245`).
  - There is no cancel: any right release commits.
- Reads from the mouse: the stored press position and `Input.mousePosition` each frame through `terrainManager.GetTerrainWorldPointUnderScreenPoint`, the drag distance, and `Input.mouseScrollDelta`. A real drag is needed to enter the state.
- Mod: do it through `Formation`'s public members, which is all the release does: `var f = Formation.AssignFormation(inputManager.selectedObjs); f.columnModifier = n; f.formationSpacing = s; f.SetGroupDirection(q); f.SetFormationDestination(point); f.MoveFormationToDestination(Input_Default.playerInputTaskPriority, true, false);`. `columnModifier` is an offset from the default column count; the least allowed is `1 - CommandUtility.GetDefaultColumnCount(count)`. A direct call, with a comment saying why (the game's path is a mouse drag). The facing quaternion is `Quaternion.Euler(0, yaw, 0)` where the units end up facing `yaw + 180`.
- There are no named shapes (line, wedge, box) in the real system. Shape is columns and spacing only.
- Feedback: preview rings on the ground while dragging. Nothing else.
- Shown only as pictures: everything about a formation. The on-screen hints say "Formation Editing:" and "Formation Spacing:" with key pictures.

### Garrison into a building

- Soldiers: only their own barracks, through Retreat. There is no order to put soldiers in a tower or the town centre.
- Other villagers: right click on the town centre (above), or the town bell. Both belong to the towers and shelters fork.
- A selected villager inside a building keeps its ring on the building; `CustomUpdate` shows one ring per building for all selected soldiers inside it.

### Things that do not exist

Stop. Patrol. Guard a unit or building. Follow. Waypoint queues (no Shift-queue). Formation shapes by name. Attack ground. A key for the next idle soldier. A key for retreat.

## Reading the state

### The selection

- Who: `inputManager.selectedObjs` (all), `soldierControls.selectedSoldiers` (soldiers), `soldierControls.selectedMilitaryCompanies`.
- Counts by class: each `VillagerOccupationSoldier.soldierTypeData` (name through `localizationManager.Localize(soldierTypeData.typeNameTag)`, also `occupation.GetOccupationString()`), `soldierTypeData.usesMounts`, `== soldierControls.archerType`. Terms: `SoldierType_Archer` "Archer", `SoldierType_LightInfantry` "Light Infantry", `SoldierType_HeavyInfantry` "Heavy Infantry", `SoldierType_Pikeman` "Pikeman", `SoldierType_Horseman` "Horseman", `SoldierType_Lancer` "Lancer", `SoldierType_Catapult` "Catapult".
- Stance: `soldier.stance`, `soldierControls.GetProminentStance()`.
- Where: each `villager.transform.position`; a group centre as the game computes it is the plain average (`CenterCameraOnControlGroup`).
- Hold ids, not references: the list holds occupation objects that die with a profession change. `GetSelectedSoldierCount()` prunes nulls.

### One soldier's current order

- State word, already localized: `villager.GetState()` and `VillagerState.StateToString(state, villager)`. The ones that matter here: "Moving To Destination" (`ManualMoveToDestination`), "Waiting For Command" (`WaitingOnManualCommand`, arrived at an ordered point), "Meeting at point" (`MoveToFlaggedLocation`, walking to the company flag), "Guarding" (at the flag), "Holding Position", "Attacking", "Retreating", "Garrisoning", "Wounded", "Mounting Steed", "Seeking Training".
- Ordered point: `soldier.commandedToPoint` (`Vector3?`), `commandedToPointIsAttackMove`, `hasArrivedAtCommandedToPoint`.
- Company and flag: `soldier.militaryCompany`, `militaryCompany.currentCombatFlagResource` (its position is the rally point), `soldier.focusedOnCombatFlag` (true once it has arrived at the flag; while true it stops seeking beer and takes only urgent supply runs).
- Target: `villager.combatComp.myTargetDamageable`, `hasValidTarget`, `myTargetCombatAction`, `myTargetSourceIdentifier` (`TargetSourceIdentifier.PlayerCommand` for an ordered attack, `Search` for one it found), `targetIsInputSpecified`.
- Hold: `combatComp.stationary`, `combatComp.stationaryIdlePosition`.
- The last manual order: `villager.taskReceiverComponent.lastManuallyCommandedTask` (its `taskID`, `taskStatus`, `target`), and `currentTask`.
- Formation: `villager.assignedFormation` (`entriesRO`, `columnModifier`, `formationSpacing`; destination and direction are protected fields).
- Inside a building: `villager.structureInsideOf`.
- Archer out of arrows or bow: `soldier.archerCantPerformRangedAttack`. Such an archer finds no targets on its own and ignores calls for help; it will still fight on an attack-move.
- Idle: no flag for it. A soldier with no order is in the barracks ("Garrisoning" at priority -30) or wandering. `soldier.commandedToPoint == null`, no company flag and no target is the test.

### What cannot be read

- No order queue, no destination list beyond the single `commandedToPoint`.
- No "in combat" flag on the selection; build it from targets.
- No record of who was told to do what and when, beyond `lastManuallyCommandedTask`.

## Feedback the game gives, in one place

- Selection: a ring projected under the unit. Material by stance: `unitSelectedOffensiveMaterial`, `unitSelectedDefensiveMaterial`, `unitSelectedHoldMaterial`; `unitSelectedMaterial` for non-soldiers; `unitConsideredMaterial` during a drag. Colour is the only stance display on the map.
- Single select: a voice clip and the villager's window.
- Move and attack-move: a pulse on the ground, formation preview rings, a voice clip (3.33 s cooldown).
- Attack: a pulse on the target, a charge shout (5 or more soldiers) or a voice clip.
- Stance, control groups, select all, retreat, flags: nothing audible.
- The on-screen hints (`ControlDisplay`) show three extra lines while soldiers are selected (`OnHaveSoldiersSelectedChanged`, `SoldierControls.cs:269`): "Formation Editing:", "Attack Move:", "Set Control Groups:", each with key pictures. These are the game's only teaching of those controls.
- The cursor: combat cursor over an enemy with units selected; garrison, repair and other cursors over workable things.
- Refusals: none are spoken or shown. Every failed order is silent.

So the mod must speak every confirmation and every refusal itself, and must work out each refusal by testing the same conditions the game tests.

## Strings in this area

Hotkey names:

- `Hotkey_ToggleSoldierManagementMenu`: Toggle Military Companies Menu
- `Hotkey_OffensiveStance`: Offensive Stance
- `Hotkey_DefensiveStance`: Defensive Stance
- `Hotkey_HoldStance`: Hold Position
- `Hotkey_RallyStance`: Rally Stance
- `Hotkey_SelectInfantryUnits`: Select Infantry Units
- `Hotkey_SelectRangedUnits`: Select Archer Units
- `Hotkey_SelectCavalryUnits`: Select Cavalry Units
- `Hotkey_SelectAllUnits`: Select All Military Units
- `Hotkey_ControlGroup1` to `9`: Control Group 1 to Control Group 9
- `Hotkey_SetControlGroup1` to `9`: Set Control Group 1 to Set Control Group 9
- `Hotkey_ToggleUnitWidgets`: Toggle Unit Widgets
- `Hotkey_SelectTownCenter`: Center Camera on Village
- `Hotkey_FollowVillager`: Follow Villager
- `Hotkey_ToggleExploreFlag`: Toggle Explore Flag

Stances (most likely the bar buttons' tooltips; to confirm live):

- `SoldierStance_Offensive`: Offensive Stance
- `SoldierStance_Defensive`: Defensive Stance
- `SoldierStance_Hold`: Hold Position
- `SoldierStance_Retreat`: Retreat to Garrison

On-screen hints:

- `ControlDisplay_AttackMove`: Attack Move:
- `ControlDisplay_FormationEditing`: Formation Editing:
- `ControlDisplay_FormationSpacing`: Formation Spacing:
- `ControlDisplay_SetControlGroups`: Set Control Groups:
- `ControlDisplay_Select`: Select:
- `ControlDisplay_Deselect`: Deselect:
- `ControlDisplay_SelectObjects`: Select Objects:
- `ControlDisplay_DeselectObjects`: Deselect Objects:

Flags:

- `ResourceInfo_Title_CombatFlag`: Combat Flag
- `ResourceInfo_Description_CombatFlag`: A meeting point for soldiers.
- `ResourceInfo_Title_WaypointFlag`: Waypoint Flag
- `ResourceInfo_Description_WaypointFlag`: Points along a path.
- `ResourceInfo_Button_RetreatToBarracks`: Retreat To Barracks
- `ResourceInfo_Button_MoveFlag`: Move Flag
- `ResourceInfo_Button_DestroyAllFlags`: Clear All Flags
- `ResourceInfo_Button_SelectUnits`: Select Units
- `ResourceInfo_Button_DestroyCombatFlag`: Return to Barracks (the combat flag's `removeString`; its panel is hidden for combat flags)
- `ResourceInfo_Button_DestroyFlag`: Return to Barracks
- `ResourceInfo_Button_DestroyWaypointFlag`: Remove Flag
- `ResourceInfo_Button_DisbandCompany`: Disband Company
- `Building_Modal_DisbandConfirmation_Title`: Confirm Disband
- `Building_Modal_DisbandConfirmation_Text`: Are you sure you wish to disband? Disbanding will fire all workers from the building!
- `BuildingInfo_Retreat`: Retreat

Unit states:

- `VillagerState_ManualMoveToDestination`: Moving To Destination
- `VillagerState_WaitingOnManualCommand`: Waiting For Command
- `VillagerState_MoveToFlaggedLocation`: Meeting at point
- `VillagerState_Guarding`: Guarding
- `VillagerState_HoldingPosition`: Holding Position
- `VillagerState_Attacking`: Attacking
- `VillagerState_Retreating`: Retreating
- `VillagerState_Garrisoning`: Garrisoning
- `VillagerState_Wounded`: Wounded
- `VillagerState_EscortingWoundedSoldier`: Escorting Wounded Villager
- `VillagerState_MountingSteed`: Mounting Steed
- `VillagerState_SeekingTraining`: Seeking Training
- `VillagerState_SeekingWeapons`: Seeking Weapons

Tutorials that explain the controls (both speak of the mouse):

- `TutorialScreen_Combat_Title`: Combat Controls
- `TutorialScreen_Combat_01`: "... This is possible with drag selecting villagers by holding and then releasing Left-click. This method of control also works with guards and soldiers recruited at towers or at a barracks, respectively. Unlike villagers, who may retreat after their initial target is slain, soldiers will seek out new threats nearby."
- `TutorialScreen_Combat_02` and `TutorialScreen_RallyFlags_01` (title `TutorialScreen_RallyFlags_Title`, "Rallying the Troops"): "By pressing the Flag Combat Area button in the Barracks UI, you can quickly send all of your soldiers to defend an area. Soldiers will remain there until the rally point has been moved, or they are sent back to the Barracks by selecting the rally point and issuing the command. Each Barracks has its own rally point ... soldiers will loyally remain in the designated location even if their needs are not met, so they can and will inevitably starve if left on duty for too long."

The game has no strings for: selected, deselected, a count of units selected, move, attack, "cannot reach", "no target", "no soldiers selected", a control group being set, facing, columns, spacing. The words "Attack Move", "Control Group n", "Set Control Group n", the stance names, "Retreat", "Combat Flag", "Select Units" and the unit states can be taken from the game. The rest is the mod's wording.

## Shown only as icon, colour or a picture in the world

- Which units are selected: rings on the ground.
- A unit's stance: the ring's colour. The group's stance: an overlay on a bar button.
- A move's destination and the formation it will take: rings on the ground.
- Attack-move against a plain move: the ring's material.
- The attack target: a pulse on it.
- That something can be attacked: the cursor.
- A company on the bar: a banner image and a class icon; its counts only on hover.
- The company flag: a flag in the world with the banner's material.
- Formation facing, width and spacing: preview rings only.
- The keys for attack-move, formation editing and control groups: key pictures in the on-screen hints.

## EventManager events here

- `SoldiersSelectedChangedEvent(bool areSoldiersSelected)`: when the selected soldier count crosses zero. The bottom right bar shows or hides its stance canvas on it. The one clean hook for "a soldier selection began or ended".
- `VillagerCommandedToMoveEvent(Villager)`: once per unit per move order (manual moves and formation moves). Audio listens.
- `PlayerFoundCombatTarget(villager, target, previousTarget)`: when a player unit's own search finds a target (not for ordered attacks), raised from `CombatManager.HandlePlayerFoundCombatTargetCheck` (`:2456`). Passive game animals and boars are left out. Listeners: `UIBlurbDisplay`, `UIEventLogWindow`, `VillageAttackAwareness`, `RaidIncursionTracker`.
- `EnterCommandModeEvent`, `ExitCommandModeEvent`: `Input_ExploreMode` entered and left, for explore, combat and rally flags alike. No payload, so they do not say which.
- `VillagerSelectedMaleEvent`, `VillagerSelectedFemaleEvent`: single-click selection only.
- `ObjectSelectedEvent`, `ObjectUnselectedEvent`: a flag or building window opening and closing.
- `VillagerOccupationChangedEvent`: `SoldierControls` listens to keep its class bookkeeping.
- `EnterRetargetModeEvent`, `ExitRetargetModeEvent`: these carry a `WorkArea` and are about moving work areas, not combat.

Nothing is raised for: a stance change, a control group set or recalled, an attack order, a retreat, a flag placed or moved, a company selected. For those the mod reads state after acting. Delegates that can be hooked without patching: `inputManager.selectedObjs.onSetEmptied`, `inputManager.onSelectNew`, `inputManager.onDeselectAll`, `taskReceiverComponent.onManuallyCommandedTaskEnqueued` (per unit), `combatComp.onCombatTargetSet` and `onCombatTargetCleared` (per unit).

## Signals or direct calls: the summary

Can be done by pushing the game's own signals:

- Select one unit: `SelectVillagerSignal` (through `inputManager.SelectVillager`).
- Select all, infantry, archers, cavalry: the four `SelectAll...Signal`s.
- Control group set and recall: `SetControlGroupSignal`, `ControlGroupSignal`.
- Stance: `SetSelectedSoldierStanceSignal`.
- Move and attack-move: `Mouse1ReleasedSignal` with `GamePointer` aimed at the cell, and the attack-move key held for the game.
- Company flag and rally flag: `ToggleCommandModeSignal`, then `Mouse0PressedSignal` with the pointer aimed, as for explore flags.

Can be done by pressing the game's controls:

- Stances and Retreat: the bottom right bar's buttons (only reachable while soldiers are selected).
- Select by class: the bar's four buttons.
- Select a company: the company toggles on the bottom middle bar.
- Flag Combat Area and Retreat for a barracks: its window's buttons.
- A combat flag's own window buttons.

Need a direct call, with a comment saying why:

- Attack a chosen target: `CommandUtility.CommandSelectedUnitsToAttack`. The game picks its target with a 5 cm cast down the mouse ray.
- Box select, add and remove from the selection, deselect all: `inputManager.SelectSelectable`, `DeselectSelectable`, `DeselectAllSelectedObjects`. The game's box is a screen rectangle started by a real drag.
- Select all of one type: `soldierControls.SelectAllOfType`. The game's path is a second click on the same unit.
- Formation facing, width and spacing: the `Formation` members. The game's path is a Ctrl right drag and the mouse wheel.

## To check live

- The default keys of every combat hotkey (`HotkeyManager.Instance.hotkeys`), and which of them the mod's keys now shadow. F6 to F9 are expected to be the four select keys.
- The key behind `hotkeys.attackMove`, and that holding it through the host's input patch reaches `Input.GetKey` in `ProcessMouseOverCommand`.
- Whether a rally flag (the "Rally Stance" key) draws the selected soldiers at all. The code says it does not.
- The bottom right bar's soldier controls: where the four select buttons and the four stance buttons sit, what each is named by (tooltip term), and whether the generic reader sees them while the stance canvas is disabled.
- That `Mouse1ReleasedSignal` with `GamePointer` aimed gives a move to the cursor's cell, and what `CloseMostRecentMenu` closes on the way.
- That a right release under an open building window is eaten by `Input_SelectGameObject` as the code says.
- That left-click signals the mod already pushes (placement, flags) clear a unit selection.
- The default facing after a plain move (expected south) and how units stand in a mixed group, measured from positions.
- A formation set through the `Formation` members: that it moves as the drag would, and that width and spacing persist for the next plain move.
- An attack order by direct call: on a raider, on a raider camp, on a wolf or bear, on a deer with and without a hunter selected. That invalid targets are refused.
- The real stance search ranges per soldier type in the assets (`SoldierTypeData` min and max fields), against the code defaults 45, 20 and 12 m.
- `SetControlGroup` duplicates in `members`, and a group surviving save and load.
- What ordinary villagers do when ordered: the 10 s and 20 s waits, and that they fight when told to attack.
- Whether tower guards can be selected and moved as the tutorial says, and what happens to their post.
- Mounted soldiers and a selection that mixes cavalry with foot: speed and formation.
- The combat flag's window as `ExploreFlagScreen` reads it now, for a company with and without a barracks.
- What `SoldiersSelectedChangedEvent` and `VillagerCommandedToMoveEvent` look like in a busy selection (one per unit per order).
- Soldiers ordered to a point across a wall or water: where they end up, since nothing reports failure.
