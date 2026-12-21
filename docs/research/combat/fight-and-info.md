# Combat research: the fight itself, what the game shows, and the mod's seams

Task: read the game's code for how a fight works, what the game shows about a unit in a fight, and what in the mod's `src/` combat builds on. Code reading only. Nothing was run and nothing was changed.

Game version read: 1.1.2a, Mono build. Game paths are under `decompiled/Assembly-CSharp/`. Mod paths are under `src/`. Texts are from `~/ff-rig/game-texts/en.tsv`.

Numbers given as "default" are the values written in code. Most are serialized fields, so the real value sits in a prefab or asset and must be read live. See "To check live".

Other forks cover orders and selection, military buildings, raids and camps, and towers, walls, gates, the bell and shelters. They are named here only where this part touches them.

## Part 1. The fight itself

### The classes

- `DamageableComponent` (DamageableComponent.cs, 1109 lines). Life, armor, wounds, the threat table, who targets this.
- `CombatComponent : DamageableComponent` (CombatComponent.cs, 1264 lines). Weapons, attacks, the current target.
- `CombatTargetManager`. The focus target, the actual target, and a wall or gate that blocks the way.
- `CombatQueryComponent`. Scores possible targets.
- `CombatPersona`, a ScriptableObject. The scoring weights of one kind of unit.
- `TeamDefinition` and the `Team` flags. Who is an enemy of whom.
- `CombatManager` (in `GameManager.combatManager`). Lists of raiders, the wounded rules, veterancy numbers, `villageAttackAwareness`.
- Tasks: `AttackTargetSearchEntry` makes `AttackSubTask`, `StationaryAttackSubTask`, `IdleAtCombatLocationSubTask`, `StealSubTask` or `RummageSubTask`.

Who is what:

- A soldier, a guard and a hunter are each a `Villager` with an occupation. They are in `resourceManager.villagersRO`.
- A `Raider` is a `Character`, not a `Villager` (Raider.cs:7). It is in `combatManager.raidersRO`.
- `BatteringRam` and `Catapult` are their own classes (`IRaidUnit`). They are in `combatManager.batteringRamsRO` and `catapultsRO`.
- Wolves, bears and boars are `AggressiveAnimal : LandAnimal`.

### Health

- `DamageableComponent._life`, default 100. `baseMaxLife` is taken from `life` in `Awake`.
- `maxLife` (DamageableComponent.cs:136): `(baseMaxLife + itemStats.maxLifeModifier)`, times `1 + itemStats.maxLifeModifierPerc + sum of lifeModifiers`, times the max-life game effect, times `1 + maxLifeMultiplier`.
- `lifePercentage` is life over `maxLife`.
- `healthIsCritical` is true at 30 percent or less.
- `showHealthbar` is true when life is below max, or the unit is wounded.
- Passive healing of villagers: `VillagerHealth.CalculateHealthAndShoeBonus`, with `dietHealthRegen` from -0.005 to +0.005.
- Recent combat damage feeds disease: `DF_DamageTaken`, through `diseaseManager.ProcessCombatDamage`.
- A save keeps `lifePercentage`, `isWounded` and `woundedTime`.

### Armor and the damage roll

All in `DamageableComponent.TakeDamageInternal` (DamageableComponent.cs:765). For combat damage that does not ignore defenses, in this order:

1. Hit roll, unless the damage type has `cantBeDodged`.
   - Melee: chance 70, plus the attacker's training level, minus the defender's.
   - Ranged: chance 70, plus the attacker's training level.
   - Clamped 0 to 100. A miss fires `onDodgedAttack`.
2. Block roll. `itemStats.rangedBlockChance` or `meleeBlockChance`. Raised by `techTreeManager.geShieldBlockMultiplier` when the villager holds a shield (`itemShield`). A block fires `onBlockedAttack`.
3. Armor. `(baseArmor + itemStats.armorModifier + sum of armorModifiers)` times `1 + itemStats.armorModifierPerc`. It is taken off the damage as a flat number. `baseArmor` defaults to 1.
   - A piercing attack halves the armor (`GetPiercingMultiplier` 0.5).
4. `itemStats.rangedDamageReductionPerc` or `meleeDamageReductionPerc`.
5. Damage over 1 never drops below 1.
6. Times `happinessManager.GetCombatMultiplier(attacker villager)`. This is the "Combat Effectiveness" the top bar shows.
7. `techTreeManager.GetCombatMultipler(…, Defense)` always returns 0. Tech defense comes through `ArmorModifierType.FromTechTree` instead.

Training level: `SoldierTypeData.trainingLevel` and `VillagerStatOverrides.trainingLevel` default 20. Buildings have 0.

Threat a defender gains toward its attacker (`CombatComponent.OnDamageTaken`, CombatComponent.cs:691): a block 5, a dodge 5, a hit 10 plus damage times 5.

### Damage types

`DamageType.DamageTypeFlags`:

- Combat 1
- PiercingAttack 3
- RangedAttack 5
- Fire 8
- Diet 16
- Exposure 32
- Age 64
- Disease 128
- Healer 256
- Wounds 512
- CantBeDodged 1024
- Debug 2048
- Childbirth 4096

Other small types:

- `CombatAction`: None, Attack, Steal.
- `CombatEntityType`: Unit, Building, Location.
- `CombatTargetType`: Ignored, IgnoredUnlessBlocking, StolenFromUnlessBlocking, SmallThreat, MediumThreat, LargeThreat, NoThreat.
- `CombatQueryPurpose`: Threat, Hunting, ThreatWhilePathingToTarget.
- `TargetSourceIdentifier`: Search, SelfDefense, AllyHelpRequest, PlayerCommand, PlayerCommandContinualSearch.
- `CantAttackBackReason`: Default, InCombatGarrison.
- `AttackStates`: Unarmed, OneHMelee, Pike, Bow, Crossbow, Riding_OneHMelee, Riding_Lance.
- `WeaponAnimationType`: Unarmed, OneHSword, OneHMace, OneHAxe, Pike.
- `DamageDealtModifierType`: Veterancy, Monument.
- `ArmorModifierType`: FromTechTree.
- Combat attribute flags, for bonus damage: Infantry, Cavalry, Siege, Archer.

### Damage dealt

- `CombatComponent.GetMeleeDamage` (CombatComponent.cs:1032) and `GetRangedDamage` (CombatComponent.cs:1059).
- Base weapon damage plus the item's flat increase.
- Times the item's percent.
- Times `1 + weapon bonus proportion + tier 2 percent + damage dealt modifiers` (Veterancy, Monument).
- Then the bonus against the target's `combatAttributeFlags` (`itemStats.enemyAttributeDamageBonuses`).
- Then the tech attack multiplier by occupation: Soldier, Guard, Villager.
- `GetStandardMeleeDamage()` and `GetStandardRangedDamage()` give the number with no target. The raider window uses these.
- `OnMeleeAttack` (CombatComponent.cs:980). Splash through a melee collider when `splashDamage` is set. Damage type `Combat` or `PiercingAttack`, with the attacker's `trainingLevel`.
- `PerformRangeAttack` (CombatComponent.cs:956). Spawns a `Projectile` from a pool. `InitializeUsingPhysics` with velocity 40 and `movingTargetInaccuracyRadius`.

`Projectile.cs`:

- `cantBeDodged` defaults true. So a ranged hit is usually not rolled for a miss, but can still be blocked.
- A height bonus from `combatManager.projectileDamageBonusByHeight`.
- `aoeRadius` for area hits (the catapult).
- Among buildings a projectile hits only its target, except walls.

`ItemStats` fields: maxLifeModifier and its Perc, armorModifier and its Perc, meleeBlockChance, meleeDamageReductionPerc, meleeDamageIncrease with Perc and Tier2, rangedBlockChance, rangedDamageReductionPerc, rangedDamageIncrease with Perc and Tier2, attackSpeedModifierPerc, mountedMoveSpeedModifierPerc, enemyAttributeDamageBonuses.

Weapon data, code defaults:

- `MeleeWeaponData`: baseAttackSpeed 1, baseMeleeDamage 10, maxMeleeRange 2, piercingAttack, splashDamage true.
- `RangedWeaponData`: baseAttackSpeed 1, maxRange 40, baseRangedDamage 10, piercingAttack, useCrossbowAnims, movingTargetInaccuracyRadius, rangedAmmoItemName.

### Range and attack speed

- `CombatComponent.attackRange` (CombatComponent.cs:368). `meleeWeaponData.maxMeleeRange` (default 2 metres) or `rangedWeaponData.maxRange` (default 40 metres). Never less than `character.distanceToInteract`.
- `CombatComponent.attackSpeed` (CombatComponent.cs:246). Seconds between attacks. Melee: `meleeWeaponData.baseAttackSpeed`. Ranged: `rangedWeaponData.baseAttackSpeed * rangedWeaponData.attackSpeedModifier`. Either is then times the unit's `attackSpeedModifier`. That number, `num`, is cut to `num - num * attackSpeedModifier2`, never below 0. `attackSpeedModifier2` comes from `techTreeManager.geAttackSpeedMultipliers` by tag.
- `IsMeleeAttackForAction` (CombatComponent.cs:571). Melee if only melee is possible, ranged if only ranged, else `onIsMeleeAttack` or `defaultIsMeleeAttack`.
- `DamageableComponent._searchRange` defaults 100 metres. `searchRange` adds `searchRangeModifier` and a game effect.

### How a target is chosen

- `AttackTargetSearchEntry` (303 lines). Searches every 2 seconds within `searchRange`, through `combatManager.GetCombatTargetsInRadius`. `magnitude` 80 limits a chase.
- `Villager.PerformCombatQuery` (Villager.cs:4137). Fills the scoring data from the unit's `persona` and calls `GetHighestScoredCombatTargetNoAIPathCheck`.
- `CombatQueryComponent.ScoreToAttackByDistance`. Score is the distance score (negative distance by default), plus state modifiers, plus attack intention, plus threat.
- State modifiers:
  - Target is retreating: `CombatPersona.retreatingScoreModifier`, default -40.
  - Target cannot attack back: -10.
  - Target is an enemy unit: +20.
  - Enemy unit within 5 metres: +100.
  - It is the current target: +20.
  - Crowding penalty, below.
  - Target named by the player: +10000.
- Crowding. `DamageableComponent.ReportSetAsTarget`, `unitsTargetedByWithNoPenalty`, `unitsTargetedByOverCapacity`, `numTargetingToApplyPenalty`, `targetingOverCapacityScoreModifier`.
- `CombatTargetLimitSetupData` defaults: 5 attackers before a -50 penalty, for buildings, units and animals. Town centre 20. Rams and catapults 15. Barracks 20. Gates 10, penalty -100, path penalty 100. Walls 5, penalty -100, path penalty 100.
- `CombatTargetManager.SetFocusTarget`. Asks for a path. A wall or gate that blocks the path becomes the actual target (`actualTargetIsAlternativeBlocking`).
- Who is an enemy: `TeamDefinition.team`, `enemyTeams`, `enemyTeamsForSearching`, `enemyTeamSearchLayerMask`.
- `Team` flags: Player 1, PlayerHostile 2, Raiders 4, Wolves 8, PassiveAnimalToHunt 16, LivestockAnimal 32, Bears 64, TestTeam 128, Boars 256, AggressiveRaiders 512, Pests 1024, Chickens 2048, Dogs 4096.
- Attackers with more than one target (`maxNumTargets` over 1, towers): `MultiTargetSortAlgorithm` None, ClosestTargets, FurthestTargets, MostThreat. They search every second.
- After a player order, `AttackSubTask.samePrioritySearchOnFinishForNearbyEnemy` goes on to nearby enemies (`PlayerCommandContinualSearch`). It uses `CommandUtility.SetupAttackSubTaskWithSoldierState`. The orders fork owns this.

What the mod can read on a unit's `CombatComponent`:

- `myTargetDamageable`, `myTargetCombatAction`, `myTargetSourceIdentifier`, `targetIsInputSpecified`.
- `hasValidTarget`, `isAttacking`, `currentStanceIsMelee`.
- `canAttackBack`, `cantAttackBackReason`.
- `attackRange`, `attackSpeed`, `GetStandardMeleeDamage()`, `GetStandardRangedDamage()`.
- On `DamageableComponent`: `life`, `maxLife`, `lifePercentage`, `isWounded`, `woundedTime`, `isRetreating`, `healthIsCritical`, `threatTable`.

Callbacks on `CombatComponent`:

- `onAttacked`
- `onCombatTargetSet(previous, new, TargetSourceIdentifier)`
- `onCombatTargetCleared`
- `onKilledTarget`
- `onIsAttackingChanged`
- `onPerformedAttack`

Callbacks on `DamageableComponent`: `onDodgedAttack`, `onBlockedAttack`, `onIsWoundedChanged`, `onIsRetreatingChanged`.

### When a unit flees or retreats

`VillagerRetreatSearchEntry` (408 lines). State `VillagerState.State.Retreating`.

- `timeBetweenRetreats` 10 seconds.
- A villager retreats when attacked in the last 10 seconds.
- Or when targeted by, or near, Raiders or Bears. A non-fighter goes to its residence (`StayInShelterSubTask`).
- Or when within 50 metres of an aggressive invader.
- A fighter retreats at life 50 percent or less.
- A fighter retreats when over 60 metres from the nearest shelter.
- Hunters have rules of their own.

Others:

- `GuardRetreatSearchEntry`. A guard stops chasing a retreating target when over 80 metres from its work residence.
- `SoldierRetreatSearchEntry`. Only an archer seeking archery gear goes back to its `CombatResidence` (`ArcherCantShootGarrisonSubTask`, state `Garrisoning`).
- `VillagerHealth.CheckToRequestRetreat` (VillagerHealth.cs, near line 804). Non-fighters are forced to retreat from wolves and bears.
- `VillagerHealth.TryToCallForHelp`. Raises `VillagerAttackedEvent` or `VillagerAcquiredTargetCallForHelp`. `callForHelpDistance` 70 metres.
- `VillagerHealth.ShouldSeekShelter`. A villager hides for 10 seconds after hearing a call for help.
- `DamageableComponent.isRetreating` setter. Records `lastRetreatStartPos` and `lastRetreatTimestamp`, fires `onIsRetreatingChanged`.
- An attacker gives up a retreating target: `CombatComponent.ShouldIgnoreRetreatingTarget` (CombatComponent.cs:1233). After `retreatTimeTillIgnore`, random 6 to 10 seconds, or `targetRetreatDistToIgnore`, random 40 to 60 metres. Never for a stationary attacker. Never for a target the player named.

### What wounds do afterwards

When life reaches 0 (`TakeDamageInternal`):

- If the unit has `canBeWounded` and the blow was a combat attack, the game rolls `combatManager.woundedChanceByPopulation.Evaluate(villagerCount)`. The curve's default is 0.2.
- Success sets `isWounded`. Otherwise the attacker gets `OnKilledTarget` and the unit gets `OnDeath`.

The `isWounded` setter (DamageableComponent.cs:255):

- Life is set to 1.
- `woundedTime = combatManager.woundedTimeBeforeDeath`, default 75 seconds.
- `canBeTargeted = false`.
- Hunger and exposure are put in stasis.
- `woundedEscortState = WaitingOnEscort`.
- The blackboard's `isWounded` and `showHealthbar` are set.
- `onIsWoundedChanged` fires.

The timer, `WoundedUpdateRoutine` (DamageableComponent.cs:1012):

- It runs down only while the unit waits on an escort, is outside any structure, and the village is not attack aware.
- So the clock stands still while the raid is on.
- At 0 the unit is killed with `DamageTypeFlags.Wounds`.

The rescue:

- `WoundedSearchEntry` and `WoundedSubTask`. State `Wounded`. Raises `VillagerWoundedEvent(villager, isWounded)`. Calls `resourceManager.AddOrRemoveMortallyWoundedVillager`. Sets `CanBeSelectedFlags.Wounded`.
- `WoundedEscortState`: WaitingOnEscort, BeingEscorted, ArrivedAtDestination.
- `EscortWoundedVillagerSearchEntry`. Another villager carries the wounded one. State text "Escorting Wounded Villager".
- `RestUntilWoundsHealedSearchEntry`. Needs a healer's bed (`WorkBucketIdentifier.HasSickBedAvailable`). Search radius 20 unless mounted.
- `RestUntilHealedSubTask`. Clears `isWounded` at full life.
- The list: `resourceManager.woundedVillagersRO`.
- `CombatManager`: a wounded unit checks for threats every 30 seconds within 100 to 120 metres, and for friends within 30 metres.

### Death and veterancy

- `Character.cs:548-588` sets `deathReason` from the `VillagerDeathReason_*` terms.
- `Villager.ProcessDeath` (Villager.cs:3437). Raises `VillagerDiedEvent`. Plays the death sound on the villager's own `AudioSource`.
- Veterancy (Villager.cs:4853-4905). Soldiers only. Kills of raiders count, as `1 + geVeterancyMultiplierVillager`, plus `monumentVeterancyGainBonus` 0.2.
- Ranks come from `combatManager.veterancyRankKillRequirements`. Each level gives `veterancyDamageGrantedPerLevel` and `veterancyLifeGrantedPerLevel`.
- Read on a soldier: `villager.veterancyLevel`, `villager.veterancyKills`. `UIRecruitmentInfo.cs:714` shows it (the buildings fork).

### The village knows it is attacked

- `combatManager.villageAttackAwareness` (`VillageAttackAwareness`).
- `isVillageAttackAware`. True while raiders are within 300 metres of the town centre (`minDistanceFromVillageSq` 90000). Culled every 3 seconds. Raiders only, not animals.
- Raises `VillageAttackAwarenessChangedEvent(isAttackAware)`.
- `SelectNextAttacker()` steps through the attackers the village knows of.
- It stops the wounded timer, and switches the music.

## Part 2. What the game shows about a unit

### The widget over a unit's head

Data:

- `WidgetBlackboard`: `displayName`, `nameNeedsTranslation`.
- `DamageableWidgetBlackboard`: `healthPct`, `showHealthbar`, `healthIsCritical`.
- `UnitWidgetBlackboard`: `isUnhealthy`, `isUnhappy`, `isHungry`, `isHomeless`, `isWounded`, `woundedPct`, `noMeleeWeapon`, `noRangedWeapon`, `noAmmo`, `noShield`, `noArmor`, `isExposed`, `cantPathToWork`. Each has a UnityEvent.
- The gear flags are set in `Villager.PerformSoldierItemCheck` (Villager.cs:2181-2212). The health and wound flags are set in `DamageableComponent`.

Drawing:

- `UIWidget`, then `UIUnitWidget`, then `UIVillagerWidget`.
- Name: text.
- Occupation: icon only.
- Health: a bar only, green. No number on it. Hovering gives the tooltip `BuildingInfo_HealthTooltip` "Health: {0:N0}/{1:N0}" (UIWidget.cs:607).
- Wounded: the bar turns red (`Color.red * 0.8f`, UIVillagerWidget.cs:23, 204, 208). It then shows `woundedPct`, the share of time left before death, not health. Colour and bar only.
- Alerts: icons only, in `UIVillagerAlertDisplay`. Each has a tooltip text, below.
- Gear: icons for weapon, ranged weapon, ammo, shield, armor. The tooltip is the item's `descriptionSingularLocTag`.
- A click on the widget selects the unit.

Alert tooltip texts:

- `UIWidget_VillagerStatus_Wounded`: "This villager is wounded and will soon die if not taken to a healer!"
- `UIWidget_VillagerStatus_NoMeleeWeapon`: "Villager has no melee weapon! Melee combat effectiveness will be diminished!"
- `UIWidget_VillagerStatus_NoRangedWeapon`: "Villager has no ranged weapon! Ranged attacks are impossible!"
- `UIWidget_VillagerStatus_NoAmmo`: "Villager has no ammo for their ranged weapon! Ranged attacks will be impossible until more is collected!"
- `UIWidget_VillagerStatus_NoArmor`: "Villager has no armor! Incoming damage will not be reduced at all!"
- `UIWidget_VillagerStatus_NoShield`: "Villager has no shield! Incoming damage will not be blocked!"
- `UIWidget_MissingItem`: "Missing Item:"
- Building versions exist: `UIWidget_MissingAmmo`, `UIWidget_MissingMeleeWeapon`, `UIWidget_MissingRangedWeapon`, `UIWidget_NoFunds_DefensiveBuilding`.
- Other alerts on the same display, not combat: exposure, cannot reach work, unhappy, sick, hungry, homeless.

Widget display states:

- `UIWidget.WidgetDisplayState`: Off, Simple, Advanced, Advanced_Military_Raider_Only.
- `UIWidget.showUnitWidgets`, cycled by `UIWidget.ToggleUnitWidgets()` (UIWidget.cs:648).
- The key: `hotkeys.toggleUnitWidgets` (`HotkeyCommand.ToggleUnitWidgets` = 20) pushes `ToggleUnitWidgetsSignal` (InputManager.cs:322). Handled in Input_Default.cs:908.
- Texts: `Hotkey_ToggleUnitWidgets` "Toggle Unit Widgets". `UIWidget_Unit_DisplayState` "Unit Widgets:". `UIWidget_DisplayState_Off` "Off". `_Simple` "Basic". `_Advance` "Advanced". `_MilitaryAndRaidersOnly` "Military Units Only".
- `UnitWidgetController` picks a prefab by tag from `UIWidgetMap.unitWidgets`.
- Events: `UnitWidgetListChangedEvent(validWidgets)`, `UnitWidgetDisplayStateChanged`.
- This is a drawing setting. The mod reads the blackboard, so it does not need the widgets on.

Names on widgets: `UnitWidgetDisplayName_Raider` "Raiders". `_BatteringRam` "Battering Ram". `_Wolf` "Wolves". `_Bear` "Bear". `_Boar` "Boar". `_Player` "Villagers".

### The raider window

`UIRaiderInfo : UISelectedObjectInfoWindow` (UIRaiderInfo.cs:7). All text. Refreshes every second.

- Title: `raider.displayNameTag`, localized (line 87).
- Description (lines 91, 96):
  - `UIRaiderUnit_Raider_Desc`: "A member of a disorganized, but no less deadly, group of raiders intent on stealing and pillaging whatever they can, leaving your settlement vulnerable to future attacks."
  - `UIRaiderUnit_InvadingArmy_Desc`: "A professional soldier in a highly organized army who will not hesitate to pillage your settlement if the hefty demands of their lord are not met."
- `UIRaiderUnit_Health` "Health:" with "life/maxLife" (lines 62, 123).
- `UIRaiderUnit_Armor` "Armor:" with the number (lines 63, 116).
- `UIRaiderUnit_Damage` "Damage:" with the larger of standard melee and standard ranged damage (lines 64, 128).
- It shows no target, no state and no range.
- Opened by `inputManager.SelectRaider(raider, shouldFocus, shouldFollow)` (InputManager.cs:741), which pushes `SelectRaiderSignal`. Input_Default.cs:959 pushes `Input_SelectRaider`. Escape closes the window, then leaves the state.
- `inputManager.GetRaiderUnderCursor()` (InputManager.cs:1166) is how a click finds one.

### The villager window, for a soldier

`UIVillagerWindow_New : UISelectedObjectInfoWindow`. A soldier selected alone opens it.

- Occupation: text.
- Status: text, `villager.GetStateString()`, or "Dead (reason)".
- Age and education: text.
- Health, warmth, happiness, diet: bars, each with a tooltip. Health's tooltip is "Health:" with a percent.
- `UIVillagerEquipmentDisplay` (in `UIVillagerWindowResident`): gear as icons, with "Missing Item:" tooltips. A broken overlay and a warning overlay are icon only.
- It does not show armor, damage, the target or veterancy.

State texts the status line can give:

- `VillagerState_Attacking` "Attacking"
- `VillagerState_Garrisoning` "Garrisoning"
- `VillagerState_Guarding` "Guarding"
- `VillagerState_Retreating` "Retreating"
- `VillagerState_Wounded` "Wounded"
- `VillagerState_EscortingWoundedSoldier` "Escorting Wounded Villager"
- `VillagerState_SeekingTraining` "Seeking Training"
- `VillagerState_SeekingShelter` "Seeking Shelter"
- `VillagerState_Hunting` "Hunting"
- `VillagerState_Dead` "Dead"
- `VillagerStateCategory_Combat` "Combat"

Death reasons: `VillagerDeathReason_Combat` "Combat", `VillagerDeathReason_Wounds` "Wounds". Also Age, Childbirth, Disease, Exposure, Fire, Starvation.

### Other things on screen

- `UITopBar.attackAlertPanel`, text:
  - `UITopBar_EarlyAttackAlertDescription` "Raiders are approaching", shown 10 seconds.
  - `UITopBar_AttackAlertDescription` "Your village is under attack".
  - `UITopBar_ExcavationAttackAlertDescription` "Your relic excavation site is under attack".
  - Its button calls `SelectNextAttacker()` (UITopBar.cs, near line 1897), which moves the camera to `combatManager.SelectNextAttackerVillageIsAwareOf()`.
- `UITopBar.combatEffectivenessSlider`, a bar. Tooltip `UIHappinessTooltip_CombatEffectiveness` "Combat Effectiveness: {0:N0}%".
- The end of a raid: a rank banner on the top bar, with a sound. The raids fork owns it.
- `UIAttackHUDUI`. Bouncing arrows at the screen's edge, one for each raider group, pointing at its nearest raider. Icon only. Follows `RaiderGroupSpawnedEvent`, `RaiderIncursionSpottedEvent`, `RaiderIncursionDepletedEvent`. Uses `raiderGroup.GetClosestEnemyPosition`.
- `UIWidgetTargetHandler` and `SelectionCircleParams`. Circles under units: yellow valid, red invalid, white for many. Colour only.
- Hint: `HintMessage_WoundedVillager` "Villagers are gravely wounded and will perish unless a Healer is constructed." Also the `TutorialScreen_Wounded_*` texts.
- Blurbs, already spoken by the mod's blurb hook: `Blurb_Combat_Raid_Title` "The village is being raided!", `Blurb_Combat_Predator_Title` "Predators are attacking!", the `Blurb_Combat_*_Entry` lines, `Blurb_BuildingAttacked_*`.

Not the player's, or not combat:

- `UISoldierInfo` and `UISoldierInfoEntry` are empty classes.
- `UIFormationWindow` is a developer test window with hard-coded English. Leave it out.
- `UITownHealthBar`, `UITownHealthMenu`, `UITownHealthQuickView` are about sickness.
- `UIResourceDamageableWidget` is about resource counts.

### What the game shows nowhere as text

- A unit's current target.
- Hit, miss, block and dodge. They show as animation only. The callbacks exist (`onDodgedAttack`, `onBlockedAttack`, `onPerformedAttack`).
- The time a wounded villager has left. It is the red bar only (`woundedPct`, `woundedTime`).
- A villager's armor and damage numbers. Only raiders get them.
- Range and attack speed.
- Where the fighting is. Only the edge arrows and the camera button say.

### Sounds

All of it is plain Unity audio: an `AudioSource` on each unit, `AudioPlayer`, `AudioDef`, `AudioAssetMap`. No Wwise, no FMOD. No event names; the names are fields of `AudioAssetMap` (in `assetMapManager.audioAssetMap`).

Played on the unit's own source, so in the world if the prefab's source is 3D:

- Every attack: `CombatComponent.PerformAttack` (CombatComponent.cs:932) calls `PlayAttackAudioOneShot`.
- The def comes from `GetAudioDef` (CombatComponent.cs:653): `audioAssetMap.meleeAttackSFX` or `rangedAttackSFX`.
- An oddity: that def is used only when the unit's `meleeAudioDefName` or `rangedAudioDefName` is empty. A unit with a name set gets null and a logged error. Named defs are never looked up there. Such a unit attacks in silence.
- Projectile impact: `ProjectileImpactEffects` plays a named def from `audioDefNameToAudioDefDict` on its own source, at the impact.
- Villager death: `maleDeathSFX` or `femaleDeathSFX` (or the sickness ones) on the villager's source, from `Villager.ProcessDeath`.
- Animals: `LandAnimal.deathAudioDefName`. The map has `wolfAttackSFX`, `bearAttackSFX`, `boarAttackSFX` and their death sounds.
- The map also has `guardTowerSFX`, `townCenterSFX`, `batteringRamSFX`, `catapultSFX`, `catapultImpactSFX`. No code names these fields. They are likely used by name from prefabs.

Flat, not placed in the world:

- `AudioManager.PlayRaiderCharge()`. A random one of `raiderChargeClips` on `raiderChargeAudioSource`. Called at CombatManager.cs:2563, when a ransom is refused.
- `AudioManager.SoldierCharge(selectables)`. Called from CommandUtility.cs:354 on an attack order. With 5 or more soldiers selected it plays one of `companyChargeClips`. With fewer it plays an acknowledgement clip on `portraitAudioSource`.
- `OnVillagerCommandedToMove`: acknowledgement clips.
- Blurb sounds, `UIBlurb.PlayBlurbAudio`: `blurbAudio.raiderCombatEvent`, `predatorCombatEvent`, `genericCombatEvent`, `deathByCombat`, `deathByWounds`, `buildingDestroyed`, `soldierDeserted`, `itemsStolen`.
- Music: `MusicManager.ToggleCombatMusic` switches to `combatAudioDef` on `VillageAttackAwarenessChangedEvent`.

Not found:

- No sound for a hit landing, a block or a dodge, apart from the attack sound itself.
- No sound when a unit is wounded.
- No bell sound in code. `TownCenter.SpawnFX` makes an `audioSourcePrefab` at the town centre; what it plays is unknown.

### EventManager events, with their fields

- `VillagerAttackedEvent(villager, instigator, callForHelpDistance)`
- `VillagerAcquiredTargetCallForHelp(villager, instigator, callForHelpDistance)`
- `PlayerFoundCombatTarget(villager, target, previousTarget)`, from `CombatManager.HandlePlayerFoundCombatTargetCheck` (CombatManager.cs:2456)
- `BuildingAttackedEvent(building, attacker, callForHelpDistance)`
- `VillagerWoundedEvent(villager, isWounded)`
- `WoundedVillagerAddedEvent`, `WoundedVillagerRemovedEvent`
- `VillagerDiedEvent(villager, deathReason, causeOfDeathObj, residence, wasInResidence, wasGarrisoned, residenceHeatingFuelCount, residenceFoodCount, damageByType, wasExposure, hasCoat)`
- `VillageAttackAwarenessChangedEvent(isAttackAware)`
- `UnitWidgetListChangedEvent(validWidgets)`, `UnitWidgetDisplayStateChanged`
- `RaiderGroupSpawnedEvent`, `RaiderIncursionSpottedEvent`, `RaiderIncursionDepletedEvent` (the raids fork)
- `SoldiersSelectedChangedEvent` (the orders fork)

Lists to read live: `combatManager.raidersRO`, `deadRaidersRO`, `batteringRamsRO`, `catapultsRO`, `allDamageables`, `activeMilitaryCompaniesRO`, `resourceManager.woundedVillagersRO`, `resourceManager.villagersRO`.

## Part 3. The mod's own seams

### The cell and its readout

- `src/Map/CellScope.cs`. `Villagers(cell)` walks `resourceManager.villagersRO` once for a block of cells. `Resources(cell)` walks `terrainManager.GetObjectsInRect`. There is no walk of `raidersRO`, `batteringRamsRO` or `catapultsRO`.
- `src/Map/Cell.cs`. `Villagers` (line 310), `Animals` (line 207, `LandAnimalResource` from the object space), `Buildings`, `Den`, `Things`, `Sites`. No raider on a cell.
- `src/Map/CellReadout.cs`. Pieces are added with `CellReadout.Add(key, order, cell => text, PieceVisibility, transient)`. Animals by kind, then villagers by name, at lines 215-222. `DenName` at line 156.
- Gap: a raider, a ram or a catapult standing on the cursor's cell is not said. A raider is a `Character`, not a `Villager`, so the villager walk misses it.
- Gap: a villager is said by name alone. Soldier, wounded, attacking and retreating are not said.
- To add: a `Raiders(cell)` walk in `CellScope` on the pattern of `Villagers`, a list on `Cell`, and a readout piece. Wolves, bears and boars already come through `Animals`, if they are `LandAnimalResource` in the object space. That needs a live check.

### Enter on a cell

- `src/Panels/CellOpen.cs`. `Open()` builds `Candidates(cell)`: buildings, sites, field, graveyard, den, tree, things, animals, villagers, wagons.
- A villager opens with `inputManager.SelectVillager(v, shouldFocus: false, shouldFollow: false)`. So a soldier opens the villager window today, as one unit.
- Other things open with `inputManager.SelectGameObject(target, shouldFocus: false)` after a `SelectableComponent` check (`AddObject`).
- Gap: no raider candidate. To add: `inputManager.SelectRaider(raider, false, false)`. Rams and catapults need a check of what the game selects for them.
- A wounded villager has `CanBeSelectedFlags.Wounded` set. Whether `SelectVillager` still opens it needs a live check.

### The selection panel

- `src/Panels/SelectionScreen.cs`. A `ViewScreen<UISelectedObjectInfoWindow>`. `Resolve()` follows whichever window in `windowManager.windowInstances` is open with a `targetObject`.
- `UIRaiderInfo` is a `UISelectedObjectInfoWindow`, and the screen's comment already names a raider. So the raider window should be read by the generic `ViewReader` with no new code. Whether the title and value pairs join well ("Health: 80/100") needs a live check.
- `src/Panels/SelectionNames.cs`. `Of(target)` has no raider case. It falls through to the `WidgetBlackboard` name, which may give "Raiders" (`UnitWidgetDisplayName_Raider`), not the raider's own `displayNameTag`. Likely wants a raider case, as `SettlementScan.RaiderName` has.
- `src/Panels/PanelSections.cs`. `Villager(b, reader, w)` at line 412 reads the four needs through `Need` (line 426): "Health: 100%". `Resident` at line 720. `VillagerStorage` at line 440.
- Gap: the villager panel says nothing of armor, damage, target, veterancy, or the wounded time. The gear display's missing items are icon and tooltip; whether the reader says them needs a live check.
- Escape in the panel is the game's (`AllowsGameKey` passes only Escape).

### The scanner

- `src/Map/Scanner/SettlementScan.cs` (309 lines).
- `RaiderThings()` lists `combat.raidersRO`, `batteringRamsRO`, `catapultsRO` in the Raiders category, with no subcategory. `RaiderName` uses `raider.displayNameTag`. The backend does not see through fog.
- `PlaceThings()` lists `resources.raiderCampsRO` and `raiderCampGuardTowersRO` under Camps.
- `VillagerThings()` lists every villager by name. Soldiers are not apart, and the wounded are not apart.
- Animals: Game, Dangerous (by `AggressiveAnimal`), Livestock.
- `ExplorationThings()` takes only `ExploreFlagResource` from `resourceManager.flags`. Its comment says the game's other flags are combat's.
- `src/Map/Scanner/ObjectsBackend.cs`. `Found.Of(component, subcategory, item)` and `new ObjectsBackend(name, category, source, throughFog)`. A new list is a few lines.
- `src/Map/Scanner/AttentionBackend.cs`. `Problems` is a table of `BuildingWidgetBlackboard` flags. It covers buildings only. A wounded villager, or a soldier with no weapon, is not in it. The same pattern over `UnitWidgetBlackboard` would add them.
- `src/Map/Scanner/ScanBeep.cs`. The scanner's beep is panned, not placed.

### Map modes and the game's mouse

- `src/Map/MapMode.cs`. `MapMode` (`OnEnter`, `OnLeave(MapModeEnd)`, `OnKey(actionKey)`, `OnCursorSpeech`, `OnCancel`) and `MapModes` (`Enter`, `Leave`, `Drop`, `Current`, `Active`). One mode at a time.
- `src/Map/Placement.cs`. `Placement.Tick()` (from line 40) looks for the game's input state each frame and starts the matching `FollowingMode` in `For(state)` (line 71). `FollowingMode` is at line 113: `Follows(StackState)` and `Tick()`.
- States followed today: `Input_Placement` kinds, `Input_MoveWorkArea`, the box tools, `Input_MoveMobileBuilding`, `Input_ExploreMode`.
- Not followed: `Input_SelectRaider`, `Input_SelectVillager`, and whatever state holds selected soldiers. A soldier order mode would be a new `FollowingMode`, with a case in `For` and a lookup in `Tick`.
- `src/Map/MobileMove.cs` is the nearest model for "send it there". It aims the mouse at the cursor's cell and pushes `Mouse0PressedSignal` and `Mouse0ReleasedSignal` inside `GamePointer.Clicking`.
- `src/Map/ExploreFlags.cs:16`. `ExploreMode` handles only explore flags of `Input_ExploreMode`. Combat flags of the same state are left for this slice.
- `src/Map/GamePointer.cs`:
  - `Aim(world)` and `Release()`. Patches `MiscUtilities.ScreenPointToRay` so a ray through the mouse comes straight down on the aimed cell.
  - `Clicking(action)`. Makes `GameManager.pointerIsOverUI` answer no.
  - `Selecting(area, remove, push)`. Patches `TerrainManagerBase.GetHighlightRect_WorldSpace` and `_ScreenSpace`, and `UIObjectSelection.SelectedObjectIsValid`. This is how a box of soldiers could be selected without a drag.
  - `KeyPrefix` answers `Input.GetKey(LeftShift)` as held while removing. Only Left Shift. The game reads Left Control for soldiers at InputManager.cs:221; a held Control would need the same patch.
  - `GetRaiderUnderCursor()` uses a physics raycast with `enemyClickMask`. Whether it goes through `MiscUtilities.ScreenPointToRay`, and so follows `Aim`, needs a check. The orders fork should confirm.
- `src/Map/BoxTools.cs`. `BoxMode`: two corners set with Space, handed to the game as `AreaSelectedSignal`. The model for box-selecting soldiers.
- `src/Map/MapKeys.cs`. `Register(key, labelKey, handler)` for map keys. `RegisterModeKey(key, labelKey)` for keys live only in a mode. Mode keys today: Space place, Enter finish, R and Shift+R rotate, Ctrl+G shape, Shift+Space remove.
- `src/Map/SettlementMap.cs`. `Actions` has the map's keys. Taken on the bare map: arrows with Ctrl and Shift forms, K, 1 to 5, Shift+1 to Shift+4, Space.

### Keys the mod takes from the game

- `src/Map/MapScreen.cs:38`. `ReplacedHotkeys` holds the camera keys, saved camera positions, overlays, the window letters, `ToggleSoldierManagementMenu` (line 47), `ToggleUI`, `ShowDroppedResourceWidgets`, `ToggleFreeBuild`.
- `ToggleUnitWidgets` is not in the list. The game keeps that key unless a mod key sits on it.
- `Blocked()` also denies the game every key of a live mod action whose modifiers are held.
- `src/Overview/WindowKeys.cs`. F8 sends `ToggleSoldierMenuSignal`. The mod's F6 to F9 displace the game's F6 to F9, which select soldiers. The game's stance keys (`SetSelectedSoldierStanceSignal`, InputManager.cs:556-564) and any soldier group keys need a check against the mod's keys. The orders fork owns that.
- `src/Hud/BottomBars.cs:76` names `ToggleSoldierManagementMenu` as "window.military".

### The overview's military tab

- `src/Overview/TownOverviewScreen.cs:58`. The soldier tab is in `Pages`: `w.soldierButtonToggle`, `w.soldierOverview`, `OverviewTab.SOLDIER`.
- `src/Overview/OverviewPages.cs`. `Reader(b, tab, content)` has handlers for storage, crops and professions. It has none for the soldier tab. That page is read by the generic `ViewReader` alone. It likely needs handlers for `UIMilitaryCompanyOverview` and its rows. The buildings fork owns the window's content.

### Events and speech

- `src/Events/Blurbs.cs`. Patches `UIBlurbDisplay.InstantiateNewBlurb` (prefix), `UIRaiderPreparationWarningWindow.Init` (`RaidPostfix`), `UIDirectFeedback.Init`, `UIHintMessage.Initalize`.
- Combat blurbs are already spoken as notifications. A blurb that overwrites one already up is said again only when its title changes. So a fight that goes on is said once.
- `PlaceFields` already has `enemyUnitsInCombat` and `datas`, so a combat blurb has a place for Shift+Home.
- `src/Events/GameEvents.cs`. Event definitions: `Notification`, `Raid` (priority -10), `Feedback` (repeat 2 seconds), `Hint`, `Objective`. `Raise(def, text, detail, place, silent)`. Everything queues; nothing interrupts. Nothing is said for 3 seconds after a load.
- `src/Events/Core/EventPipeline.cs`. Batches 0.25 seconds. Identical lines collapse to one with a count. `EventDef.RepeatSeconds` drops a repeat about the same place.
- `src/Events/Core/EventTypes.cs`. `EventDef(key, group, labelKey, defaultOn, priority, repeatSeconds)`, `EventLine`, `EventPlace`.
- For combat: new `EventDef`s with their own switches (the file's comment says only the mod's own announcements get switches). Candidates: a villager wounded (`VillagerWoundedEvent`), the village attack aware or not (`VillageAttackAwarenessChangedEvent`), a soldier's kill or death. Fights fire fast, so counts and repeat times matter.
- The mod listens to nothing on the game's `EventManager` yet. A grep of `src/` finds one use, a `Raise` in `src/Panels/CompostScreen.cs:95`. A listener for combat must be removed on dispose.
- `src/Hud/TopBar.cs:98`. `Attack()` already reads the game's raid line from `attackAlertPanel` and `attackAlertText`. Combat effectiveness is not read there.
- `src/Screens/Settlement/SettlementRegistration.cs:20`. The raid warning window is a screen: `EventWindowScreen<UIRaiderPreparationWarningWindow>("raidwarning", …)`.

### Audio

- `src/Audio/Cues.cs`. One planar Loadstar space with the listener at its middle. `Fire(id, buffer, gain, pitch, pan)` plays a buffer with a pan from -1 to 1. Ids: Footstep 1, FootstepLayer 2, ScannerBeep 3, Interface 4, HeightTone 5, Warning 6, Ruler 7. A fired id cuts its own last sound.
- Its own comment says: "nothing here is placed in the world". There is no positioned audio in the mod today.
- `src/Audio/Loadstar/Audio.cs` (421 lines). The binding does offer it: `SpaceMode.Spatial`, `SourceDesc` with `Bounds`, `EffectDesc.Distance` with a `DistanceModel`, `EffectDesc.Spatializer`, looping and repeating sources, oscillators and noise. A combat sound placed around the cursor would need a second space, or pan and gain worked out by the mod in the planar one.
- `src/Game/GameSounds.cs`. Plays the game's own clips (`Grid`, `Click`) on the selection panel's `AudioSource`. The way to add a game clip.
- `src/Map/Footsteps.cs`. `Of(cell)` picks the cursor's step sound. It has no sound for a cell with a unit or an enemy on it.
- `src/Map/MapCamera.cs`. `GoTo(cell)` moves the camera to the cursor. The game's 3D unit sounds are heard from the camera, so the cursor already decides what fighting is heard, if those sources are 3D.

## To check live

Numbers that live in assets:

1. Life, armor, damage, range and attack speed of each unit kind: villager, guard, each soldier type, each raider type, ram, catapult, wolf, bear, boar. From `MeleeWeaponData`, `RangedWeaponData`, `ArmorData.itemStats`, `SoldierTypeData` and the prefabs.
2. Training level of each unit kind.
3. `CombatPersona` values of each unit kind.
4. `combatManager.woundedChanceByPopulation` (the curve at a few population sizes) and `woundedTimeBeforeDeath`.
5. `combatManager.veterancyRankKillRequirements`, `veterancyDamageGrantedPerLevel`, `veterancyLifeGrantedPerLevel`.
6. `combatManager.projectileDamageBonusByHeight`.
7. The `happinessManager` combat multiplier curve.
8. Which units have `canBeWounded`. Whether a raider can be wounded.

Sounds:

9. Whether a unit's `AudioSource` is 3D: `spatialBlend`, `minDistance`, `maxDistance`, rolloff. Whether a fight is heard with the camera far away.
10. Whether `meleeAudioDefName` or `rangedAudioDefName` is set on any prefab. Those units attack in silence.
11. Which clips are in `meleeAttackSFX`, `rangedAttackSFX`, the death sounds, `raiderChargeClips`, `companyChargeClips`.
12. Whether the bell has a sound, and what `TownCenter.audioSourcePrefab` plays.
13. What uses `guardTowerSFX`, `batteringRamSFX`, `catapultSFX`, `catapultImpactSFX`.

What the game shows:

14. Which tags are in `UIWidgetMap.unitWidgets`, and which widget prefabs carry `UIVillagerAlertDisplay` with which icons.
15. The default key of `hotkeys.toggleUnitWidgets`, and whether a mod key blocks it.
16. What `UIRaiderInfo` shows for a ram and a catapult, and whether they can be selected at all.
17. What a raider's `WidgetBlackboard.displayName` is, against its `displayNameTag`.
18. What `GetStateString()` gives a soldier in each state: idle, attacking, garrisoned, retreating, wounded.

Through the mod:

19. Enter on a cell with a soldier: which window opens and how it reads.
20. Enter on a cell with a raider: today nothing is offered. Confirm.
21. How the selection screen reads the raider window once one is selected: title, and whether "Health:" and its value join.
22. Whether the cell readout says a raider, a ram, a wolf or a bear on the cell. Code says no for raiders and rams.
23. Whether a wounded villager can still be selected (`CanBeSelectedFlags.Wounded`).
24. How the villager panel reads the gear display and its missing items.
25. How the overview's military tab reads with the generic reader.
26. How a combat blurb is spoken as a fight goes on, and how many lines a raid produces.
27. Whether `GetRaiderUnderCursor` follows `GamePointer.Aim`.
28. Whether the wounded timer really stands still while the village is attack aware.
