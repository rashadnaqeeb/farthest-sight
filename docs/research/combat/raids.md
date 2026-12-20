# The enemy: raids, invading armies, camps, siege engines, ransom, predators

Research for the combat slice (phase 6). Code reading only, game version 1.1.2a (Mono).
Nothing here was run in the game. Every claim comes from `decompiled/Assembly-CSharp` and `~/ff-rig/game-texts/en.tsv`.
File names below are in `decompiled/Assembly-CSharp/` unless a path says otherwise. Line numbers are from the current decompile.

## The short version

- `CombatManager` (reached as `gameManager.combatManager`) owns everything: the schedule, the live lists, the ransom state, the camps.
- A raid is checked once a month. It can only start in months 5 to 9 by default, at least 8 to 16 months after the last one, and at most 2 per 3 years.
- There is no countdown. The only advance notice is a yearly window, "Increased Raider Activity", which warns of new unit kinds up to two years ahead.
- At the moment raiders spawn at the map edge, the game already tells the player: the top bar shows "Raiders are approaching" for 10 seconds, screen-edge arrows point at each group, and a pulsing banner icon appears on the minimap, through fog.
- So direction is known from spawn, and the mod can read it from spawn without showing more than the game shows.
- Count is first stated when a unit is actually seen: the blurb "A party of N raiders is attacking!". Unit kinds are never stated in text; they are only seen.
- Each group gets its own edge point. One raid can come from several sides.
- A raid ends when its last group is depleted (killed, or retreated off the map). Then a rank banner ("Victory", "Pillaged!" and so on) shows for 6 seconds and a "Village Was Raided!" blurb gives the numbers.
- An invading army is a raid whose data is marked `designatedAsInvadingArmy`. It differs in unit names, in the ransom window title, and in data. The code path is the same.
- Ransom: the army walks in, forms up, and 30 seconds later a modal window pauses the game: Pay Them, Attack!, Wait.
- Raider camps are placed at map creation, hidden until explored, garrisoned, and respawn their garrison. Destroying one gives loot and delays raids 8 months.

## Data model

### Static data (ScriptableObjects, values live in assets, not in code)

- `RaiderDifficultyEntry` (`RaiderDifficultyEntry.cs`): one per combat difficulty. Holds `raidGroups` (list of `RaidIncursion`), `monumentRaidGroups`, `minMonthsBetweenSpawns` (default 8), `maxMonthsBetweenSpawns` (default 16), `startingMonthInclusive` and `endingMonthInclusive` (defaults 5 and 9), `numRaidsPerRaidCountLimit` (2) per `numYearsForRaidCountLimit` (3), camp and tower stats.
- `RaidIncursion` (`RaidIncursion.cs`): eligibility wrapper. `yearsPassedToBeConsidered`, `minVillagerCountToBeConsidered`, a villager cap, a cooldown, `chanceForInclusionWeight`, and `raidIncursionSetupData`.
- `RaidIncursionSetupData` (`RaidIncursionSetupData.cs`): the raid itself. `groupEntries`, `spawnRule` (`RaidIncursionSpawnRule`: `SpawnAllGroups`, `RandomlySpawnGroups`, `RaidCampSpawn`), `raidersToSpawnByVillagerPerc` and its multiplier curve, `randomGroupsToSpawnMin` and `Max`, `designatedAsInvadingArmy`, the extortion fields (`chanceToAskForPaymentFirst`, `baseMinGoldPaymentToDemand`, `minGoldPopulationMultiplier`, `percOfGoldToDemandAsPayment`), `raidCampSpawnCount`, `raidCampRaiderRespawnInDaysMin` and `Max` (270 to 360).
- `RaidGroupEntry` to `RaidGroupSetupData` (`RaidGroupSetupData.cs`): one group. Unit entries, `raiderGroupSizeRetreatPerc` (default 0.34), `stolenItemCapacityQuotaModifier` (0.33), battering ram and catapult counts, 3 to 4 raiders released from a destroyed ram.
- `RaidGroupUnitEntry` to `RaidIncursionUnit` (`RaidIncursionUnit.cs`): one unit kind. `localizedDisplayName` (a loc term), `persona` (`RaiderPersona`), `raiderPrefab`, `combatAttributes`, `formationGroupID`.
- `RaiderPersona` (`RaiderPersona.cs`): `hasIntentToAttack`, `hasIntentToSteal`, `eligibleItemNamesToSteal`, score modifiers by building tag, path penalties by tag, `lifePercToRetreatMin` and `Max` (0.2 to 0.3).
- `RankingForEndOfRaid` (`RankingForEndOfRaid.cs`): `rankName` (a loc term), rules, `bannerPrefab`, `SFX`.

### Live objects

- `CombatManager.raidIncursionTrackersRO` (`CombatManager.cs:193`): one `RaidIncursionTracker` per raid in progress. This includes camp garrisons and relic attacks, flagged.
- `RaidIncursionTracker` (`RaidIncursionTracker.cs`): `activeRaiderGroupsRO` (line 12), `depletedRaiderGroupsRO`, `wasSpottedByTown` (16), `isRaidCampIncurson` (sic), `isRelicIncursion`, `triggeredByMonument` (32), `raidIncursionSetupData`, `stealableItems`, `stealableGold` (30).
- `RaiderGroup` (`RaiderGroup.cs`): `groupID`, `raidersRO`, `batteringRamsRO`, `catapultsRO`, `groupSize` (47), `startingGroupSize` (49), `percGroupLeft` (51), `percGroupLeftNotRetreating` (53), `quotaMet` (73), `stolenItemsRO`, `droppedItemsRO`, `raidersKilled` (81), `villagersKilled` (83), `civiliansKilled`, `soldiersKilled` (87), `buildingsDestroyed` (89), `waitingOnRansomResult` (91), `ransomStavedOff` (119), `allUnitsArrivedAtFormation`, `formationArrivalAborted`, `bannerHolder` (170), `hasEnteredCombatWithPlayer` (195), `hasDepleted` (201), `tracker`, `raidGroupSetupData`, `GetAverageEnemyPosition()` (312), `GetClosestEnemyPosition(from, out pos, ignoreDefending)` (353).
- `IRaidUnit` (`IRaidUnit.cs`) is implemented by `Raider`, `BatteringRam` and `Catapult`.
- `Raider` (`Raider.cs`): `displayNameTag` (134, the unit's loc term), `persona`, `raiderGroup`, `defendable`, `defendsRaidCamps`, `isDefender`, `isSpawnedByBatteringRam`, `isDead`, `startingSpawnPoint` (63), `lifePercToRetreat` (196), `wantsToMeetAtFormation`, `raidGroupBanner`, `isRelicAttackingBannerHolder`, `combatComp` (`myTargetDamageable`, `isRetreating`, `lifePercentage`, `hasValidTarget`).
- Flat lists on `CombatManager` (lines 550 to 556): `raidersRO`, `deadRaidersRO`, `batteringRamsRO`, `catapultsRO`. These hold every raider on the map, camp garrisons included.
- `IRaiderDefendable` (`IRaiderDefendable.cs`): things raiders guard. `RaiderCamp`, `RaiderEscortTarget` (a catapult's escort point), and the relic extraction resource.
- Camps: `resourceManager.raiderCampsRO`, towers `resourceManager.raiderCampGuardTowersRO`, last destroyed camp position `resourceManager.locationOfLastRemovedRaidCamp`.
- `CombatManager.villageAttackAwareness` (187): `VillageAttackAwareness`, the game's own "are we under attack" state.

## The life of a raid, in order

### 1. Whether raids exist at all

- `CombatManager.Initialize()` (`CombatManager.cs:1160`, difficulty at 1180): the raid difficulty is `SettingsManager.raiderDifficultyValue`, forced to Easy when `SettingsManager.pacifistMode` or `SettingsManager.cstmDisableRaiderAttacks`.
- `SettingsManager.Difficulty` is Easy, Normal, Hard, VeryHard (`SettingsManager.cs:26`).
- Whether the Easy entry holds any raids is asset data. The start screen text says Pacifist "disables raiding parties, invading armies, and aggressive animals". To check live.
- Camps are only spawned on a new game when not pacifist, raiders not disabled, and raid difficulty is not Easy (`AnimalManager.cs:822`).
- Cheat `SetRaidsEnabled(bool)` exists in `CheatManager`.

### 2. Scheduling

- `OnMonthPassedEvent` (`CombatManager.cs:1512`) calls `MonthPassedRaiderUpdate` (1570).
- A raid is considered only when no second extortion raid is pending and either `forceRaidNextMonth` (724) is set, or all of these hold:
  - `monthsUntilRaidAttacksCanResume` (30) is 0. Destroying a camp sets it.
  - Edge points exist.
  - `monthsPassed - monthsPassedAtLastSpawn >= monthsUntilNextSpawn` (185, starts at 12).
  - The month is inside `startingMonthInclusive..endingMonthInclusive` (defaults 5 to 9).
- Then `RaidLimitAllowsSpawn` (1669): at most 2 raids per 3 years, from `previousRaidDates`.
- Then `GetNextWeightedRaidIncursion` (1522): picks by weight among incursions whose year, villager count, cooldown and cap all pass.
- Then `SpawnRaid` (1689). After it, `RollNewRandomMonthsUntilNextSpawn` (1630) rolls 8 to 16 months.
- Tech effects change this: `GE_RaidSpawnFrequencyMin`, `GE_RaidSpawnFrequencyMax` (months between raids), `GE_RaidRetreatAtGroupPopulation` (the share at which a group retreats).
- All these fields are private or protected. The mod can read them by reflection, but the game shows none of them, so the mod should not speak them.

### 3. Warning and timing

- The only advance warning is `CheckRaiderPreparationWarnings` (`CombatManager.cs:3517`), run on `NewYearEvent`.
  - For each warning entry whose incursion has `yearsPassedToBeConsidered <= year + 2` and has not warned yet, it opens `uiManager.windowManager.raiderPreparationWarningWindow.Init(localizationTag)`.
  - Texts are under "Windows" below. It says a kind of threat is coming, never when.
- At spawn, for a raid that does not ask for ransom, `RaiderGroupSpawnedEvent` is raised per group. That drives three things at once:
  - Top bar alert "Raiders are approaching" for 10 seconds of real time (`UITopBar.OnRaiderGroupSpawned`, `UITopBar.cs:1038`).
  - A screen-edge arrow per group (`UIAttackHUDUI.OnRaiderGroupSpawned`, `UIAttackHUDUI.cs:151`).
  - A minimap banner icon on the group's banner holder, shown even in fog (`Minimap.cs:784`).
- When a unit of the raid first stands on a tile the town currently sees, `RaiderIncursionSpottedEvent` is raised (`RaidIncursionTracker.CheckFoW`, `RaidIncursionTracker.cs:182`, raise at 218). That makes the "sighted" blurb with the count.
- When an attacker comes within 300 metres of the town centre, `VillageAttackAwareness.isVillageAttackAware` turns true: top bar "Your village is under attack", combat music, `UIVisibleOnRaidSpotted` canvases shown.
- Travel time from the edge to the town is not in code as a number. To measure live.

### 4. Spawn point choice

- `CombatManager.CreateEdgePoints()` fills `mapEdgePoints` and `shuffledEdgePoints` (`CombatManager.cs:34` to 36) from `MiscUtilities.GetMapEdgePoints()`.
- Each group goes through `SpawnRaidersFindEdgePoint` (1786), `PerformRaiderEdgePointSearch` (1867, a random shuffled edge point), `SpawnRaidersWithEdgePoint` (1907), then `SpawnRaidGroupAtLocations` (1946).
- `SpawnRaidersWithEdgePoint` picks the group's best target with a persona query and takes spawn points from `MiscUtilities.GetGroupSpawnPoints`, at least `minSpawnDistanceFromVillage` (300, line 68) from the player's things.
- `lastSuccessfulEdgePoint` (54) remembers the last point that worked.
- Each group has its own edge point, so a raid of several groups can arrive from several sides.
- Is the spawn point readable before raiders are seen? Yes.
  - There is no stored "next raid will come from here" before spawn. The point is chosen at spawn.
  - From spawn on: every `Raider.startingSpawnPoint`, every unit's `transform.position`, `RaiderGroup.GetAverageEnemyPosition()`.
  - The game itself reveals direction from spawn (arrows, minimap banner). Speaking direction at spawn matches what a sighted player gets.
  - The game does not reveal the count or the kinds until a unit is seen.

### 5. Groups and unit kinds

- Raid size: `raidersToSpawnByVillagerPerc` times a random curve value times the villager count (`SpawnRaid`, about line 1720). Split between group entries by weight.
- `RandomlySpawnGroups` picks `randomGroupsToSpawnMin..Max` groups instead.
- `SpawnRaidGroupAtLocations` (1946) creates, in order: battering rams, catapults with their escorts, raiders. One raider becomes the banner holder.
- `wantsToMeetAtFormation = !askForRansom`: a normal raid first forms up (`RaiderArriveInFormationSearchEntry`), then the banner plays a sound (`UnitGroupFlag.PlayAudio()`) and they attack.
- Unit kinds and their English names:
  - Raiders: Raider Brawler (`RaiderUnit_Brawler`), Raider Thief (`RaiderUnit_Thief`), Raider Archer (`RaiderUnit_Archer`), Raider Warrior (`RaiderUnit_Warrior`), Raider Pikeman (`RaiderUnit_Pikeman`), Raider Shieldbearer (`RaiderUnit_Armored`), Raider Clansman (`RaiderUnit_Elite`), Raider Horseman (`RaiderUnit_Horseman`), Raider Warmaster (`RaiderUnit_Champion`).
  - Invading army: Invader Footman (`InvaderUnit_Footman`), Invader Pikeman (`InvaderUnit_Pikeman`), Invader Arbalest (`InvaderUnit_Arbalest`), Invader Heavy Infantry (`InvaderUnit_HeavyInfantry`), Invader Champion (`InvaderUnit_Champion`), and `InvaderUnit_Horseman` whose English text is "Raider Heavy Cavalry" (the game's own slip).
  - Siege: Battering Ram (`UnitWidgetDisplayName_BatteringRam`), Catapult (`SoldierType_Catapult`; no `UnitWidgetDisplayName` term for it was found).
- A raider's name: `Raider.displayNameTag` (134) returns `raiderUnitData.localizedDisplayName`. The widget uses the same term with `nameNeedsTranslation` (659).
- `BatteringRam.cs`: `gameObject.name = "Battering Ram"`, `widgetBlackboard.metaID = "BatteringRam"`, `CombatAttributeFlags.Siege`, `hasApproachedFirstTarget`. It carries inactive raiders that come out when it is destroyed (`isSpawnedByBatteringRam`).
- `Catapult.cs`: `gameObject.name = "Catapult"`, `metaID = "Catapult"`, `minimumRange = 50f`. `SetCowtapultEnabled` is a joke cheat.
- The mod's scanner already lists `raidersRO`, `batteringRamsRO` and `catapultsRO` (`src/Map/Scanner/SettlementScan.cs:253`), raiders by `displayNameTag`. It does not filter by fog. See "What the game hides".

### 6. Target picking

- Each unit kind has its own candidate list on `CombatManager`: `raiderFocusedDamageables`, `batteringRamFocusedDamageables`, `catapultFocusedDamageables`.
- `raiderFocusBlockedTags` is `{"Gate", "Wall"}` (221): plain raiders do not pick gates and walls as focus targets. Rams and catapults do.
- A raider's tasks are set in `Raider.SetupSearchEntries` (424): retreat (priority 10), ransom rally, arrive in formation, `AttackAnyPossibleTargetSearchEntry`, defend target, despawn.
- Scoring is in `Raider.PerformCombatQuery` (885) with the persona: attack or steal intent, scores by building tag, path penalties, a penalty for buildings covered by defences (`defensesWithinRadiusPenaltyMultiplier`).
- The current target of any unit is `combatComp.myTargetDamageable`. It can be read live.
- Raiders call for help within `raiderCallForHelpDistance` (50), at most `maxNumRaidersToRespondForHelp` (5).
- The damage model and the info window for an enemy unit belong to another fork.

### 7. Ransom

- Rolled inside `SpawnRaid` (`CombatManager.cs:1695`): `chanceToAskForPaymentFirst` against a random number.
- Gold demanded (1701): the larger of `baseMinGoldPaymentToDemand + minGoldPopulationMultiplier × villagers` and `(unused gold + gold in trading posts) × percOfGoldToDemandAsPayment`. Stored in `goldForRansomPayment`.
- `isInvadingArmyMostRecentRansomRequest` is set from `designatedAsInvadingArmy`. `secondExtortionRaidData` is set to the same raid data.
- The groups spawn with `waitingOnRansomResult = true`. No `RaiderGroupSpawnedEvent` is raised, so no "Raiders are approaching" and no arrows.
- They walk toward a target (`RallyForRansomRequestSearchEntry.cs`). Once a unit has been on a visible tile for 6 seconds, the group forms up where it stands (`RallyForRansomSubTask.cs`, `timeVisibleTillStopping = 6f`).
- 30 seconds after arriving in formation (`WaitForRansomSubTask.cs:44`, `timeToWaitToAskForRansom = 30f`) a unit calls `combatManager.AskForRansom(gameObject)` (`CombatManager.cs:2491`).
- `AskForRansom` sets `ransomDemandedWaitingOnDecision`, raises `AskForRansomEvent`, and moves the camera to that unit.
- `UIBlurbDisplay.OnAskForRansomEvent` (`UIBlurbDisplay.cs:313`) opens `uiManager.windowManager.ransomEventWindow` (`UIRansomEvent`). `Input_RansomRequest` pauses the game, turns the speed controls off and swallows pause and speed keys.
- The three buttons (`UIRansomEvent.cs`):
  - Pay Them: `ClickAcceptRansom` calls `ApplyRansomDecision(true)` (`CombatManager.cs:2532`). A one-time Extortion expense in gold. Groups get `ransomStavedOff = true` and leave. The second raid is cancelled. Disabled unless unused gold is at least the demand.
  - Attack!: `ClickDenyRansom` calls `ApplyRansomDecision(false)` and `CancelSecondRaid()`. `audioManager.PlayRaiderCharge()` plays and they attack. Hidden in wait mode.
  - Wait: `ClickWait` calls `WaitOnRansomDecision()` (2506). Shown only in wait mode or while a second raid is pending.
- What Wait does: raises `RansomWaitClickedEvent`; the army in front of the town gets `ransomStavedOff = true` and walks away; the clock keeps running.
  - `UIBlurbDisplay.OnRansomWaitClicked` (749) sets `ransomWindowWaitMode` and shows a critical blurb. Clicking it reopens the window, where the player can still pay.
  - The clock is `timeToWaitForRansomDecision`, 1800 seconds of game time (`CombatManager.cs:421`), read with `GetTimeLeftToMakeDecision()` (3037). The window shows it as months: seconds / `timeManager.SECONDS_PER_DAY` / 30, rounded up.
  - `CheckRansomStatus` (3042), run each day: with 30 seconds or less left, it spawns the same raid again. This one asks for ransom again, and now the window has no Wait: pay or fight. The text changes to "You must pay {0} gold to the invaders or they will attack."
- The gold amount is fixed at the first demand and is not worked out again for the return.
- Cheat `ShowRansomUI` only raises `AskForRansomEvent`. It opens the window without an army.

### 8. Looting

- `RaidIncursionTracker` works out `stealableItems` and `stealableGold` for the raid.
- A raider with steal intent goes into a storage building. While inside it is `invisible` (`Raider.cs:972`, cleared at 977).
- `Raider.AddStolenItem` (676) raises `ItemStolenEvent(raiderThatStoleTheItem, raiderGroup, itemStolen, objStolenFrom)` (685) and adds to `RaiderGroup.stolenItemsRO`.
- When a group's stolen amount reaches its quota (`stolenItemCapacityQuotaModifier`), `RaiderGroup.quotaMet` turns true and its raiders want to retreat.
- A raider killed while carrying loot drops it on the ground (`Raider.OnDeath`), counted in `droppedItemsRO`.
- 40 percent of spotted raids of 8 or more give one raider a relic (`ReligionManager`, grep only). Killing that raider opens the relic window with `UIRelicEventWindow_Description_RelicFromRaider`.

### 9. Retreat

- One raider retreats (`RaiderRetreatSearchEntry.WantsToRetreat`) when: its life share is at or under `lifePercToRetreat`, or its group's `quotaMet`, or the group's not-retreating share is at or under `raiderGroupSizeRetreatPerc` (default 0.34), or `ransomStavedOff`.
- A retreating raider walks back to `startingSpawnPoint` and is removed there (`RaiderDespawnSearchEntry.cs`).
- `combatComp.isRetreating` is readable per unit. `RaiderGroup.percGroupLeftNotRetreating` per group.
- `OnDayPassedEvent` (`CombatManager.cs:1270`) raises `RaidRetreatingDetectedEvent(tracker)` once when every active group of a raid has `percGroupLeftNotRetreating <= 0` (about line 1360). Trackers already announced are kept in `retreatingRaids` (195).
- Nothing in the game listens to it usefully: `UITopBar.OnRaidRetreating` (`UITopBar.cs:644`) exists but is never subscribed. The mod could use the event for a "raiders are retreating" line. The game's own wording exists: "{0:N0} raiders are retreating!" (`Blurb_Combat_EnemyRetreating_Raider_Entry_C`).
- The edge arrows go away for a group once `percGroupLeftNotRetreating <= 0.9` (`UIAttackHUDUI.cs:122`).

### 10. End and summary

- A group is depleted when its not-retreating share is at or under the retreat share, or it is empty: `RaiderGroupDepletedEvent(raiderGroup)` (`RaiderGroup.cs:452`, 483).
- `CombatManager.RetreatDepletionCheck` (3693) calls `tracker.DepleteAllRaiders()` (`RaidIncursionTracker.cs:125`). `OnRaiderGroupDepleted` (2378) removes the tracker.
- When the last group of a tracker depletes: `RaiderIncursionDepletedEvent(raiderGroupsRO, isFromRaidCamp, isRelicAttacker, isFromMonument)` (`RaidIncursionTracker.cs:118`, 134).
- Note the timing: this is raised when the survivors have turned to flee, not when the last one has left the map. Raiders can still be walking out.
- Two things answer it:
  - `UIBlurbDisplay.OnRaiderIncursionDepleted` (`UIBlurbDisplay.cs:1357`): the "Village Was Raided!" blurb (`PostRaidBlurbContainer`, type `Settlement_Raid_End`). None if the ransom was paid, or for a camp or relic incursion.
  - `UITopBar.OnRaidDepleted` (`UITopBar.cs:623`): 5 seconds of real time later, `DisplayRank` (661) shows the rank banner prefab for 6 seconds with a sound and raises `RankShownToPlayerEvent(rank)`, then `RankShownToPlayerEndedEvent`. `GetHighestRank` (711) evaluates `combatManager.endOfRaidRanksRO`. No rank if the ransom was paid, or if nothing happened (no civilians killed, no raiders killed, nothing stolen).
- Rank names: Flawless Victory, Resounding Victory, Major Victory, Victory, Pyrrhic Victory, Pillaged! (`EndOfRaidBanner_Robbed`), Significant Losses (`EndOfRaidBanner_Defeat`), Major Losses (`EndOfRaidBanner_MajorDefeat`), Crushing Defeat, Massacre. Terms are `EndOfRaidBanner_` plus FlawlessVictory, ResoundingVictory, MajorVictory, Victory, PyrrhicVictory, Robbed, Defeat, MajorDefeat, CrushingDefeat, Massacre.
- The numbers behind the summary are all on the groups in the event: `startingGroupSize`, `raidersKilled`, `villagersKilled`, `civiliansKilled`, `soldiersKilled`, `buildingsDestroyed`, `stolenItemsRO`, `droppedItemsRO`.
- A dead raider's body stays 60 seconds, then `RaiderDestroyedEvent`.

## An invading army

- Same code path as a raid. The differences:
  - The raid data has `designatedAsInvadingArmy`. `CombatManager.currentSpawnIsInvadingArmy` is set while it spawns.
  - Its unit entries use the `InvaderUnit_*` names.
  - The ransom window title is "An Invading Army Demands Payment" instead of "Invaders Demand Payment", with a different background image. The body text is the same in English for both.
  - The wait blurb uses `invadingArmyBlurbPrefab` instead of `raiderRansomBlurbPrefab`.
  - The info window of a unit uses `UIRaiderUnit_InvadingArmy_Desc` instead of `UIRaiderUnit_Raider_Desc` (another fork's topic).
- The difficulty text says armies come from Normal up ("The Invading Armies of local Lords may demand a payment for settling on their lands, lest your settlement be razed").
- Which difficulty entries hold army incursions, from which year, and their ransom chance, are asset data. To read live.
- `InvadingArmyBlurbContainer` and `RaidingPartyBlurbContainer` are never constructed. `BlurbType.Settlement_Raid_Begin` ("Raiders Approaching" in the settings list) is never used. Dead code.

## The military monument's taunt

- `UISubWidgetMonumentControls` (line 165) calls `combatManager.SpawnMonumentRaiders()` (`CombatManager.cs:1595`).
- It picks from `raiderDifficulty.monumentRaidGroups`, spawns a raid with `tracker.triggeredByMonument = true`, adds `monthsBetweenTaunts × 30` to `tauntDaysRemaining` (586), and resets the normal raid clock.
- Strings: "Taunt Raiders" (`MilitaryMonument_TauntBtnText`), "Raid Size:" (`MilitaryMonument_RaidSize`), "Victories:" (`MilitaryMonument_Victories`), "Cooldown:" (`MilitaryMonument_Cooldown`), "{0} Days" (`MilitaryMonument_CooldownDays`), "Enemies are targeting the town, taunting is temporarily disabled" (`MilitaryMonument_RaiderSpawnActive`).
- The monument's window belongs to the military buildings fork.

## Relic excavation attacks

- `CombatManager.OnDayPassedEvent` (1270): a `RelicExtractionResource` with `isNoticedByRaiders` draws 2 to 4 raiders (`SpawnRaidersAtDirection`), tracker flagged `isRelicIncursion`.
- `isNoticedByRaiders` needs: not pacifist, raiders not disabled, raid difficulty not Normal (as written at `RelicExtractionResource.cs:288`; the rest of that line was not read).
- These raiders guard the site as an `IRaiderDefendable`. Their banner uses `relicRaidBannerMapIcon` on the minimap.
- The top bar says "Your relic excavation site is under attack" (`UITopBar_ExcavationAttackAlertDescription`).
- They make no "sighted" blurb and no end-of-raid blurb.

## Raider camps

### Placement

- `CombatManager.SpawnRaidCamps` (2613), called once on a new game from `AnimalManager.OnGameInitializedEvent` (`AnimalManager.cs:822`).
- `_numCampsToSpawn = 12` on a large map, divided by 1.3333 on medium and by 2 on small. Grid `raiderCampSpawnGridSize = 64`. No camp within `distFromStartZoneToBlockRaidCamps = 250` of the start.
- `EstablishRaidCampBase` (2713): the camp farthest from the start becomes the large camp (`RaiderCamp.isLargeCamp`, private, `RaiderCamp.cs:57`).
- Each camp has guard towers (`RaiderGuardTower`, `associatedRaiderCamp`).
- Placing the town centre near one warns: "Warning: Raider Camp Nearby" (`TownCenterPlacement_RaiderCampNearby_Text`) and "Warning: scouts report that raiders have established a camp nearby!\n\nAre you sure you want to place your Town Center at this location?" (`TownCenterPlacement_RaiderCampWarning_Text`). Distance `_warningDistanceRaidCampFromTC = 120`. The mod's placement code already reads this.

### Live

- `RaiderCamp` (`RaiderCamp.cs`) is a `RaiderBuilding`, a `Resource` with a `CombatComponent`. `raidersRO`, `raiderCapacityProportion` (104), `respawnTime` (128), `activeIncursionSetupData`, `isActive`, private `guardTowers`.
- Names: camp "Raider Encampment" (`ResourceInfo_Title_RaiderCamp`), description `ResourceInfo_Description_RaiderCamp`, metaID "RaiderCamp". Tower "Raider Lookout Tower" (`ResourceInfo_Title_RaiderGuardTower`), description `ResourceInfo_Description_RaiderGuardTower`, metaID "RaidCampGuardTower".
- Hidden until explored: `CombatManager.Update` (2812) keeps camp raiders, towers and camps inactive while their position is not explored (`FOWSystem.IsExplored`).
- Garrison: `RaiderCamp.SpawnRaiders()` (505) makes a tracker with `isRaidCampIncurson = true`. Garrison raiders have `defendsRaidCamps` and guard, they do not march on the town.
- Ranges: search `_raidCampRaiderSearchRange = 70`, chase `_raidCampRaiderChaseRange = 100`.
- Respawn: when `Time.time > respawnTime` and the garrison share is at or under 0.75, a new garrison spawns. The timer is 270 to 360 days.
- Healing: camps heal 1 per second and towers 0.2 after `_daysCampIsOutOfCombatBeforeHealBegins = 75` days out of combat.
- Camp-assist raiders joining a spotted raid (`OnIncursionSpotted`, 1394) are switched off: static `spawnAssistRaiders` is false.
- Minimap: `POIType.RaidCamp`, toggle "Show/Hide Raid Camps" (`Minimap_POI_RaidCamps`). Shown only once explored.

### Notifications

- A villager hit by a camp raider, a tower or the camp makes the blurb "A raid camp has attacked your villagers!" (`Blurb_RaidCamp_Title`, definition `uiAssetMap.raiderCampBlurb`, consolidation id "raiderCamp") in `UIBlurbDisplay.OnVillagerAttackedEvent` (1579).
- Camp incursions make no "sighted" blurb, no end blurb and no rank.

### Destroyed

- `RaiderCamp.OnDeath` raises `RaiderCampDestroyedEvent(camp)` (740).
- `OnDestroy` runs `SpawnSomethingGoooood` (602): gold (600 to 900) and items dropped on the ground, a 6 percent relic chance, a knowledge tome at 0.6 probability, then `combatManager.StifleRaidAttacks(numMonthsToStifleRaidsAfterCampDestroyed)` (607) and `combatManager.ReportRewards(...)` (694).
- `ReportRewards` (`CombatManager.cs:2795`) opens `uiManager.windowManager.enemyDefeatedEventWindow`.
- A game oddity: the code always stifles raids for the small value, 8 months, even for the large camp. The window text shows 12 for the large camp.
- Surviving garrison raiders `AbandonDefendable`.
- `combatManager.raiderCampsDestroyed` counts them. `Monitor_RaidCampDestroyed` is an achievement watcher only.

## Dangerous animals

- `AggressiveAnimal` (`AggressiveAnimal.cs`) is the base of `Wolf`, `Bear` and `Boar`. State `AggressiveAnimalState`: Idle, WanderOnly, Active.
- Live lists: `animalManager.allSpawnedAnimalsRO`, `animalManager.boarsRO`, dens in `animalManager` (`AnimalDen`, `spawnedAnimalsRO`).
- Names: Wolf (`ResourceInfo_Title_Wolf`), Bear (`ResourceInfo_Title_Bear`), Boar (`ResourceInfo_Title_Boar`), with `ResourceInfo_Description_*`. Group widget names: Wolves, Bear, Boar (`UnitWidgetDisplayName_*`).
- Dens (`AnimalDen.cs:194` on): a wolf den uses the Wolf title and metaID "WolfDen"; a boar spawn uses "Boar Sighted!" (`UIWidget_BoarSpawn`) and metaID "BoarDen"; a bear den uses the Bear title. Minimap toggle "Show/Hide Wolf Dens" (`Minimap_POI_WolfDens`).
- Fog: each animal swaps its team by visibility (`OnIsVisibleFromFOWUpdated`): `wolfTeamDefinition` when seen, `wolfTeamDefinitionInFOW` when not. Same for bear and boar. So the town's units do not target animals they cannot see.
- Behaviour:
  - Wolf: attacks any target, eats carcasses, wanders up to 80 from its den. Gates block it.
  - Bear: also `IThief`. It rummages in storage buildings. Has a retreat entry.
  - Boar: attacks what comes too close (`animalManager.distToBoarToBeConsideredTooClose`), flees otherwise, eats crops.
- Events (all on `EventManager`):
  - `AggressiveAnimalTargetedVillagerEvent(aggressiveAnimal, villagerTargeted)`, `...TargetedBuildingEvent(buildingTargeted)`, `...TargetedLivestockEvent(livestockTargeted)`, `...TargetedPetEvent(petTargeted)`.
  - `AggressiveAnimalClearedTargetEvent`, `AggressiveAnimalBeganFleeingEvent`, `AggressiveAnimalStoppedFleeingEvent`, `AggressiveAnimalKilledEvent(aggressiveAnimal, assailtant)` (sic).
  - `WolfDiedEvent`, `BearDiedEvent`, `BoarDiedEvent`, `WolfDenDestroyedByVillagersEvent()`.
- Blurb: `UIBlurbDisplay` handlers at 1284 to 1316 feed one `PredatorCombatBlurbContainer` (id "predator", definition `uiAssetMap.predatorCombatBlurb`), title "Predators are attacking!".
- Predators do not set the village attack alert: `VillageAttackAwareness` has wolves and bears switched off and counts raiders only.
- Off when `pacifistMode` or `cstmDisableAnimalAttacks` (`AnimalManager.cs:1587`, 2497).

## What can be read live

- Raids in progress: `combatManager.raidIncursionTrackersRO`. Skip or label those with `isRaidCampIncurson` or `isRelicIncursion`.
- Per raid: `wasSpottedByTown`, `triggeredByMonument`, `raidIncursionSetupData.designatedAsInvadingArmy`, active and depleted groups.
- Per group: size now and at start, share left, share not retreating, loot taken and dropped, kills both ways, buildings destroyed, ransom flags, formation flags, banner holder, average position, closest unit to a point.
- Per unit: name term, position, `combatComp.myTargetDamageable`, `isRetreating`, `lifePercentage`, `hasValidTarget`, `isDead`, group, spawn point.
- Siege engines: `group.batteringRamsRO`, `group.catapultsRO`, or the flat lists.
- Ransom: `ransomDemandedWaitingOnDecision`, `goldForRansomPayment`, `GetTimeLeftToMakeDecision()`, `secondExtortionRaidData != null` (a return is pending), `ransomWindowWaitMode`, `isInvadingArmyMostRecentRansomRequest`.
- Alert state: `combatManager.villageAttackAwareness.isVillageAttackAware`, `selectableAttackerObjects` (attackers within 300 metres of the town centre, `VillageAttackAwareness.cs:9`, 23), `SelectNextAttacker()` (216). The list is rebuilt every 3 seconds of real time.
- Totals: `killedRaiders`, `raiderCampsDestroyed`, `monumentVictoryCount`, `tauntDaysRemaining`.
- Camps: `resourceManager.raiderCampsRO` with `raidersRO`, `raiderCapacityProportion`, health through the combat component.
- Animals: `animalManager.allSpawnedAnimalsRO`, each with `combatComp` as above and `fowRendererComp.isVisible`.
- Fog: `FOWSystem.instance.IsVisible(pos)` (seen now) and `IsExplored(pos)` (seen once).
- All of these are plain public members. The schedule fields are not, and are not shown by the game.

## What the game hides, and what it does not

- Hidden: when the next raid will come. Which raid it will be. Its size before spawn.
- Hidden until seen: how many raiders there are and of what kinds. A raider standing in fog is not drawn.
- Not hidden: that a raid has spawned (top bar, 10 seconds). The direction of each group (arrows). The banner holder's position on the minimap, through fog (`isInFoW = false`).
- Hidden: camps, towers and garrisons on unexplored ground. They are inactive objects until explored.
- Hidden: a thief inside a building (`invisible`).
- For the mod's scanner, this means: a raider on a tile that is not `IsVisible` should not be listed by name and kind. The group's direction and distance, from the banner holder, can be given from spawn. The count can be given once `wasSpottedByTown`, since the game's blurb gives it then (the sum of `startingGroupSize`).
- One doubt: the settings tooltip says the arrows need the Spotters tech, and the tech's text says "Incoming raiders are now marked on the minimap". No tech gate was found in code: `Minimap.LoadToggles` ends with `SetRaidBannersEnabled(true)` (`Minimap.cs:657`), and the arrows depend only on the setting. To check live whether arrows and banners show without Spotters.

## Notifications, windows and HUD

### Top bar attack alert

- `UITopBar.attackAlertPanel` with `attackAlertText`. Live text, plus a panel.
- "Raiders are approaching" (`UITopBar_EarlyAttackAlertDescription`): on `RaiderGroupSpawnedEvent`, for `earlyAttackAlertDuration` = 10 seconds of real time (`UITopBar.cs:1038`).
- "Your village is under attack" (`UITopBar_AttackAlertDescription`): while `isVillageAttackAware` (`UITopBar.cs:1045`).
- "Your relic excavation site is under attack" (`UITopBar_ExcavationAttackAlertDescription`): same handler, for relic attacks.
- Clicking the panel calls `UITopBar.SelectNextAttacker()` (1897): the camera goes to the next known attacker. This is the game's own "take me to the enemy".

### Screen-edge arrows

- `UIAttackHUDUI`. Icon only, no text. One arrow per group, at the screen edge, pointing from the camera centre to the group's closest unit that is not defending.
- Made on `RaiderGroupSpawnedEvent` (151) and `RaiderIncursionSpottedEvent` (161). Removed on `RaiderIncursionDepletedEvent` (180).
- Hidden while the group waits on ransom, has been paid, or has `percGroupLeftNotRetreating <= 0.9`.
- Setting: `SettingsManager.showRaiderArrowIndicators`, "Show Raider Attack Indicators" (`StartScreen_Settings_ShowRaiderArrowIndicators_Label`).

### Minimap

- `POIType.RaidBanner`: icon on each group's banner holder, pulsing, priority 99, shown through fog. Icon `raidBannerMapIcon` or `relicRaidBannerMapIcon`. Added on `BannerHolderAddedEvent`, removed on `BannerHolderRemovedEvent`.
- `POIType.RaidCamp` and `POIType.WolfDen`: icons once explored.
- Icons only, no text.

### World markers

- The group banner (`UnitGroupFlag`) carried by the banner holder. It plays a sound when the group has formed up.
- Raider highlight: `combatManager.raidersAreHighlighted` (726, PlayerPrefs "RaiderHighlighting"), `HighlightAllRaiders(bool)` (3752), button `UIToggleRaidHighlight`, setting "Highlight Raiders" (`CombatSettings_HighlightRaiders`). Colour only.
- Wolves highlight red when selected.
- `UIVisibleOnRaidSpotted`: canvases shown only while attack aware. Which controls sit on them is prefab data. To check live.

### Sound

- `MusicManager` switches to `combatAudioDef` while attack aware.
- `AudioManager.PlayRaiderCharge()` (356) when ransom is refused.
- The rank banner has its own `SFX`.

### Blurbs

All go through `UIBlurbDisplay.InstantiateNewBlurb`, which the mod already patches. Each is gated by `SettingsManager.GetBlurbSetting(BlurbType)`. A blurb is text (title and description) with an icon.

- Raid blurb. One per raid, updated in place.
  - Made by `OnRaiderIncursionSpotted` (`UIBlurbDisplay.cs:1459`). Skips relic and camp incursions. `RaiderCombatBlurbContainer`, type `CombatTargetSighted_Raider`, consolidation id "raider" plus the tracker's hash, definition `uiAssetMap.raiderCombatBlurb`.
  - Title "The village is being raided!" (`Blurb_Combat_Raid_Title`). Description `Blurb_Combat_Raid_Desc` = "{1}", a text built by `CombatBlurbContainer.UpdateArgs` from these lines as things happen:
    - "1 raider has been sighted!" / "A party of {0:N0} raiders is attacking!" (`Blurb_Combat_EnemySighted_Raider_Entry`, `_C`). The number is the sum of `startingGroupSize`.
    - "A raider is retreating!" / "{0:N0} raiders are retreating!" (`Blurb_Combat_EnemyRetreating_Raider_Entry`)
    - "1 raider is attacking villagers!" / "{0:N0} raiders are attacking villagers!" (`Blurb_Combat_VillagerAttacked_Raider_Entry`)
    - "1 raider is damaging buildings!" / "{0:N0} raiders are damaging buildings!" (`Blurb_Combat_BuildingAttacked_Raider_Entry`)
    - "1 raider is attempting to breach the walls!" / "{0:N0} raiders are attempting to breach the walls!" (`Blurb_Combat_WallAttacked_Raider_Entry`)
    - "1 villager is fighting raiders!" / "{0:N0} Villagers are attacking raiders!" (`Blurb_Combat_VillagerAttacking_Raider_Entry`)
    - "1 raider has been killed!" / "{0:N0} raiders have been killed!" (`Blurb_Combat_EnemyKilled_Raider_Entry`)
    - "1 villager has been killed in combat!" / "{0:N0} villagers have been killed in combat!" (`Blurb_Combat_DeadVillagers_Entry`)
  - `hasDynamicArgs` is true. The text changes after the blurb is made. The mod's hook sees the creation; whether it sees the updates is to check.
  - Clicking it cycles the camera through visible raiders with `inputManager.SelectRaider(raider, shouldFocus: true, shouldFollow: false)` (`InputManager.cs:741`), or looks at the attacked structure.
  - Fed by `OnRaiderDied` (1324, type `EnemyKilled_Raider`), `OnBuildingAttackedEvent` (1505, type `Building_Attacked`), `OnVillagerAttackedEvent` (1579).
  - A game oddity: a villager hit by an ordinary raid's raider adds nothing through `OnVillagerAttackedEvent`. Only camp raiders, towers and camps (the camp blurb) and rams and catapults (the raid blurb) do.
- Predator blurb. Title "Predators are attacking!" (`Blurb_Combat_Predator_Title`), description "{1}" built the same way from the `_Predator_Entry` lines:
  - "1 predator has been sighted!" / "{0:N0} predators have been sighted!"
  - "A predator has been chased away!" / "{0:N0} predators have been chased away!"
  - "1 predator is attacking villagers!" / "{0:N0} predators are attacking villagers!"
  - "1 predator is attacking buildings!" / "{0:N0} predators are attacking buildings!"
  - "1 Predator is attacking livestock!" / "{0:N0} Predators are attacking livestock!"
  - "1 villager is fighting predators!" / "{0:N0} Villagers are attacking predators!"
  - "1 predator has been killed!" / "{0:N0} predators have been killed!"
  - Types `Combat_Predator`, `CombatTargetSighted_Predator`, `EnemyKilled_Predator`.
- Camp blurb. "A raid camp has attacked your villagers!" (`Blurb_RaidCamp_Title`). Its description tag is in the asset. To check live.
- Raid finished blurb. Title "Village Was Raided!" (`Blurb_RaidFinished_Title`). Description `Blurb_RaidFinished_Desc01`: "Raid Size: {0}\nRaiders killed {1}\nVillagers killed: {2}\nStructures destroyed: {3}\n\nItems pillaged: {4}\n\nTrain guards and build towers to help fend off raiders and thieves from your town. Walls and gates are another valuable defensive measure, since guards alone may not always be enough." With "None" (`Blurb_RaidFinished_NoItemsLost`) when nothing was taken. Definition `uiAssetMap.raidFinishedBlurb`.
- Ransom wait blurb. `OnRansomWaitClicked` (749). A critical blurb, definition `invadingArmyBlurb`, prefab `invadingArmyBlurbPrefab` or `raiderRansomBlurbPrefab`, with empty title strings. It is an icon that reopens the ransom window. The mod will have to name it itself, from the window's title.
- Livestock killed: `OnLivestockDiedByCombatEvent` (2033). "Livestock Animal Was Killed!", "Dog Was Killed!", "Cat Was Killed!" with their descriptions (`Blurb_LivestockAnimalCombat_*`, `Blurb_DogCombat_*`, `Blurb_CatCombat_*`).
- Villager deaths (the death blurbs belong to the damage fork, listed here for the wording): "Villager Slain By Raiders!" (`Blurb_Death_Raider_Title`), "Villager Killed by Predators!" (`Blurb_Death_Predator_Title`), "Villager Slain!" (`Blurb_Death_Combat_Title`), "Villager Died from Wounds!" (`Blurb_Death_Wounds_Title`), each with `_C` forms and descriptions.
- Strings that exist but whose use was not traced to a live code path: `Blurb_FoundRaiderTarget_*` ("Raider Sighted!", "A raider has been sighted near the borders of the village! Sound the alarm!"), `Blurb_FoundPredatorTarget_*` ("Predator Sighted!"), `Blurb_FoundCombatTarget_*` ("Enemy Sighted!"), `Blurb_VillagerWasAttacked_*` ("Raiders are Attacking!", "One of your villagers was attacked by raiders."), `Blurb_VillagerWasAttackedByPredator_*`, `Blurb_BuildingAttacked_*` ("Building Attacked!", "The {0} has been damaged in the recent attack!"). They may be the title and description tags inside the blurb definition assets. To check live.
- Blurb settings names (`BlurbType_*`): Raider Sighted, Raider Attack, Predator Sighted, Predator Attack, Raid Finished, Raiders Approaching (unused), Building Attacked, Villager Attacked, Villager Killed By Raider, Villager Killed By Predator, Villager Died In Combat, Livestock Killed In Combat, Combat Target Sighted.

### Windows

- Increased Raider Activity. `UIRaiderPreparationWarningWindow`. Title `UIRaiderPreparationWarningWindow_Title`, one text, an OK button (`ButtonText_OK`). `Init(windowTextTag)` at line 31. It closes itself when the game is not paused. Texts:
  - `_FirstRaid`: "Hostile bands of raiders have been spotted roaming the outskirts of your lands. Be prepared in case they attack the settlement!"
  - `_BatteringRam`: "Scouts have reported unusual raider activity amassing on your borders. The enemy is preparing to besiege your settlement with battering rams capable of withstanding arrow fire. Make preparations while you can!"
  - `_Catapult`: "There is word of a new siege weapon being constructed by the raiders. These catapults will make short work of your defenses if not promptly dealt with after they arrive. It would be prudent to rally your forces for such an attack."
  - `_Champion`: "Recent raider activity in the area suggests that powerful champions are gathering in significant numbers. These armored brutes wield fierce weapons and brandish shields, making them a formidable foe your people have not yet had to contend with."
- Ransom. `UIRansomEvent` (a `UIModalWindow`), `uiManager.windowManager.ransomEventWindow`.
  - Titles: "An Invading Army Demands Payment" (`UIRansomEventWindow_Title`), "Invaders Demand Payment" (`UIRansomEventWindow_RaidersTitle`).
  - Text, rewritten every frame in `Update`: "You have {0} months left to pay {1} gold to the invaders or they will attack." (`_WindowText`, `_RaidersWindowText`) while waiting is possible; "You must pay {0} gold to the invaders or they will attack." (`_ReturnWindowText`, `_RaidersReturnWindowText`) otherwise.
  - Buttons: `acceptButton` "Pay Them" (`_AcceptButtonText`), `denyButton` "Attack!" (`_AttackButtonText`), `waitButton` "Wait" (`_WaitButtonText`). Accept is not interactable without enough unused gold. The window does not say why; the mod should.
  - The months figure changes as time passes only in wait mode, when the game runs. Read it live, do not track it.
- Raider Encampment Defeated. `UIEnemyDefeatedEvent`, `uiManager.windowManager.enemyDefeatedEventWindow`.
  - Title "Raider Encampment Defeated!" (`UIEnemyDefeatedEvent_Title_RaiderCampDefeated`).
  - Description "A raider encampment has been conquered. In addition to the spoils of war, future raider activity has been delayed for the next {0} months as they recover from this defeat." with 8 or 12.
  - "Loot Acquired:" (`UIEnemyDefeatedEvent_LootLabel`), then entries (`UIEnemyDefeatedEventEntry`) that are an icon and a count. The item's name is only in a tooltip (`GenericTooltipDataProvider.toolTipRowKeyNames`). The mod must read the name from the entry's data.
  - Buttons OK and Find. Find looks at `resourceManager.locationOfLastRemovedRaidCamp`.
  - On close it may open the relic window ("Rare spoils were obtained from a defeated enemy camp! A new {0} {1} has been acquired:", `UIRelicEventWindow_Description_RelicFromRaidCamp`) and adds a knowledge point for a tome.
- Rank banner. Not a window: a prefab shown on the top bar for 6 seconds. Whether its words are live text or painted art is to check. `RankShownToPlayerEvent(rank)` carries the rank, and `rank.rankName` is the term, so the mod can speak it either way.

## EventManager events and their payloads

Raids:

- `RaiderGroupSpawnedEvent(raiderGroup)`. At spawn. Not raised for ransom raids.
- `RaiderIncursionSpottedEvent(raiderGroupsRO, tracker)`. First time a unit is on a visible tile.
- `RaidRetreatingDetectedEvent(tracker)`. Every group of the raid has turned to flee.
- `RaiderGroupDepletedEvent(raiderGroup)`.
- `RaiderIncursionDepletedEvent(raiderGroupsRO, isFromRaidCamp, isRelicAttacker, isFromMonument)`. The raid is over.
- `RaiderDiedEvent(raider, causeOfDeathObj, tracker, raidGroup)`, `RaiderDestroyedEvent(raider)`.
- `ItemStolenEvent(raiderThatStoleTheItem, raiderGroup, itemStolen, objStolenFrom)`.
- `BannerHolderAddedEvent(bannerHolder)`, `BannerHolderRemovedEvent(bannerHolder)`.
- `RaiderCampDestroyedEvent(camp)`.
- `RankShownToPlayerEvent(rank)`, `RankShownToPlayerEndedEvent`, `FlawlessRankX3Event`, `RaidersKilledByHuntersX10Event` (the last two are achievement counters).

Ransom:

- `AskForRansomEvent()`, `RansomWaitClickedEvent()`, and the signals `BeginRansomSignal`, `EndRansomSignal`.

Alert and attacks:

- `VillageAttackAwarenessChangedEvent(isAttackAware)`.
- `BuildingAttackedEvent(building, attacker, callForHelpDistance)`.
- `VillagerAttackedEvent(villager, instigator, callForHelpDistance)`, a `VillagerAcquiredTargetCallForHelp`.
- `PlayerFoundCombatTarget(villager, target, previousTarget)`.
- `LivestockDiedByCombatEvent(animal)`.
- `UberTownBellToggledEvent(isUberTownBellActive)` (the bell belongs to the defences fork).

Animals: listed under "Dangerous animals".

Time: `NewYearEvent`, `MonthPassedEvent`, `DayPassedEvent` drive the schedule.

## Other player-facing strings

- Settings and start screen:
  - "Combat Settings" (`CombatSettings_Title`), "Raider Attacks" (`CombatSettings_RaiderAttacks`), "Animal Attacks" (`CombatSettings_AnimalAttacks`), "Highlight Raiders" (`CombatSettings_HighlightRaiders`).
  - "Disable Raider Attacks" (`StartScreen_Custom_Disable_Raider_Attacks`), tooltip: "Toggle to disable Invading Armies and Raiders from assaulting your settlement. Raider Camps will not appear on the map.\n\nUse this setting instead of the Pacifist game option if you wish to disable raiders but still play with aggressive animals."
  - "Disable Animal Attacks" (`StartScreen_Custom_Disable_Animal_Attacks`), tooltip: "Toggle to disable hostile animal spawns on the map. This overrides the Boar and Wolf Multiplier custom settings."
  - `StartScreen_Difficulty_Tooltip_PacifistMode`: "Pacifist disables raiding parties, invading armies, and aggressive animals like wolves and bears."
  - `StartScreen_Difficulty_Detail_Raiders_Easy_Tooltip`, `_Normal_Tooltip`, `_Hard_Tooltip` (the mod's difficulty window already speaks these).
  - "Show Raider Attack Indicators", tooltip: "Display arrow indicators on the edge of the screen that signify the direction that raiders are approaching your settlement from (requires Spotters Tech)."
- Tech: "Spotters" (`TechTree_Tech010`), effect "Incoming raiders are now marked on the minimap" (`TTE_Spotters_RaidIndicators`).
- Widget filter: "Military Units Only" (`UIWidget_DisplayState_MilitaryAndRaidersOnly`).
- Group widget names: "Raiders" (`UnitWidgetDisplayName_Raider`), "Wolves", "Bear", "Boar", "Battering Ram".
- Reports: "Raider" (`ReportWindow_Raider`). Expense: "Extortion" (`ExpenseManager_Type_Extortion`).
- Enemy unit info window: "Armor:", "Damage:", "Health:" (`UIRaiderUnit_*`), "A member of a disorganized, but no less deadly, group of raiders intent on stealing and pillaging whatever they can, leaving your settlement vulnerable to future attacks." (`UIRaiderUnit_Raider_Desc`), "A professional soldier in a highly organized army who will not hesitate to pillage your settlement if the hefty demands of their lord are not met." (`UIRaiderUnit_InvadingArmy_Desc`).
- Camps: "Raiders encampments are a threat to your settlement. Clearing them out will yield spoils and delay future attacks on your people." and "Raider lookout towers automatically attack any villagers that wander too close. They can be destroyed."
- Animals: "Wolves are aggressive animals that pose a moderate danger to villagers and livestock. Provides meat, hides, and tallow if butchered by a hunter." / "Bears are aggressive animals that pose a significant danger to villagers and livestock. Bears are also very curious animals, and will rummage through stores of goods looking for food. Provides meat, hides, and tallow if butchered by a hunter." / "Boars are territorial animals that pose a danger to villagers that wander too close. Provides meat, hides, and tallow if butchered by a hunter."
- Relic from a raider: "Rare spoils were obtained from a slain raider! A new {0} {1} has been acquired:" (`UIRelicEventWindow_Description_RelicFromRaider`).

## Debug and cheat entry points

The game's console is `SickDev.DevConsole.DevConsole` (in `decompiled/Assembly-CSharp-firstpass/SickDev.DevConsole/DevConsole.cs`). `DevConsole.singleton.ExecuteIfCommand("Name arg")` (line 700) runs a command by text. The commands are private methods of `CheatManager`, registered in its start-up (`CheatManager.cs:97` on).

Raids:

- `SpawnRaid <name>` (`CheatManager.cs:1521`): loads `Resources/ScriptableObjects/Combat/Raids/<name>` as `RaidIncursionSetupData`, then `combatManager.DebugSpawnRaid(data)` (`CombatManager.cs:2408`).
- `SpawnRaidGroup <name> <count>` and `SpawnRaidGroupAtCursor <name> <count>`: load a `RaidGroupSetupData` from the same folder, then `combatManager.DebugSpawnRaidGroup(data, count)` (2415) or `DebugSpawnRaidGroupAtLocation(data, count, point)` (2423). The only asset name known from code is "RaidGroup_Assault_Hard".
- `ForceRaidNextMonth` (3578): sets `combatManager.forceRaidNextMonth = true`. The real path, with the real warning signs. The simplest way to see a true raid.
- `SetRaidsEnabled <bool>`.
- `ShowRansomUI` (1571): raises `AskForRansomEvent`. The window only.
- `SpawnBatteringRamAtCursor`: `combatManager.DebugSpawnRamAtPoint(point)` (2391).
- `ShowRaidCampInfo <bool>`, `AddMilitaryMonumentVictories <int>`, `SetCowtapultEnabled`.
- Fake raid, to test the end blurb and the rank banner without a fight: `CreateFakeRaid`, `AddFakeRaidCivilianCasualties`, `AddFakeRaidMilitaryCasualties`, `AddFakeRaidItemsStolen`, `AddFakeRaidGoldStolen`, `AddFakeRaidStructuresDestroyed` (each takes an int), the `SetFakeRaidTotal…Count` commands, then `DepleteFakeRaid`, which raises `RaiderIncursionDepletedEvent`.

Without the console, from the rig's eval:

- `combatManager.DebugSpawnRaid(x)` with `x` taken from the live difficulty entry: `raiderDifficulty` is protected (`CombatManager.cs:580`), so reflection is needed, then `raidGroups[i].raidIncursionSetupData`. This also lists every raid the difficulty holds, by asset name.
- `combatManager.forceRaidNextMonth = true` is public.

Animals:

- `SpawnWolves <int>`, `SpawnBears <int>`: `animalManager.DebugSpawnWolves(count)` (`AnimalManager.cs:2906`), `DebugSpawnBears(count)` (2926).
- `SpawnWolvesAtCursor`, `SpawnBearsAtCursor`, `SpawnBoarsAtCursor`, `SpawnWolvesAtRandomRaidCamp`.
- Direct: `animalManager.DebugSpawnWolvesAtPoint(count, point)` (2898), `DebugSpawnBearsAtPoint` (2918), `DebugSpawnBoarsAtPoint` (2890).

Defenders, for a test fight: `SpawnPlayerUnitsAtCursor <int>`.

## Not read

- `MiscUtilities.GetMapEdgePoints` and `GetGroupSpawnPoints` bodies.
- `HintManager` and `TownCenter` raid listeners.
- `RaiderArriveInFormationSubTask`, `RaiderFindArriveInFormationSpotSubTask`.
- `Input_SelectRaider`, `UIRaiderInfo` (another fork).
- `ReligionManager`, `StatsManager`: grep only.
- `Bear.cs`, `Boar.cs`, `AnimalDen.cs`: key lines only.

## To check live

1. Asset data, by eval on a loaded game: each difficulty's `raidGroups` (asset names, years, villager thresholds, unit mixes, ransom chance, which are invading armies), `monumentRaidGroups`, `endOfRaidRanks` rules, the preparation warning entries, and whether Easy holds any raids.
2. Whether `DevConsole.singleton.ExecuteIfCommand` works from the rig's eval, and the asset names `SpawnRaid` accepts.
3. A real raid by `forceRaidNextMonth`: the order and timing of "Raiders are approaching", the arrows, the minimap banner, the first sighting, formation, attack, retreat, the end blurb and the rank. Seconds from spawn to sighting and to arrival.
4. Whether arrows and minimap banners show without the Spotters tech.
5. What the mod's blurb hook receives for the raid blurb: the title and description at creation, and whether in-place updates reach it.
6. The title and description tags inside the blurb definition assets (`raiderCombatBlurb`, `raiderCampBlurb`, `predatorCombatBlurb`, `raidFinishedBlurb`, `invadingArmyBlurb`), and whether the `Blurb_Found*Target_*` and `Blurb_VillagerWasAttacked_*` strings are ever shown.
7. A ransom raid end to end: does a "sighted" blurb fire for it, the window's controls, Wait, the wait blurb with its empty title, the army leaving, the return, the second window without Wait, paying, refusing.
8. The rank banner prefab: live text or painted art.
9. What the scanner says today for raiders in fog, and the names it gives a battering ram and a catapult.
10. A camp: its widget, a villager attacked by it and the camp blurb, destroying it, the defeated window's loot entries and how to read their names, the Find button.
11. Predators: a wolf attack and the predator blurb, a bear rummaging, a boar. Whether animals in fog are listed.
12. What sits on the `UIVisibleOnRaidSpotted` canvases.
13. The military monument's taunt, if a save can reach it.
