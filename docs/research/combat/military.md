# The player's military: buildings, companies, soldiers and their windows

Code reading only, game v1.1.2a (Mono). File paths are under `decompiled/Assembly-CSharp/`. Strings are from `~/ff-rig/game-texts/en.tsv`.

## The model in short

- A barracks holds one military company. The company is made of divisions, one per soldier type the building allows. A division is a list of soldiers.
- A soldier is a villager whose occupation is `VillagerOccupationSoldier`, with one `SoldierTypeData` (light infantry, archer and so on).
- The player recruits from the barracks panel: a Recruit popup with a stepper per soldier type, then Train. Recruits are laborers. Gold is paid once per recruit, then monthly per soldier.
- There is no training time in this build. The "Soldier Trainee" occupation exists in code but is never used (see Training).
- Nothing refills a company. Dead, fired or deserted soldiers are replaced only by recruiting again.

## Buildings

### Barracks (`Barracks.cs:4`)

- `Barracks : CombatResidence, IGarrisonsSoldiers`. `CombatResidence : Residence` (`CombatResidence.cs:5`). Soldiers work and live there (`ResidentsAreWorkersComponent`, `Barracks.cs:148`).
- The same class serves three buildings, told apart by `buildingDataRecordName`: `Barracks` ("Barracks"), `Barracks_Tier2` ("Fort"), `CavalryStable` ("Cavalry Stable"). The window's previous and next building arrows keep cavalry stables and barracks apart (`UIBuildingInfoWindow_New.cs:702`, `BarracksValidForCycling`).
- `militaryCompany` property (`Barracks.cs:48`). Set at `Start` through `AssignMilitaryCompany` (`Barracks.cs:164`): first an abandoned company that fits (preferring one whose `identifier` equals the barracks' saved `militaryID`), else a fresh one from `combatManager.GetUnusedMilitaryCompany()`.
- Capacity is `maxWorkers`. `userDefinedMaxWorkers = maxWorkers` always: the player has no slot stepper here. `AttemptToAddMaxWorkers` is overridden empty (`Barracks.cs:443`), so nothing auto-fills.
- `GetInfoWindowFlags` (`Barracks.cs:398`): `ShelterLayout | FlagCombatLocation | Garrison`.
- It is a defensive structure too: it has a `CombatComponent`, an attack range circle (`circleRadius => combatComp.attackRange`), and attacks like a tower when occupied (`CombatResidence.UpdateCombatComponent`, `CombatResidence.cs:204`). That is the towers fork's ground.
- The production toggle is hidden for a barracks (`UIBuildingInfoWindow_New.cs:1271`).
- A barracks is never switched off by unpaid expenses (`Building.OnExpenseProcessed` skips `Barracks`, `Building.cs:6439`). Only the "no funds" warning flag is set (`Building.ReportFundsPaidStatus`, `Building.cs:6464`).
- Salvage asks with `Building_ModalDelete_Text_SoldierDisband` (`Barracks.cs:334`) and disbands the company (`Barracks.cs:373`).
- Destroyed in combat, relocated or upgraded: the company is kept as "abandoned" (`Barracks.OnDestroy`, `Barracks.cs:339`; `PreRelocate`, `Barracks.cs:187`). See Abandoned companies.
- Registered in `resourceManager.barracksRO` (`ResourceManager.cs:634`).
- Saved: the company itself and `militaryID` (`Barracks.Save`, `Barracks.cs:81`).

### Which soldier types a building takes

- `MilitaryCompanySetupData` (`GlobalAssets.militaryCompanySetupData`) holds `buildingMilitaryData`: per `buildingIdentifier`, a list `allowedSoldierTypes` (`BuildingMilitaryData.cs`). Read with `GetBuildingMilitaryData(building.buildingDataRecordName)`.
- `MilitaryCompany.AssignGarrisonBuilding` (`MilitaryCompany.cs:722`) makes one `SoldierDivision` per allowed type, and drops divisions the building does not allow.
- The lists are asset data, not code. The recruit window knows seven types: light infantry, heavy infantry, archer, pikeman, horseman, lancer, catapult (`UIRecruitmentWindow.cs:14-67`). From the descriptions, the barracks and fort take the foot types, the cavalry stable takes horsemen and lancers. Which building takes the catapult, if any, must be checked live.

### Armory (`Armory.cs`)

- An ordinary workshop (`EnterableBuilding`, `StandardLayout`). "Armory", tier 2 "Arsenal". "A building where armor is made." Nothing military-specific in its panel. `resourceManager.armoriesRO`.

### Stable and horses (`Stable.cs`, `Horse.cs`, `AnimalManager.cs:2373`)

- `Stable : LivestockBuilding`, "Stable", tier 2 "Large Stable". Horses are livestock bought at the trading post ("A stable is required to trade horses.").
- A mounted soldier type has `SoldierTypeData.mountPrefab` (`usesMounts`). A recruit of that type takes a free horse: `animalManager.GetAvailableHorse()` picks from the stable with the most riderless horses (`AnimalManager.cs:2373`). The horse waits for its rider (`Horse.WaitForRider`); the soldier gets a `MountHorseSearchEntry`.
- No free horse at creation: the soldier turns back into a laborer (`VillagerOccupationSoldier.ChangeProfessionBecauseThereIsNoHorse`, `VillagerOccupationSoldier.cs:525`).
- When a mounted soldier stops being a soldier and is not dead, the horse goes back to a stable herd (`animalManager.ReturnHorse`, `AnimalManager.cs:2427`).
- `villager.isMounted` says whether the soldier is on the horse now.

### Military monument (`MilitaryMonument.cs`)

- "Military Monument". Placing it (not loading it) raises `VictoryEvent(VictoryType.Military)` (`MilitaryMonument.cs:39`).
- Effects, by the game's text: "Escalating Conflict: Taunted raiders become stronger with each of your victories" and "Hardened by Strife: Soldiers gain veterancy 100% faster". In code the veterancy bonus is `combatManager.monumentVeterancyGainBonus` added per kill while any monument stands (`Villager.cs:4866`).
- Its controls are in `UISubWidgetMonumentControls` (a `UISubWidget`, the family of widgets the game draws over things on the map, not the selection panel):
  - Taunt Raiders button, `OnTaunt` (`UISubWidgetMonumentControls.cs:161`) calls `combatManager.SpawnMonumentRaiders()` (`CombatManager.cs:1595`). Greyed while `combatManager.tauntDaysRemaining > 0` or while a normal raid is active; its tooltip then reads "Enemies are targeting the town, taunting is temporarily disabled". Cooldown is `monthsBetweenTaunts` (12) times 30 days.
  - Texts: "Cooldown: {0} Days", "Victories:", "Health: +n%", "Damage: +n%", "Raid Size: +n%" (from `combatManager.monumentVictoryCount` through three scaling curves).
  - Change Banner button opens `UIChangeBanner` with no company: it recolours the monument only.
- `resourceManager.militaryMonumentsRO`.

## Companies

### `MilitaryCompany` (`MilitaryCompany.cs:6`)

- A plain C# object (`CEBaseHelper`), not a Unity object. It has no instance id.
- Fields the mod can read live:
  - `divisions` (`List<SoldierDivision>`, `:14`), each with `soldierType` and `soldiers` (`List<VillagerOccupationSoldier>`).
  - `name` (`:133`): `customName` if the player renamed it, else `defaultName`. The default is a random pick from the I2 category `MilitaryCompanyNames` ("Wolf Company", "Fox Company", 35 of them), already translated when picked (`VillagerNameManager.cs:212`).
  - `identifier` (`:145`): the key of its banner in `MilitaryCompanySetupData.militaryCompanyData`. Unique among live companies. It changes when the player changes the banner (`CombatManager.SwapBanners`, `CombatManager.cs:3349`).
  - `garrisonBuilding` (`:167`): the barracks, or null for an abandoned company.
  - `currentCombatFlagResource` (`:147`): the company's combat flag, or null.
  - `soldierCount` (`:186`).
  - `primaryType`, `infantryCount`, `rangedCount`, `cavalryCount` (`:42-48`): refreshed one company a frame by `CombatManager.UpdatePrimarySoldierTypes` (`CombatManager.cs:2957`). Archer means exactly `soldierControls.archerType`; cavalry means `usesMounts`; everything else is infantry.
  - `bannerHolder` (`:40`): the soldier carrying the banner.
  - `numConsecutiveMonthsWithoutPay` (`:131`), `GetIsAllPaid()` (`:390`).
  - `bannerSprite`, `bannerMaterial`, `buildingMaterial`: pictures and colours only.
- Lists of companies: `combatManager.activeMilitaryCompaniesRO` (`CombatManager.cs:481`) and `combatManager.abandonedMilitaryCompanies` (`:477`). An abandoned company stays in the active list as well.
- What to hold across frames: the barracks' instance id where there is one, else the company's `identifier`. A soldier is held by its villager's game object instance id. `VillagerOccupationSoldier.militaryCompany` gives a soldier's company.

### Telling companies apart

- The game tells companies apart by banner picture and colour: on the bottom bar button, the overview card, the barracks model, the flag, the banner carried by one soldier, and the minimap ("Toggle Military Banners"). None of that is text.
- The only text is the company's name. The mod should name companies by `MilitaryCompany.name` everywhere.
- `CompanyBannerMaterialMappingAsset` only maps a banner material to a flag material. Nothing to read.

### Abandoned companies

- When a barracks is destroyed (not salvaged), `combatManager.AddAbandonedMilitaryCompany` (`CombatManager.cs:3302`) keeps the company. If it has no combat flag, one is made at the barracks' position, so the soldiers gather there.
- A company with no soldiers is dropped instead, unless the barracks is relocating or upgrading.
- A new barracks adopts an abandoned company: `combatManager.GetAbandonedMilitaryCompany` (`CombatManager.cs:3153`). First one whose `identifier` matches the barracks' `militaryID` and fits; else the largest that fits `maxWorkers` and whose soldiers are all of allowed types.
- Soldiers the new building cannot take become laborers (`MilitaryCompany.AssignGarrisonBuilding`, `:771`).
- Clearing a barracks' ruins warns "Warning: Clearing this rubble will disband the military company. Do you still wish to clear it?" (`UIRuinsInfoWindow.cs:95`) and calls `combatManager.RemoveAbandonedMilitaryCompany`.
- The combat flag's window (`UIExploreFlagWindow`) has Disband Company and Retreat To Barracks for such a company. That window is the orders fork's.

### Disbanding

- `MilitaryCompany.Disband` (`:836`) removes every soldier. With no barracks, removed soldiers become laborers (`RemoveSoldier`, `:645`). With a barracks, firing goes through the building's worker removal.
- The panel's Disband Company button asks "Confirm Disband" / "Are you sure you wish to disband? Disbanding will fire all workers from the building!" with Yes and No, then `building.RemoveMaxWorkers()` (`UIRecruitmentInfo.cs:249-258`). The company and barracks stay, empty.

## Soldier types (`SoldierTypeData.cs`)

A `CEGuidScriptableObject` asset per type. Fields:

- `typeNameTag`, `typeNamePluralTag`, `typeDescTag`: localization keys. `typeIcon`: sprite.
- `combatAttributes` (`CombatAttributeFlags`: Infantry 1, Cavalry 2, Siege 4, Archer 8).
- `trainingBuilding` and `garrisonBuilding` (`SoldierTypeBuildingRequirement`: `buildingIdentifier`, `buildingTag`, `tier`). Training needs any building with that tag at that tier or higher in town. The garrison tier is the lowest tier of barracks that can hold the type.
- `mountPrefab` (cavalry when set).
- `trainingGoldCost` (default 25), `upkeepGoldCost` (default 5, monthly).
- `meleeWeapons`, `rangedWeapons`, `armors`: the items the type may carry, best first. `usesShields`. `arrowCapacity` (default 10).
- `formationGroupID` (Backline, Midline, Frontline) and sort priority: the orders fork's.
- Stance search ranges: offensive 45, defensive 20, hold 12 by default.
- `baseItemStats`: stat bonuses the tech tree changes.
- `addedArmors`: armour types a technology added ("Archers can equip Hauberks").

Type sets: `combatManager.infantrySoldiersRO`, `cavalrySoldiersRO`, `siegeSoldiersRO` (`CombatManager.cs:467-471`). `combatManager.lightInfantryType`, `heavyInfantryType`, `soldierControls.archerType`.

The actual numbers per type (cost, upkeep, weapons, required buildings, capacity) are asset data. Read them live from the type objects.

## Recruiting and training

### The flow in code

1. The player opens the Recruit popup and sets a count per type (`UIRecruitmentInfoOption`).
2. Train (`UIRecruitmentInfo.Train`, `UIRecruitmentInfo.cs:422`), for each type with a count:
   - sets `combatManager.selectedSoldierType` to the type. The soldier occupation reads its type from there when it is created (`VillagerOccupationSoldier` constructor, `VillagerOccupationSoldier.cs:171`).
   - needs `building.tier >= soldierType.garrisonBuilding.tier` and `building.isWorkEnabled`, then calls `building.AddWorkers(Occupation.Soldier, count, trainingGoldCost)`. If the tier or work check fails nothing happens and nothing is said.
   - adds a one-time gold expense `SoldierRecruitment` of count times `trainingGoldCost` (the tech multiplier is applied inside `ExpenseManager.AddExpense`).
   - raises `RecruitedUnitsEvent(count, type)`.
3. Train always closes the popup.
4. `Building.AddWorkers` (`Building.cs:5634`) picks who: idle reusable laborers first, then unplaced soldiers of this company, then `resourceManager.SwapOccupation(Laborer, Soldier)`. It skips the old, bedridden, dead and wounded. Only laborers can be recruited.
5. `Barracks.OnWorkerAdded` (`Barracks.cs:233`) adds the soldier to the company (`MilitaryCompany.AddSoldier`, `:424`), which starts a monthly gold expense of `upkeepGoldCost` per soldier (`Expense.Type.SoldierTraining`).

### Why a type cannot be trained (`UIRecruitmentInfo.TrainingIsEnabled`, `:289`)

`TrainFailureReason`: Gold, TrainingBuilding, Stables, Capacity, Unavailable, None.

- Capacity: the barracks is full (`workersRO.Count >= maxWorkers`). "The town is at capacity for this unit type".
- Stables: a mounted type and no free horse. "There are no horses available for this unit to be trained".
- TrainingBuilding: no building with the type's `trainingBuilding.buildingTag` at the needed tier. "A {0} is required in order to train this unit" with the building's name.
- Gold: `resourceManager.goldIngotItemInfo.unusedCount` under the (tech-modified) cost. "More gold is needed to train this unit".
- Unavailable: the building does not take this type; its row is hidden.

The count a type can reach (`UpdateRecruitmentInfoOptions`, `:462`): the smaller of the number of laborers and the free places; for cavalry also the number of riderless horses in stables; and what the gold covers. The plus button's tooltip gives the reason it stopped: one of the four above, "Not enough horses", or "Not enough villagers are available for training".

### Training

- `Barracks.transitionOccupation` is `TransitionToSoldier` and there is a whole trainee path (`VillagerOccupationTransitionToSoldier`, `TrainSearchEntry`, `TrainForCombatSubTask`, `villager.timeRequiredToBeTrainedForCombat` = 10 seconds, training dummies on the barracks).
- But `Villager.occupationToTransitionOccupation` (`Villager.cs:295`) is never filled anywhere in the code, so `SetOccupation(Soldier)` makes a soldier at once. The trainee path looks dead. "Soldier Trainee" (`VillagerOccupation_TransitionToSoldier`) should never show. Check live.

### Equipment

- Items: Crude Weapons (`ItemSimpleWeapon`), Weapons (`ItemWeapon`), Heavy Weapons (`ItemHeavyWeapon`), Bows, Crossbows, Arrows (`ItemArrow`), Shields, Hide Coats, Hauberks, Platemail Armor. Lists: `Villager.meleeWeaponItems`, `rangedWeaponItems`, `armorItems` (`Villager.cs:740-790`).
- A recruit starts with nothing. The soldier occupation asks logistics for its kit (`VillagerOccupationSoldier.OnSoldierTypeSet`, `:201`): arrows up to `arrowCapacity` (asks again at half), a shield if the type uses one, then the best available ranged weapon, melee weapon and armour from the type's lists ("Upgrade" groups: a better item replaces a worse one).
- Without kit the soldier still exists and still costs upkeep. Flags on `villager.widgetBlackboard` (`UnitWidgetBlackboard`), set by `Villager.PerformSoldierItemCheck` (`Villager.cs:2182`): `noMeleeWeapon`, `noRangedWeapon`, `noAmmo`, `noShield`, `noArmor`. Also `isWounded`.
- An archer (`IsArcher()`, `:370`) with no bow or no arrows cannot shoot: `archerCantPerformRangedAttack` clears its target, makes it retreat, and it ignores calls for help (`:379-419`, `:466`, `:489`). It grabs arrows straight from town storage when down to its last one (`AutoRestockItemFromTown`, `:421`).
- The barracks itself shows a warning only when a soldier lacks an item and neither its storage nor the town has one: `DefensiveBuildingWidgetBlackboard.hasNoAmmo`, `hasNoArmor`, `hasNoMeleeWeapon`, `hasNoRangedWeapon` (`CombatResidence.cs:309-373`). `UIDefensiveBuildingAlerts` draws them as icons over the building.
- `ItemToWeaponDataRecord` and `ItemToArmorDataRecord` map an item to its weapon or armour stats (damage model fork). `VillagerOccupationDefaultWeaponSetupData` gives each occupation a default weapon when it carries none (`VillagerOccupation.cs:703`).
- `GE_MunitionsDistribution` is the policy "Hunters and Guards can use crossbows. If toggled off, crossbows are military only." It only re-reads what hunters and guards ask for.

### Pay, morale and desertion

- Recruitment: once, `trainingGoldCost` per soldier.
- Upkeep: monthly, `upkeepGoldCost` per soldier, one expense per soldier, owned by the company (`MilitaryCompany.AddSoldier`, `:432`). Shown modified by technology: `expenseManager.GetModifiedExpenseAmount(upkeep, Expense.Type.SoldierTraining)`.
- An unpaid month (`MilitaryCompany.OnExpensesUnpaid`, `:506`): the barracks' `buildingWidgetBlackboard.hasNoFunds` is set, `numConsecutiveMonthsWithoutPay` goes up once a month. From the second month on, each unpaid soldier expense may make one soldier desert. The chance grows with population (0 at none to certain at 300 villagers).
- A deserter leaves through `happinessManager.CreateDesertionGroup`, and `SoldierGroupDesertionEvent` is raised.
- Paying again clears the count (`OnExpenseProcessed`, `:480`).
- Morale: `combatManager.GetCombatEffectivenessUIValues(company, out color, out text)` (`CombatManager.cs:3379`). The average of `happinessManager.GetCombatMultiplier(villager)` over the soldiers, rescaled to 0 to 100. The text is the number; the colour is a gradient. The panel calls it "Morale:"; the top bar's happiness window has "Combat Efficiency:".
- Veterancy: per soldier, `villager.veterancyLevel` and `veterancyKills` (`Villager.cs:1161`). A kill of a raider adds 1 plus the tech bonus, plus the monument bonus (`Villager.cs:4855-4890`). Levels come at `combatManager.veterancyRankKillRequirements`. Each level adds `veterancyDamageGrantedPerLevel` damage and `veterancyLifeGrantedPerLevel` life. A company's veterancy is the average level: `combatManager.GetVeterancy(company)` (`CombatManager.cs:3360`).

### Death and removal

- A soldier's death: `CombatManager.OnVillagerDiedEvent` (`CombatManager.cs:1445`) calls `RemoveSoldier(..., isDead: true)`; its upkeep expense is cancelled.
- A company with no barracks whose last soldier goes is destroyed (`RemoveSoldier`, `:671`).
- Fired from the panel's row (the row's remove button): the building's worker removal, then `Barracks.OnWorkerRemoved` (`Barracks.cs:269`).
- Leaving the occupation (`VillagerOccupationSoldier.Cleanup`, `:548`): out of control groups and the selection, veterancy effect off, horse returned, leaves a garrison it is inside.

### What is saved

- Barracks: the company, `militaryID`.
- Company (`MilitaryCompany.Save`, `:201`): divisions (type guid and villager ids), `identifier`, `defaultName`, `customName`, the barracks' id, the flag's id, months without pay, how much of the upkeep was paid.
- Villager: `veterancyKills`; the soldier's type guid; the horse it waits for.
- `CombatManager`: abandoned companies, monument victory count, taunt days.

## Other fighters

- Guard (`VillagerOccupationGuard.cs`): an ordinary profession (towers employ them). Wants 10 arrows, a bow (or crossbow with the policy), a weapon or crude weapon. Same team as soldiers (`combatManager.guardTeamDefinition`). Sees 40 m when housed in a combat residence with a bow. Goes into its garrison in combat (`InCombatGarrisonSearchEntry`, needs a bow). Paid through `Expense.Type.GuardTraining` ("Guard Training"). Not in any company.
- Hunter: wants a bow (or crossbow with the policy), 20 arrows, a weapon. Fights with them; an achievement counts raiders killed by hunters.
- `PlayerUnit` is a leftover test unit spawned only by a cheat. Ignore it.

## Technology, policy and relic effects on soldiers

- `GE_MountedSoldierModify`: max life or speed of mounted soldiers ("+{0}% health for Mounted Soldiers", "{0}% speed penalty for Mounted Soldiers").
- `GE_SoldierArmorModify`, `GE_SoldierArmorModifyPct`: armour of one type or of all ("+{0}% armor for Soldiers").
- `GE_SoldierDamageVsModify`: bonus against an attribute ("+{0}% bonus damage versus Mounted units for Pikemen").
- `GE_SoldierSpeedModify`: a type's speed.
- `GE_MeleeWeaponDamage`, `GE_MeleeWeaponListDamage`, `GE_RangedWeaponDamage`, `GE_RangedWeaponAttackSpeedModify`: per weapon ("+{0}% attack speed with Crossbows").
- `GE_OccupationMeleeDamage`, `GE_OccupationRangedDamage`: per occupation, soldiers included ("+{0}% damage for Soldiers").
- `GE_AddArmorTypeToSoldierTypeData`: "Archers can equip Hauberks". The type's recruit tooltip then adds, in orange, "Able to equip {0}".
- `GE_VillagerVeterancyModify`: "+{0}% veterancy rate for Soldiers".
- `GE_ExpenseTypeAmountModify`: "{0}% reduced upkeep costs for soldiers", "{0}% reduced upkeep costs for guards", and the policy "Soldier recruitment costs are reduced by {0}%, but town happiness is reduced by {1}%."
- Others in text only: "+{0}% block chance for Shields", "+{0}% health for Barracks / Lookout Towers / Walls and Gates", relics "Soldiers and Guards do {0}% more damage", "Bows, Crossbows and Towers deal {0}% more damage", "Shields and Hide Coats provide +{0} armor".

These reach the player through the knowledge tree and policy windows the mod already reads. Nothing new to build.

## Windows and controls

No handler in this area checks for a real mouse press or reads the mouse position. All are `Button.onClick`, `Toggle.onValueChanged`, `Slider.onValueChanged` or `TMP_InputField.onEndEdit`. No drag and drop.

### The barracks panel (`UIBuildingInfoWindow_New`)

Top bar buttons, shown by the `FlagCombatLocation` flag (`UIBuildingInfoWindow_New.cs:1250-1252`):

- Flag Combat Area (`flagCombatLocationButton`, `FlagCombatLocation`, `:1717`): `inputManager.ToggleCommandMode(new CombatMoveCommand(company))`. Starts placing the company's flag. Orders fork. Text key `BuildingInfo_ButtonFlagCombat`.
- Jump to target (`jumpToTargetButton`, `JumpToTarget`, `:2090`): moves the camera to the company's flag. Greyed when the company has no flag. The mod should move its cursor there instead.
- Retreat (`retreatButton`, `Retreat`, `:2101`): destroys the company's flag and orders every resident to retreat (`CommandUtility.CommandVillagerToRetreat`). Likely tooltip "Retreat to Garrison" (`SoldierStance_Retreat`).
- A second Disband button on this bar is always hidden (`:417`).
- Whether these three have text or only a tooltip is prefab data. The mod names tooltip-only buttons already; check live.

The company block, `UIRecruitmentInfo`, placed first in the occupancy section (`UIOccupancyInfo.cs:242`). The usual worker stepper is not shown for a barracks.

- Company name: a `TMP_InputField` (`militaryCompanyNameInput`) over a text. Rename button (`renameButton`, `OnRenameClick`, `:140`) shows the edit background and calls `inputManager.StartEnterText`; `onEndEdit` (`:167`) sets `militaryCompany.customName`. Likely tooltip "Rename Military Company". A field `nameChangeButton` exists but nothing listens to it.
- Banner: an image (`bannerImg`). Not text.
- Soldier count and capacity: two texts (`soldierCountText`, `soldierCountMaxText`).
- Upkeep total: `upkeepTotalText`, a bare number.
- Morale: `combatEfficiencyText`, "NN%", meaning also carried by colour. Label "Morale:".
- Veterancy: star images with fill amounts and an icon. Not text. Its tooltip (`veterancyTT`) has three rows: "As members of the company gain experience in battle, their veterancy makes them more formidable combatants:", "{0}% Increased Damage", "{0}% Increased Health". The star level itself is only in `combatManager.GetVeterancy`. Label "Veterancy:".
- Recruit (`recruitmentPopupOpenButton`, `OnPopupOpenClick`, `:184`): opens the Recruit popup. An animator pulses it while the barracks has room; that is the only sign of free places besides the counts.
- Military Companies Window (`openMilitaryCompaniesButton`, `:146`): opens the town overview's military tab.
- Transfer Soldiers (`transferButton`, `TransferClick`, `:775`): opens the transfer block.
- Change Company Banner (`changeBannerButton`, `ChangeBannerClick`, `:784`): opens the banner block.
- Disband Company (`disbandButton`, `Disband`, `:249`): the confirmation box, then fires everyone. Greyed with no soldiers.

Soldier lists, `UIGarrisonInfo`, one per division that has soldiers (`UIOccupancyInfo.UpdateGarrisons`, `:256`):

- Heading: the type's name and a count (`soldierTypeText`, `soldierCountText`).
- Fold and unfold buttons (`ToggleExpandedRegion`), unnamed.
- Rows: `UIVillagerWindowResident`, the same row other buildings use for workers (name, what they are doing, health bar, alert icons, equipment icons), with `canBeFired` on, so each has the remove button. The mod already reads this row elsewhere.
- Shown and hidden through `Canvas.enabled` and `SetActive` both (`UIGarrisonInfo.cs:239`, `:308`).

Also in the panel: "Garrisoned Villagers:" text (`ResidencePanel_GarrisonedVillager`, the `Garrison` flag); villagers sheltering inside are the towers fork's.

### The Recruit popup (`UIRecruitmentWindow`, driven by `UIRecruitmentInfo`)

- Opened and closed by `canvas.enabled`, not by activating the object (`UIRecruitmentInfo.cs:186`, `:459`; `CloseRecruitmentWindow`, `UIRecruitmentWindow.cs:137`). The mod's reader must treat a disabled canvas as hidden here, or it will read a closed popup.
- Header: `recruitSoldierCountText` / `recruitSoldierCountMaxText` (soldiers and capacity) and `recruitSoldierAddedSoldiers` (how many are queued; its parent is hidden at zero).
- One `UIRecruitmentInfoOption` per soldier type (`UIRecruitmentInfoOption.cs`):
  - type name, training cost, upkeep cost (bare numbers), the count to train, the count already in the company.
  - plus (`soldierCountIncrease`, `IncreaseSoldierCount`, `:184`) and minus (`soldierCountDecrease`, `:202`). Probably unnamed. Plus greys at the cap, and only then its tooltip shows `maxReason`.
  - a "selected" highlight when the count is above zero (visual).
  - an "unavailable" overlay canvas (a cross-out) when the type cannot be trained now, switched by `Canvas.enabled` (`UIRecruitmentInfo.CrossOutUntrainables`, `:368`). Visual only.
  - a tooltip on the option: the type's name, its description, the orange "Able to equip ..." line if any, and the failure reason when there is one (`SoldierTrainTypeLocalization`).
  - Types the building does not take have their row deactivated.
- Train (`trainButton`, text "Train"): greyed until some count is above zero. Its tooltip lists the failure reasons in play; the tooltip component is enabled only while the button is greyed.
- There is no Cancel in code. A close control may exist in the prefab calling `CloseRecruitmentWindow`. Check live.
- A stepper per type is the natural reading: "Archer, 0, cost 25, upkeep 5, 3 in company", Left and Right pressing minus and plus, the cap's reason from `maxReason`.

### Transfer soldiers (`UIMilitaryTransfer`)

A block inside the barracks panel. Two steps.

1. Choose the company to send to. Only companies with room and a shared soldier type are offered (`FillDropdown`, `:103`). With none: the "No Valid Companies For Transfer" object is shown.
   - Previous and Next (`PrevClick`, `NextClick`): step through them. Each step shows the banner image, the name (`transferCompanyName`) and "Transferable Count:" with a number, highlights that barracks and moves the camera to it (`SetIndex`, `:184`).
   - Select (`selectButton`, `TransferHereClick`, `:215`): locks the target and shows the sliders.
2. One slider per shared soldier type (`SliderData`: slider, label with the plural type name, value text). The game clamps the sum to the room in the target (`OnSliderValueChanged`, `:288`), lowering other sliders when needed.
   - Transfer (`executeTransferButton`, `ExecuteTransfer`, `:374`): moves the last soldiers of each division; greyed until a target is chosen.
   - Cancel (`cancelTransferButton`).

The camera jump on every step is a side effect the map cursor should expect.

### Change banner (`UIChangeBanner`)

- Cycle left and right (`OnCycleLeft`, `OnCycleRight`) through the unused banners (`combatManager.unusedMilitaryCompaniesRO`). Only the picture changes. Confirm (`ConfirmClick`, `:175`) calls `combatManager.SwapBanners`. Cancel closes. "No Banners Available" when none.
- Nothing here is text. The mod would have to name a banner by its identifier string or by number. What the identifiers look like is asset data.

### The military tab of the town overview (`UISoldierOverview`)

Opened by the game's "Toggle Military Companies Menu" key (`hotkeys.toggleSoldierManagementMenu`, `ToggleSoldierMenuSignal`, `UIWindowManager.ToggleSoldierManagementMenu`, `UIWindowManager.cs:347`) or the panel's button. Title "Military Companies". The mod's F8.

- Totals: active soldiers, capacity, monthly expenses (`activeSoldiersTotalText`, `soldierCapacityTotalText`, `monthlyExpensesTotalText`). Bare numbers; labels are prefab text.
- Two categories, "Infantry" and "Cavalry" (`UISoldierOverviewUnitCategory`, a name and a header image), each with a line per soldier type: plural name and count (`UISoldierOverviewUnitTotals`). Siege types get no category.
- A card per company (`UISoldierOverviewMilitaryCompany`):
  - name as an input field, Rename button (`OnRenameClick`, `:162`).
  - soldier count and capacity, monthly cost, morale "NN%" (coloured).
  - veterancy stars and icon, with no tooltip on this card: the value is only in `combatManager.GetVeterancy(company)`.
  - banner image and the barracks' portrait image.
  - the unnamed button to its barracks (`findBuildingButton`, `OnFindBuildingClick`, `:186`): clears the selection, moves the camera to the barracks and selects it. This is the button the devlog notes.
  - a line per division with soldiers (`UISoldierOverviewDivisionInfo`): plural type name, count, and alert icons (`UISoldierOverviewDivisionAlertDisplay`): wounded, no melee weapon, no ranged weapon, no ammo, no armor, no shield. An icon is on when any soldier in the division has the flag. The icons are switched through `DynamicSprite.objectIsDisabled` where they have that component, not `SetActive`, so "is it active" will not tell. Read the flags from the soldiers' `widgetBlackboard` instead.
- `UISoldierOverviewUnassignedPatrollers`, `UIMilitaryCompanyOverview`, `UISoldierInfo`, `UISoldierInfoEntry` are empty or stubs. "Patrolling" is unused.

### The bottom bar of company buttons (`UIBottomMiddleBar`, `UIMilitaryCompanyButton`)

- One button per active company that has at least one soldier, in the order of `activeMilitaryCompaniesRO`.
- A button is a `Toggle` showing the banner and a soldier type icon (infantry, ranged or cavalry by `primaryType`). No name, no text.
- Hovering (`OnPointerEnter`, `UIMilitaryCompanyButton.cs:175`) enlarges it and shows a small panel: "Units" total, and "Infantry", "Archers", "Cavalry" with counts, each only when above zero.
- Click (`OnToggleClicked`, `:197`): turning on selects the company's soldiers (`soldierControls.SelectMilitaryCompany`). Turning off waits 0.6 seconds, then deselects (`DeselectMilitaryCompany`); a second click inside that time selects again instead. The bar keeps each toggle in step with the real selection every frame (`UpdateSelection`, `UIBottomMiddleBar.cs:246`).
- Fit: buttons that do not fit are deactivated (`MatchVisibilityWithGameObjectIsActive`, `:208`). Scroll left and right buttons (`DecrementScroll`, `IncrementScroll`) move `startScrollIndex`; only their image is switched on and off, the buttons stay.
- For the mod: skip the bar and list companies from `activeMilitaryCompaniesRO`, selecting through `SoldierControls`, or press the toggles and page with the scroll buttons. Either way the name must come from `militaryCompany.name`.

### The professions window

- A "Military" category (`UIProfessionCategory_Military`) holds the Guard and Soldier rows (from `UIProfessionWindowRecord` data).
- The Soldier row's plus and minus are never usable (`UIProfessionListWindow.cs:736-740`): soldiers come only from a barracks. Trainees would count on the soldier row.
- The Guard row works like any profession.

## What the generic reader would miss

- Every banner: bottom bar buttons, overview cards, the barracks block, the transfer and banner pickers.
- The bottom bar buttons as a whole: no text, counts only on hover.
- The soldier type icon on a company button.
- Veterancy: stars by fill amount and an icon. Only the barracks block has a tooltip, and it gives the bonuses, not the level.
- Morale's colour (the number is text).
- Division alert icons, switched by `DynamicSprite.objectIsDisabled`.
- The cross-out over an untrainable type, and the Recruit popup itself, both switched by `Canvas.enabled`.
- The pulsing Recruit button (free places).
- The "selected" highlight on a recruit option.
- Plus and minus on recruit options, previous and next in the two pickers, the fold buttons of soldier lists, the find-barracks button: probably unnamed.
- The building portrait on an overview card.
- Warning icons over a barracks on the map (no weapons, no armor, no ammo, unpaid): map widgets, to be read from `DefensiveBuildingWidgetBlackboard` and `buildingWidgetBlackboard.hasNoFunds`.
- The monument's Taunt Raiders button and stats, if they sit on a map widget.

## Strings

Company and panel:

- `SoldierManagement_Title`: Military Companies
- `SoldierManagement_ButtonText_Train`: Train
- `SoldierManagement_ArmorTypeAdded`: Able to equip {0}
- `SoldierManagement_Patrolling`: Patrolling (unused)
- `SoldierManagement_TrainFailureReason_Capacity`: The town is at capacity for this unit type
- `SoldierManagement_TrainFailureReason_Gold`: More gold is needed to train this unit
- `SoldierManagement_TrainFailureReason_NotEnoughHorses`: Not enough horses
- `SoldierManagement_TrainFailureReason_NotEnoughVillagers`: Not enough villagers are available for training
- `SoldierManagement_TrainFailureReason_Stables`: There are no horses available for this unit to be trained
- `SoldierManagement_TrainFailureReason_TrainingBuilding`: A {0} is required in order to train this unit
- `UIMilitaryCompany_RecruitButton`: Recruit
- `UIMilitaryCompany_TransferButton`: Transfer Soldiers
- `UIMilitaryCompany_TransferableCount`: Transferable Count:
- `UIMilitaryCompany_NoValidCompaniesForTransfer`: No Valid Companies For Transfer
- `UIMilitaryCompany_ChangeBannerButton`: Change Company Banner
- `UIMilitaryCompany_NoBannersAvailable`: No Banners Available
- `UIMilitaryCompany_RenameCompany`: Rename Military Company
- `UIMilitaryCompany_MilitaryCompaniesOverviewButton`: Military Companies Window
- `UIMilitaryCompany_Morale`: Morale:
- `UIMilitaryCompany_Veterancy`: Veterancy:
- `UIMilitaryCompany_Veterancy_Tooltip`: As members of the company gain experience in battle, their veterancy makes them more formidable combatants:
- `UIMilitaryCompany_Veterancy_DamageBonus`: {0}% Increased Damage
- `UIMilitaryCompany_Veterancy_HealthBonus`: {0}% Increased Health
- `UIMilitaryCompany_Tooltip_Veterancy`: Veterancy provides bonuses to soldier damage and health. It is earned through experience in combat against raiders and invading armies.
- `UITopBar_CombatEffectivenessLabel`: Combat Efficiency:
- `BuildingInfo_ButtonDisband`: Disband Company
- `BuildingInfo_ButtonFlagCombat`: Flag Combat Area
- `BuildingInfo_RecruitmentCost`: Recruitment Cost:
- `RecurringExpense_Frequency_Monthly`: Monthly Cost:
- `Building_Modal_DisbandConfirmation_Title`: Confirm Disband
- `Building_Modal_DisbandConfirmation_Text`: Are you sure you wish to disband? Disbanding will fire all workers from the building!
- `Building_ModalDelete_Text_SoldierDisband`: Are you sure you want to delete this {0}? The occupying military company will be disbanded.
- `ModalRuinsClear_DisbandCompany`: Warning: Clearing this rubble will disband the military company. Do you still wish to clear it?
- `ResidencePanel_GarrisonedVillager`: Garrisoned Villagers:
- `SoldierStance_Retreat`: Retreat to Garrison
- `ResourceInfo_Button_DisbandCompany`: Disband Company
- `ResourceInfo_Button_RetreatToBarracks`: Retreat To Barracks
- `ResourceInfo_Button_DestroyCombatFlag`: Return to Barracks
- `ResourceInfo_Title_CombatFlag`: Combat Flag. `ResourceInfo_Description_CombatFlag`: A meeting point for soldiers.
- `Hotkey_ToggleSoldierManagementMenu`: Toggle Military Companies Menu
- `Minimap_ToggleMilitaryBanners`: Toggle Military Banners
- `UIProfessionCategory_Military`, `Policies_Military`, `Achievements_Military`: Military

Company button hover panel:

- `MilitaryCompanyButton_Units`: Units
- `MilitaryCompanyButton_Infantry`: Infantry
- `MilitaryCompanyButton_Archers`: Archers
- `MilitaryCompanyButton_Cavalry`: Cavalry

Categories:

- `SoldierCategory_Infantry`: Infantry. `SoldierCategory_Cavalry`: Cavalry. `SoldierCategory_Siege`: Siege. `SoldierCategory_Units`: Units.

Soldier types:

- `SoldierType_LightInfantry`: Light Infantry. Desc: Basic melee infantry unit. Can equip weapons, hauberks, and shields.
- `SoldierType_HeavyInfantry`: Heavy Infantry. Desc: Heavy melee infantry unit. Can equip weapons, heavy weapons, hauberks, platemail, and shields.
- `SoldierType_Archer`: Archer, plural Archers. Desc: Ranged infantry unit. Can equip bows and crossbows and carries additional arrows. `_DescUpgraded`: ...bows, crossbows, and hauberks...
- `SoldierType_Pikeman`: Pikeman, plural Pikemen. Desc: Specialized melee infantry unit that excels against enemy cavalry. Can equip weapons, heavy weapons, hauberks, and platemail. Cannot equip shields.
- `SoldierType_Horseman`: Horseman, plural Horsemen. Desc: Fast cavalry unit that excels at closing the distance to enemy archers and catapults. Can equip weapons, shields, and hauberks.
- `SoldierType_Lancer`: Lancer, plural Lancers. Desc: Powerful cavalry unit that excels at shattering enemy ranks. Slower and heavier armored than Horsemen. Can equip weapons, heavy weapons, hauberks, and platemail.
- `SoldierType_Catapult`: Catapult. Desc: Long range siege weapon capable of causing devastation in an area, but fires slowly.
- Light and heavy infantry have no plural term; the code falls back to the singular.

Company names: `MilitaryCompanyNames/MilitaryCompany_Name_01` to `_35` (Wolf Company, Fox Company, Bear Company, and so on).

Buildings:

- `BuildersData_DisplayName_Barracks`: Barracks. Desc: Soldiers are trained and housed in the barracks, which also serves as a defensive structure. Soldiers are needed to deal with more heavily armored attackers and siege rams.
- `BuildersData_DisplayName_Barracks_Tier2`: Fort.
- `BuildersData_DisplayName_CavalryStable`: Cavalry Stable. Desc: Horsemen and Lancers are trained and housed in the cavalry stable, which also serves as a defensive structure.
- `BuildersData_DisplayName_Stable`: Stable; `_Tier2`: Large Stable. Desc: With a stable, horses can be raised for the training of Horsemen and Lancers. Horses must be purchased from a visiting trader at the trading post.
- `BuildersData_DisplayName_Armory`: Armory; `_Tier2`: Arsenal. Desc: A building where armor is made.
- `BuildersData_DisplayName_MonumentMilitary`: Military Monument.

Monument:

- `MilitaryMonument_TauntBtnText`: Taunt Raiders
- `MilitaryMonument_RaiderSpawnActive`: Enemies are targeting the town, taunting is temporarily disabled
- `MilitaryMonument_Cooldown`: Cooldown:. `MilitaryMonument_CooldownDays`: {0} Days
- `MilitaryMonument_Victories`: Victories:. `MilitaryMonument_Health`: Health:. `MilitaryMonument_Damage`: Damage:. `MilitaryMonument_RaidSize`: Raid Size:
- `MilitaryMonument_ChangeBannerButton`: Change Banner
- `MilitaryMonument_EffectTitle_01`: Escalating Conflict. `_EffectDescr_01`: Taunted raiders become stronger with each of your victories
- `MilitaryMonument_EffectTitle_02`: Hardened by Strife. `_EffectDescr_02`: Soldiers gain veterancy 100% faster
- `UIVictory_VictoryText_Military`: You Have Attained A Military Victory!

Occupations and states:

- `VillagerOccupation_Soldier`: Soldier (a soldier's occupation line is its type name instead, `VillagerOccupationSoldier.GetOccupationString`, `:687`)
- `VillagerOccupation_TransitionToSoldier`: Soldier Trainee
- `VillagerOccupation_Guard`: Guard. `VillagerOccupation_Deserter`: Deserter. `VillagerOccupation_Hunter`: Hunter.
- `VillagerState_Garrisoning`: Garrisoning. `VillagerState_Guarding`: Guarding. `VillagerState_Wounded`: Wounded. `VillagerState_DesertingVillage`: Deserting Village. `VillagerState_GatheringArrows`: Gathering Arrows (and the same for crossbows, heavy weapons, crude weapons).

Warnings:

- `UIWidget_VillagerStatus_NoMeleeWeapon`: Villager has no melee weapon! Melee combat effectiveness will be diminished!
- `UIWidget_VillagerStatus_NoRangedWeapon`: Villager has no ranged weapon! Ranged attacks are impossible!
- `UIWidget_VillagerStatus_NoAmmo`: Villager has no ammo for their ranged weapon! Ranged attacks will be impossible until more is collected!
- `UIWidget_VillagerStatus_NoArmor`: Villager has no armor! Incoming damage will not be reduced at all!
- `UIWidget_VillagerStatus_NoShield`: Villager has no shield! Incoming damage will not be blocked!
- `UIWidget_VillagerStatus_Wounded`: This villager is wounded and will soon die if not taken to a healer!
- `UIWidget_NoFunds_DefensiveBuilding`: This building has periodic expenses that could not be paid! Unpaid soldiers may eventually abandon their post, or desert the village altogether!
- `DF_PlayerTip_HasArmor`: Some of your soldiers lack armor. Superior armor reduces the risk of festering wounds and rabies infections.

Expenses:

- `ExpenseManager_Type_SoldierRecruitment`: Soldier Recruitment. `ExpenseManager_Type_SoldierTraining`: Soldier Training. `ExpenseManager_Type_GuardTraining`: Guard Training.

Items:

- Crude Weapons (`ItemDescription_SimpleWeapon`), Weapons, Heavy Weapons, Arrows, Crossbows, Shields, Hauberks, Platemail Armor, Horses. Each has `ItemDescription_*`, `ItemDescriptionSingular_*`, `ResourceInfo_Title_*`, `ResourceInfo_Description_*`.

Many labels in these windows (the totals' captions, "Upkeep", cost captions) are set in the prefabs, not in code. Their keys can only be found live.

## Events and notifications

- `RecruitedUnitsEvent(numRecruitedUnits, soldierType)`: raised by Train. Listeners: `StatsManager` (achievements "Recruit 12 / 50 / 100 military units") and `CombatManager.OnUnitsRecruited`. No notification is shown.
- `SoldierGroupDesertionEvent(deserterGroup)`: raised when an unpaid soldier deserts. `UIBlurbDisplay.OnSoldierGroupDesertionEvent` (`UIBlurbDisplay.cs:1571`) shows the blurb.
- The unpaid blurb, `SoldierDeserterBlurbContainer`, `BlurbType.Soldier_Deserted` ("Soldier Deserted" in the notification settings):
  - title "Soldiers Are Unpaid!" (`Blurb_UnpaidSoldiers_Title`).
  - text: "Soldiers who continue to be unpaid may decide to leave the village." with no deserters yet; "A soldier has left the village after being unpaid. Continuing to fail to pay soldiers may result in further desertions."; or "{0} soldiers have left the village after being unpaid. ...".
  - Also raised without an event: every 20 seconds `UIBlurbDisplay.Update` (`:241`) shows it as a critical blurb while any company has `numConsecutiveMonthsWithoutPay > 0`, and takes it down when none has.
  - Clicking it moves the camera to a deserter, cycling. Its place for the mod: a deserter's cell when there is one, else nothing.
  - It goes through `UIBlurbDisplay.InstantiateNewBlurb`, which the mod already hooks, so it will be spoken. A critical blurb that is taken down later is not announced.
- `VictoryEvent(VictoryType.Military)` when the monument is placed.
- `VillagerDiedEvent` is what removes a dead soldier from its company.
- `MilitaryCompany.onNameChange` and `onBannerChange` are plain delegates, not bus events.
- There is no event for a company being created, abandoned, adopted or disbanded, and none for a soldier joining. The mod would see those only by reading the lists.

## To check live

- Each soldier type's data: training cost, upkeep, weapons and armour lists, `trainingBuilding` and `garrisonBuilding` (tag and tier), `arrowCapacity`, `usesShields`.
- `buildingMilitaryData`: which types the Barracks, Fort and Cavalry Stable take. Whether any building takes the catapult; `siegeSoldiersRO` contents.
- `maxWorkers` of each barracks tier.
- That recruits are soldiers at once, with no "Soldier Trainee" stage.
- `veterancyRankKillRequirements` and the two per-level bonuses; how many stars there are.
- What the banner `identifier` strings look like (usable as banner names or not), and how many there are.
- The barracks panel on the rig, through the generic reader: which buttons have text, which only a tooltip, which nothing (flag, jump, retreat, rename, recruit, transfer, banner, disband, the Military Companies Window button, plus and minus, previous and next, fold arrows).
- The prefab labels and their keys in the company block, the Recruit popup and the military tab (upkeep, cost and total captions).
- Whether the reader treats `Canvas.enabled = false` as hidden: the Recruit popup and the soldier lists depend on it.
- Whether the Recruit popup has a close control.
- How the division alert icons look to the reader (`DynamicSprite.objectIsDisabled`).
- Where `UISubWidgetMonumentControls` lives: over the monument on the map or in its panel. How Taunt Raiders is reached.
- The transfer flow end to end with two barracks, and whether its camera jump upsets the map cursor.
- Renaming a company: the name field needs a real keyboard (the rig cannot type into TextMeshPro fields; the owner checks).
- The game's default key for "Toggle Military Companies Menu" (asset data) and that the mod's F8 sends the same signal.
- The Military category of the professions window: that it holds exactly Guard and Soldier.
- The unpaid flow: run out of gold with soldiers, see the blurb's wording and a desertion.
- Destroying a barracks with soldiers: the abandoned company, its flag, and a new barracks adopting it.
- Whether the bottom bar's hover panel appears under the mod's focus hover, and whether pressing a company toggle through the mod selects without the 0.6 second double-click side effects.
