# Raid data, read from the live game

Game version 1.1.2a (Mono), read on the rig on 2026-12-20 from `combatManager.raiderDifficulties`. These numbers live in assets, not code.

How to read a line:

- A raid: its name, the first year it can come, the villager counts it is eligible between (minus 1 means no cap), its weight in the draw, its cooldown in months, its size as a share of the villager count, how many of its groups spawn, its chance to ask for ransom first, whether it is an invading army, and the ransom gold (a base, plus gold per villager, times a share).
- A group under a raid: its name, its weight in the split of the raid's size, the share of the group left at which it retreats, its loot quota, how many battering rams and catapults it brings, and its unit kinds each with its weight in the group.
- The four entries are indexed None, Easy, Medium, Hard. The settings value "Hard" used index 2 in the rig's save, so the settings names sit one step below the asset names. Index 0 is pacifist or raiders disabled.

## Index 0: RaiderDifficulty_None

- Months between raids: 1 to 1.
- Months of the year a raid can start: 5 to 9.
- Limit: 0 raids in 1 years.
- Raids defined: 0. Monument raids: 1. Camp raids: 0. Large camp raids: 0.
- Life: small camp 0, large camp 0, camp tower 0.

## Index 1: RaiderDifficulty_Easy

- Months between raids: 32 to 48.
- Months of the year a raid can start: 5 to 9.
- Limit: 2 raids in 9 years.
- Raids defined: 5. Monument raids: 1. Camp raids: 5. Large camp raids: 4.
- Life: small camp 1500, large camp 3000, camp tower 700.

- RaidIncursion_Weak: from year 8, villagers 10 to 250, weight 50, cooldown 24 months, size 0.17 of villagers, rule SpawnAllGroups, groups 1 to 1, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_MostlyThieves: weight 10, retreats at 0.2 left, quota 0.5, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 18, Raider Brawler 24, Raider Brawler 25, Raider Thief 18, Raider Warrior 8.
- RaidIncursion_Tiny: from year 12, villagers 80 to -1, weight 40, cooldown 28 months, size 0.14 of villagers, rule SpawnAllGroups, groups 1 to 1, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_MostlyThieves: weight 10, retreats at 0.2 left, quota 0.5, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 18, Raider Brawler 24, Raider Brawler 25, Raider Thief 18, Raider Warrior 8.
- RaidIncursion_Medium_Weak: from year 20, villagers 250 to -1, weight 40, cooldown 28 months, size 0.16 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_MostlyThieves: weight 70, retreats at 0.2 left, quota 0.5, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 18, Raider Brawler 24, Raider Brawler 25, Raider Thief 18, Raider Warrior 8.
  - RaidGroup_BrawlerMix: weight 30, retreats at 0.22 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 20, Raider Brawler 30, Raider Brawler 30, Raider Archer 15, Raider Warrior 5, Raider Warrior 5.
- RaidIncursion_Medium: from year 50, villagers 450 to -1, weight 10, cooldown 36 months, size 0.18 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_Medium_Brawler-Warrior: weight 60, retreats at 0.19 left, quota 0.8, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 15, Raider Brawler 20, Raider Brawler 20, Raider Warrior 15, Raider Warrior 15, Raider Archer 15, Raider Archer 15, Raider Shieldbearer 2.
  - RaidGroup_BrawlerMix: weight 40, retreats at 0.22 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 20, Raider Brawler 30, Raider Brawler 30, Raider Archer 15, Raider Warrior 5, Raider Warrior 5.
- RaidIncursion_Large_Weak: from year 45, villagers 500 to -1, weight 10, cooldown 36 months, size 0.17 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 0.5, invading army no, ransom gold base 300 plus 1 per villager times 0.5.
  - RaidGroup_MostlyThieves: weight 50, retreats at 0.2 left, quota 0.5, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 18, Raider Brawler 24, Raider Brawler 25, Raider Thief 18, Raider Warrior 8.
  - RaidGroup_Siege_Weak: weight 50, retreats at 0.3 left, quota 0.6, rams 1 to 1, catapults 0 to 1. Units: Raider Thief 20, Raider Brawler 25, Raider Brawler 25, Raider Warrior 10, Raider Warrior 10, Raider Archer 10.
## Index 2: RaiderDifficulty_Medium

- Months between raids: 24 to 48.
- Months of the year a raid can start: 5 to 9.
- Limit: 2 raids in 7 years.
- Raids defined: 14. Monument raids: 1. Camp raids: 5. Large camp raids: 4.
- Life: small camp 1700, large camp 3800, camp tower 800.

- RaidIncursion_Tiny: from year 5, villagers 10 to 100, weight 12, cooldown 24 months, size 0.14 of villagers, rule SpawnAllGroups, groups 1 to 1, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_MostlyThieves: weight 10, retreats at 0.2 left, quota 0.5, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 18, Raider Brawler 24, Raider Brawler 25, Raider Thief 18, Raider Warrior 8.
- RaidIncursion_Weak: from year 7, villagers 10 to 200, weight 20, cooldown 24 months, size 0.17 of villagers, rule SpawnAllGroups, groups 1 to 1, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_MostlyThieves: weight 10, retreats at 0.2 left, quota 0.5, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 18, Raider Brawler 24, Raider Brawler 25, Raider Thief 18, Raider Warrior 8.
- RaidIncursion_Early: from year 10, villagers 120 to 200, weight 30, cooldown 24 months, size 0.25 of villagers, rule SpawnAllGroups, groups 1 to 1, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_BrawlerMix: weight 70, retreats at 0.22 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 20, Raider Brawler 30, Raider Brawler 30, Raider Archer 15, Raider Warrior 5, Raider Warrior 5.
  - RaidGroup_MostlyThieves: weight 30, retreats at 0.2 left, quota 0.5, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 18, Raider Brawler 24, Raider Brawler 25, Raider Thief 18, Raider Warrior 8.
- RaidIncursion_Medium_Weak: from year 14, villagers 100 to 400, weight 20, cooldown 24 months, size 0.16 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_MostlyThieves: weight 70, retreats at 0.2 left, quota 0.5, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 18, Raider Brawler 24, Raider Brawler 25, Raider Thief 18, Raider Warrior 8.
  - RaidGroup_BrawlerMix: weight 30, retreats at 0.22 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 20, Raider Brawler 30, Raider Brawler 30, Raider Archer 15, Raider Warrior 5, Raider Warrior 5.
- RaidIncursion_Medium: from year 18, villagers 250 to 600, weight 25, cooldown 24 months, size 0.18 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_Medium_Brawler-Warrior: weight 60, retreats at 0.19 left, quota 0.8, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 15, Raider Brawler 20, Raider Brawler 20, Raider Warrior 15, Raider Warrior 15, Raider Archer 15, Raider Archer 15, Raider Shieldbearer 2.
  - RaidGroup_BrawlerMix: weight 40, retreats at 0.22 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 20, Raider Brawler 30, Raider Brawler 30, Raider Archer 15, Raider Warrior 5, Raider Warrior 5.
- RaidIncursion_Small_Cav: from year 20, villagers 200 to 500, weight 12, cooldown 36 months, size 0.1 of villagers, rule SpawnAllGroups, groups 1 to 1, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_CavRaid: weight 100, retreats at 0.2 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Warrior 15, Raider Warrior 15, Raider Horseman 30, Raider Thief 10, Raider Thief 10.
- RaidIncursion_Small_Elite: from year 24, villagers 280 to -1, weight 10, cooldown 48 months, size 0.14 of villagers, rule SpawnAllGroups, groups 1 to 1, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_Assault_Hard: weight 100, retreats at 0.12 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 10, Raider Brawler 10, Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 8, Raider Thief 8, Raider Thief 8.
- RaidIncursion_Large_Weak: from year 26, villagers 300 to -1, weight 30, cooldown 36 months, size 0.17 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 0.5, invading army no, ransom gold base 300 plus 1 per villager times 0.5.
  - RaidGroup_MostlyThieves: weight 50, retreats at 0.2 left, quota 0.5, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 18, Raider Brawler 24, Raider Brawler 25, Raider Thief 18, Raider Warrior 8.
  - RaidGroup_Siege_Weak: weight 50, retreats at 0.3 left, quota 0.6, rams 1 to 1, catapults 0 to 1. Units: Raider Thief 20, Raider Brawler 25, Raider Brawler 25, Raider Warrior 10, Raider Warrior 10, Raider Archer 10.
- RaidIncursion_Medium_Hard: from year 32, villagers 400 to -1, weight 15, cooldown 36 months, size 0.16 of villagers, rule RandomlySpawnGroups, groups 1 to 2, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_Assault_Hard: weight 40, retreats at 0.12 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 10, Raider Brawler 10, Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 8, Raider Thief 8, Raider Thief 8.
  - RaidGroup_Assault: weight 20, retreats at 0.2 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 15, Raider Brawler 15, Raider Warrior 10, Raider Warrior 10, Raider Shieldbearer 3, Raider Archer 15, Raider Thief 12, Raider Pikeman 5, Raider Pikeman 5.
  - RaidGroup_BrawlerMix_Hard: weight 20, retreats at 0.2 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 4, Raider Archer 30, Raider Thief 10, Raider Thief 8, Raider Pikeman 4, Raider Pikeman 4.
  - RaidGroup_Ranged_Med: weight 20, retreats at 0.3 left, quota 0.33, rams 0 to 0, catapults 0 to 0. Units: Raider Archer 50, Raider Warrior 15, Raider Warrior 15, Raider Archer 20.
- RaidIncursion_Large: from year 45, villagers 500 to -1, weight 20, cooldown 48 months, size 0.18 of villagers, rule RandomlySpawnGroups, groups 1 to 3, ransom chance 0.3, invading army no, ransom gold base 500 plus 2 per villager times 0.5.
  - RaidGroup_Assault: weight 30, retreats at 0.2 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 15, Raider Brawler 15, Raider Warrior 10, Raider Warrior 10, Raider Shieldbearer 3, Raider Archer 15, Raider Thief 12, Raider Pikeman 5, Raider Pikeman 5.
  - RaidGroup_Assault_Hard: weight 30, retreats at 0.12 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 10, Raider Brawler 10, Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 8, Raider Thief 8, Raider Thief 8.
  - RaidGroup_Assault_Harder: weight 20, retreats at 0.14 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Pikeman 10, Raider Pikeman 10, Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 8, Raider Archer 20, Raider Thief 8, Raider Thief 8, Raider Warmaster 1.
  - RaidGroup_Ranged_Med: weight 30, retreats at 0.3 left, quota 0.33, rams 0 to 0, catapults 0 to 0. Units: Raider Archer 50, Raider Warrior 15, Raider Warrior 15, Raider Archer 20.
- RaidIncursion_Small_Cav_Hard: from year 48, villagers 500 to -1, weight 5, cooldown 72 months, size 0.14 of villagers, rule SpawnAllGroups, groups 1 to 1, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_CavRaid_Hard: weight 100, retreats at 0.15 left, quota 0.7, rams 0 to 1, catapults 0 to 0. Units: Raider Horseman 40, Raider Horseman 10, Raider Pikeman 10, Raider Pikeman 10, Raider Shieldbearer 4, Raider Thief 10.
- RaidIncursion_Large_Siege: from year 56, villagers 600 to -1, weight 10, cooldown 72 months, size 0.19 of villagers, rule SpawnAllGroups, groups 2 to 4, ransom chance 0.3, invading army no, ransom gold base 500 plus 2 per villager times 0.5.
  - RaidGroup_Siege: weight 40, retreats at 0.28 left, quota 0.6, rams 1 to 2, catapults 1 to 1. Units: Raider Thief 10, Raider Brawler 15, Raider Brawler 15, Raider Warrior 15, Raider Warrior 15, Raider Shieldbearer 8, Raider Warmaster 2, Raider Archer 15, Raider Horseman 8.
  - RaidGroup_Assault: weight 30, retreats at 0.2 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 15, Raider Brawler 15, Raider Warrior 10, Raider Warrior 10, Raider Shieldbearer 3, Raider Archer 15, Raider Thief 12, Raider Pikeman 5, Raider Pikeman 5.
  - RaidGroup_Ranged_Med: weight 30, retreats at 0.3 left, quota 0.33, rams 0 to 0, catapults 0 to 0. Units: Raider Archer 50, Raider Warrior 15, Raider Warrior 15, Raider Archer 20.
  - RaidGroup_Ranged_Med: weight 30, retreats at 0.3 left, quota 0.33, rams 0 to 0, catapults 0 to 0. Units: Raider Archer 50, Raider Warrior 15, Raider Warrior 15, Raider Archer 20.
  - RaidGroup_Ranged_Hard: weight 30, retreats at 0.25 left, quota 0.33, rams 0 to 0, catapults 0 to 1. Units: Raider Archer 28, Raider Warrior 8, Raider Warrior 8, Raider Pikeman 8, Raider Pikeman 8, Raider Archer 40.
- RaidIncursion_InvadingArmy_Moderate: from year 68, villagers 600 to -1, weight 10, cooldown 72 months, size 0.14 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 1, invading army yes, ransom gold base 1000 plus 2 per villager times 0.55.
  - RaidGroup_InvadingArmy_Mix: weight 80, retreats at 0.2 left, quota 0, rams 1 to 3, catapults 0 to 2. Units: Invader Arbalest 25, Invader Footman 50, Invader Heavy Infantry 20, Invader Champion 5.
  - RaidGroup_InvadingArmy_Ranged: weight 20, retreats at 0.2 left, quota 0, rams 1 to 2, catapults 1 to 2. Units: Invader Arbalest 70, Invader Footman 15, Invader Heavy Infantry 5, Invader Pikeman 15.
- RaidIncursion_InvadingArmy_Large: from year 75, villagers 750 to -1, weight 8, cooldown 72 months, size 0.17 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 1, invading army yes, ransom gold base 1200 plus 3 per villager times 0.75.
  - RaidGroup_InvadingArmy_Mix: weight 80, retreats at 0.2 left, quota 0, rams 1 to 3, catapults 0 to 2. Units: Invader Arbalest 25, Invader Footman 50, Invader Heavy Infantry 20, Invader Champion 5.
  - RaidGroup_InvadingArmy_CavHard: weight 20, retreats at 0.18 left, quota 0, rams 0 to 1, catapults 0 to 0. Units: Invader Footman 10, Invader Heavy Infantry 10, Invader Champion 5, Raider Heavy Cavalry 75.
  - RaidGroup_InvadingArmy_Ranged: weight 20, retreats at 0.2 left, quota 0, rams 1 to 2, catapults 1 to 2. Units: Invader Arbalest 70, Invader Footman 15, Invader Heavy Infantry 5, Invader Pikeman 15.
## Index 3: RaiderDifficulty_Hard

- Months between raids: 12 to 48.
- Months of the year a raid can start: 5 to 9.
- Limit: 3 raids in 8 years.
- Raids defined: 16. Monument raids: 1. Camp raids: 5. Large camp raids: 4.
- Life: small camp 1800, large camp 4000, camp tower 900.

- RaidIncursion_Early: from year 3, villagers 1 to 40, weight 20, cooldown 12 months, size 0.25 of villagers, rule SpawnAllGroups, groups 1 to 1, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_BrawlerMix: weight 70, retreats at 0.22 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 20, Raider Brawler 30, Raider Brawler 30, Raider Archer 15, Raider Warrior 5, Raider Warrior 5.
  - RaidGroup_MostlyThieves: weight 30, retreats at 0.2 left, quota 0.5, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 18, Raider Brawler 24, Raider Brawler 25, Raider Thief 18, Raider Warrior 8.
- RaidIncursion_Early_Hard: from year 5, villagers 32 to 70, weight 30, cooldown 24 months, size 0.3 of villagers, rule SpawnAllGroups, groups 1 to 1, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_BrawlerMix_Hard: weight 70, retreats at 0.2 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 4, Raider Archer 30, Raider Thief 10, Raider Thief 8, Raider Pikeman 4, Raider Pikeman 4.
  - RaidGroup_Medium_Brawler-Warrior: weight 30, retreats at 0.19 left, quota 0.8, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 15, Raider Brawler 20, Raider Brawler 20, Raider Warrior 15, Raider Warrior 15, Raider Archer 15, Raider Archer 15, Raider Shieldbearer 2.
- RaidIncursion_Medium: from year 8, villagers 60 to 90, weight 30, cooldown 24 months, size 0.18 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_Medium_Brawler-Warrior: weight 60, retreats at 0.19 left, quota 0.8, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 15, Raider Brawler 20, Raider Brawler 20, Raider Warrior 15, Raider Warrior 15, Raider Archer 15, Raider Archer 15, Raider Shieldbearer 2.
  - RaidGroup_BrawlerMix: weight 40, retreats at 0.22 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 20, Raider Brawler 30, Raider Brawler 30, Raider Archer 15, Raider Warrior 5, Raider Warrior 5.
- RaidIncursion_Medium_Hard_Early: from year 12, villagers 80 to 180, weight 40, cooldown 48 months, size 0.17 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_Medium_Brawler-Warrior: weight 50, retreats at 0.19 left, quota 0.8, rams 0 to 0, catapults 0 to 0. Units: Raider Thief 15, Raider Brawler 20, Raider Brawler 20, Raider Warrior 15, Raider Warrior 15, Raider Archer 15, Raider Archer 15, Raider Shieldbearer 2.
  - RaidGroup_Assault_Early: weight 50, retreats at 0.2 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 12, Raider Brawler 12, Raider Warrior 15, Raider Warrior 15, Raider Archer 10, Raider Thief 10.
- RaidIncursion_Small_Elite: from year 12, villagers 100 to 200, weight 20, cooldown 36 months, size 0.14 of villagers, rule SpawnAllGroups, groups 1 to 1, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_Assault_Hard: weight 100, retreats at 0.12 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 10, Raider Brawler 10, Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 8, Raider Thief 8, Raider Thief 8.
- RaidIncursion_Small_Cav: from year 16, villagers 180 to 280, weight 20, cooldown 36 months, size 0.1 of villagers, rule SpawnAllGroups, groups 1 to 1, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_CavRaid: weight 100, retreats at 0.2 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Warrior 15, Raider Warrior 15, Raider Horseman 30, Raider Thief 10, Raider Thief 10.
- RaidIncursion_Medium_Hard: from year 18, villagers 200 to 300, weight 20, cooldown 24 months, size 0.16 of villagers, rule RandomlySpawnGroups, groups 1 to 2, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_Assault_Hard: weight 40, retreats at 0.12 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 10, Raider Brawler 10, Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 8, Raider Thief 8, Raider Thief 8.
  - RaidGroup_Assault: weight 20, retreats at 0.2 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 15, Raider Brawler 15, Raider Warrior 10, Raider Warrior 10, Raider Shieldbearer 3, Raider Archer 15, Raider Thief 12, Raider Pikeman 5, Raider Pikeman 5.
  - RaidGroup_BrawlerMix_Hard: weight 20, retreats at 0.2 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 4, Raider Archer 30, Raider Thief 10, Raider Thief 8, Raider Pikeman 4, Raider Pikeman 4.
  - RaidGroup_Ranged_Med: weight 20, retreats at 0.3 left, quota 0.33, rams 0 to 0, catapults 0 to 0. Units: Raider Archer 50, Raider Warrior 15, Raider Warrior 15, Raider Archer 20.
- RaidIncursion_Medium_Harder: from year 22, villagers 250 to 400, weight 15, cooldown 24 months, size 0.16 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_Assault_Harder: weight 50, retreats at 0.14 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Pikeman 10, Raider Pikeman 10, Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 8, Raider Archer 20, Raider Thief 8, Raider Thief 8, Raider Warmaster 1.
  - RaidGroup_CavRaid: weight 20, retreats at 0.2 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Warrior 15, Raider Warrior 15, Raider Horseman 30, Raider Thief 10, Raider Thief 10.
  - RaidGroup_Ranged_Med: weight 30, retreats at 0.3 left, quota 0.33, rams 0 to 0, catapults 0 to 0. Units: Raider Archer 50, Raider Warrior 15, Raider Warrior 15, Raider Archer 20.
- RaidIncursion_Large: from year 28, villagers 300 to -1, weight 20, cooldown 28 months, size 0.18 of villagers, rule RandomlySpawnGroups, groups 1 to 3, ransom chance 0.3, invading army no, ransom gold base 500 plus 2 per villager times 0.5.
  - RaidGroup_Assault: weight 30, retreats at 0.2 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 15, Raider Brawler 15, Raider Warrior 10, Raider Warrior 10, Raider Shieldbearer 3, Raider Archer 15, Raider Thief 12, Raider Pikeman 5, Raider Pikeman 5.
  - RaidGroup_Assault_Hard: weight 30, retreats at 0.12 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 10, Raider Brawler 10, Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 8, Raider Thief 8, Raider Thief 8.
  - RaidGroup_Assault_Harder: weight 20, retreats at 0.14 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Pikeman 10, Raider Pikeman 10, Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 8, Raider Archer 20, Raider Thief 8, Raider Thief 8, Raider Warmaster 1.
  - RaidGroup_Ranged_Med: weight 30, retreats at 0.3 left, quota 0.33, rams 0 to 0, catapults 0 to 0. Units: Raider Archer 50, Raider Warrior 15, Raider Warrior 15, Raider Archer 20.
- RaidIncursion_Elite: from year 34, villagers 380 to -1, weight 15, cooldown 36 months, size 0.17 of villagers, rule SpawnAllGroups, groups 2 to 3, ransom chance 0, invading army no, ransom gold base 800 plus 1 per villager times 0.5.
  - RaidGroup_Assault_Hard+Siege: weight 50, retreats at 0.14 left, quota 0.8, rams 2 to 2, catapults 0 to 2. Units: Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 8, Raider Archer 20, Raider Thief 5, Raider Thief 5, Raider Warmaster 3.
  - RaidGroup_CavRaid_Hard: weight 30, retreats at 0.15 left, quota 0.7, rams 0 to 1, catapults 0 to 0. Units: Raider Horseman 40, Raider Horseman 10, Raider Pikeman 10, Raider Pikeman 10, Raider Shieldbearer 4, Raider Thief 10.
  - RaidGroup_Ranged_Med: weight 20, retreats at 0.3 left, quota 0.33, rams 0 to 0, catapults 0 to 0. Units: Raider Archer 50, Raider Warrior 15, Raider Warrior 15, Raider Archer 20.
- RaidIncursion_InvadingArmy_Moderate: from year 40, villagers 450 to -1, weight 8, cooldown 50 months, size 0.14 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 1, invading army yes, ransom gold base 1000 plus 2 per villager times 0.55.
  - RaidGroup_InvadingArmy_Mix: weight 80, retreats at 0.2 left, quota 0, rams 1 to 3, catapults 0 to 2. Units: Invader Arbalest 25, Invader Footman 50, Invader Heavy Infantry 20, Invader Champion 5.
  - RaidGroup_InvadingArmy_Ranged: weight 20, retreats at 0.2 left, quota 0, rams 1 to 2, catapults 1 to 2. Units: Invader Arbalest 70, Invader Footman 15, Invader Heavy Infantry 5, Invader Pikeman 15.
- RaidIncursion_Large_Hard+Siege: from year 48, villagers 400 to -1, weight 10, cooldown 40 months, size 0.19 of villagers, rule SpawnAllGroups, groups 2 to 3, ransom chance 0.3, invading army no, ransom gold base 500 plus 2 per villager times 0.5.
  - RaidGroup_Siege_Hard: weight 30, retreats at 0.2 left, quota 0.75, rams 2 to 3, catapults 1 to 2. Units: Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 18, Raider Warmaster 5, Raider Archer 15, Raider Thief 5, Raider Thief 10, Raider Horseman 15.
  - RaidGroup_Assault_Hard+Siege: weight 50, retreats at 0.14 left, quota 0.8, rams 2 to 2, catapults 0 to 2. Units: Raider Warrior 20, Raider Warrior 20, Raider Shieldbearer 8, Raider Archer 20, Raider Thief 5, Raider Thief 5, Raider Warmaster 3.
  - RaidGroup_Assault: weight 20, retreats at 0.2 left, quota 0.8, rams 1 to 1, catapults 0 to 0. Units: Raider Brawler 15, Raider Brawler 15, Raider Warrior 10, Raider Warrior 10, Raider Shieldbearer 3, Raider Archer 15, Raider Thief 12, Raider Pikeman 5, Raider Pikeman 5.
  - RaidGroup_CavRaid: weight 20, retreats at 0.2 left, quota 0.7, rams 0 to 0, catapults 0 to 0. Units: Raider Warrior 15, Raider Warrior 15, Raider Horseman 30, Raider Thief 10, Raider Thief 10.
  - RaidGroup_Ranged_Hard: weight 20, retreats at 0.25 left, quota 0.33, rams 0 to 0, catapults 0 to 1. Units: Raider Archer 28, Raider Warrior 8, Raider Warrior 8, Raider Pikeman 8, Raider Pikeman 8, Raider Archer 40.
- RaidIncursion_Medium_Cav_Hard: from year 48, villagers 480 to -1, weight 5, cooldown 96 months, size 0.15 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 0, invading army no, ransom gold base 10 plus 1 per villager times 0.5.
  - RaidGroup_CavRaid_Hard: weight 100, retreats at 0.15 left, quota 0.7, rams 0 to 1, catapults 0 to 0. Units: Raider Horseman 40, Raider Horseman 10, Raider Pikeman 10, Raider Pikeman 10, Raider Shieldbearer 4, Raider Thief 10.
- RaidIncursion_InvadingArmy_Large: from year 55, villagers 520 to -1, weight 5, cooldown 60 months, size 0.17 of villagers, rule SpawnAllGroups, groups 1 to 2, ransom chance 1, invading army yes, ransom gold base 1200 plus 3 per villager times 0.75.
  - RaidGroup_InvadingArmy_Mix: weight 80, retreats at 0.2 left, quota 0, rams 1 to 3, catapults 0 to 2. Units: Invader Arbalest 25, Invader Footman 50, Invader Heavy Infantry 20, Invader Champion 5.
  - RaidGroup_InvadingArmy_CavHard: weight 20, retreats at 0.18 left, quota 0, rams 0 to 1, catapults 0 to 0. Units: Invader Footman 10, Invader Heavy Infantry 10, Invader Champion 5, Raider Heavy Cavalry 75.
  - RaidGroup_InvadingArmy_Ranged: weight 20, retreats at 0.2 left, quota 0, rams 1 to 2, catapults 1 to 2. Units: Invader Arbalest 70, Invader Footman 15, Invader Heavy Infantry 5, Invader Pikeman 15.
- RaidIncursion_InvadingArmy_Elite_Large: from year 65, villagers 600 to -1, weight 4, cooldown 72 months, size 0.19 of villagers, rule SpawnAllGroups, groups 2 to 3, ransom chance 1, invading army yes, ransom gold base 2500 plus 9 per villager times 0.95.
  - RaidGroup_InvadingArmy_Elite: weight 60, retreats at 0.18 left, quota 0, rams 2 to 3, catapults 1 to 3. Units: Invader Arbalest 18, Invader Footman 25, Invader Heavy Infantry 20, Invader Champion 8, Raider Heavy Cavalry 20, Invader Pikeman 15.
  - RaidGroup_InvadingArmy_Mix: weight 30, retreats at 0.2 left, quota 0, rams 1 to 3, catapults 0 to 2. Units: Invader Arbalest 25, Invader Footman 50, Invader Heavy Infantry 20, Invader Champion 5.
  - RaidGroup_InvadingArmy_CavHard: weight 30, retreats at 0.18 left, quota 0, rams 0 to 1, catapults 0 to 0. Units: Invader Footman 10, Invader Heavy Infantry 10, Invader Champion 5, Raider Heavy Cavalry 75.
  - RaidGroup_InvadingArmy_Pikes: weight 20, retreats at 0.2 left, quota 0, rams 1 to 3, catapults 0 to 2. Units: Invader Pikeman 60, Invader Footman 30, Invader Heavy Infantry 10, Invader Champion 4.
  - RaidGroup_InvadingArmy_Ranged: weight 30, retreats at 0.2 left, quota 0, rams 1 to 2, catapults 1 to 2. Units: Invader Arbalest 70, Invader Footman 15, Invader Heavy Infantry 5, Invader Pikeman 15.
- RaidIncursion_InvadingArmy_Elite_Large: from year 80, villagers 750 to -1, weight 3, cooldown 96 months, size 0.19 of villagers, rule SpawnAllGroups, groups 2 to 3, ransom chance 1, invading army yes, ransom gold base 2500 plus 9 per villager times 0.95.
  - RaidGroup_InvadingArmy_Elite: weight 60, retreats at 0.18 left, quota 0, rams 2 to 3, catapults 1 to 3. Units: Invader Arbalest 18, Invader Footman 25, Invader Heavy Infantry 20, Invader Champion 8, Raider Heavy Cavalry 20, Invader Pikeman 15.
  - RaidGroup_InvadingArmy_Mix: weight 30, retreats at 0.2 left, quota 0, rams 1 to 3, catapults 0 to 2. Units: Invader Arbalest 25, Invader Footman 50, Invader Heavy Infantry 20, Invader Champion 5.
  - RaidGroup_InvadingArmy_CavHard: weight 30, retreats at 0.18 left, quota 0, rams 0 to 1, catapults 0 to 0. Units: Invader Footman 10, Invader Heavy Infantry 10, Invader Champion 5, Raider Heavy Cavalry 75.
  - RaidGroup_InvadingArmy_Pikes: weight 20, retreats at 0.2 left, quota 0, rams 1 to 3, catapults 0 to 2. Units: Invader Pikeman 60, Invader Footman 30, Invader Heavy Infantry 10, Invader Champion 4.
  - RaidGroup_InvadingArmy_Ranged: weight 30, retreats at 0.2 left, quota 0, rams 1 to 2, catapults 1 to 2. Units: Invader Arbalest 70, Invader Footman 15, Invader Heavy Infantry 5, Invader Pikeman 15.
