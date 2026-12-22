using System;
using System.Collections.Generic;
using FarthestSight.Game;
using UnityEngine;

namespace FarthestSight.Map.Scanner {
	/// <summary>
	/// The settlement's scanner categories and backends, in spoken order:
	/// - Suggested sites for the first Town Center, until it is placed.
	/// - Buildings: every finished building, by the game's build menu categories.
	/// - Construction sites.
	/// - Resources: deposits and pits, forests, forage, fish.
	/// - Animals: wild game, dangerous animals, livestock.
	/// - Raiders: every hostile unit, and the banners of raiders out of sight.
	/// - Places: raider camps, animal dens, herds of wild animals, ruins, salvage and excavation sites.
	/// - Villagers.
	/// - Needs attention: buildings showing one of the game's problem icons, by problem.
	/// Nothing under fog is listed but what is the player's own, and no animal or raider out of view.
	/// </summary>
	internal static class SettlementScan {
		public const string TownSites = "sites";
		public const string Buildings = "buildings";
		public const string Construction = "construction";
		public const string Resources = "resources";
		public const string Animals = "animals";
		public const string Raiders = "raiders";
		public const string Places = "places";
		public const string Villagers = "villagers";
		public const string Attention = "attention";

		// Resources.
		public const string Deposits = "deposits";
		public const string Forests = "forests";
		public const string Forage = "forage";
		public const string Fish = "fish";

		// Animals.
		public const string Game = "game";
		public const string Dangerous = "dangerous";
		public const string Livestock = "livestock";

		// Places.
		public const string Camps = "camps";
		public const string Dens = "dens";
		public const string WildHerds = "herds";
		public const string Ruins = "ruins";
		public const string Salvage = "salvage";
		public const string Excavation = "excavation";
		public const string Exploration = "exploration";

		private static GameManager Manager => FfState.Manager;

		/// <summary>Whether the player has explored a cell.</summary>
		public static bool Explored(Vector2Int cell) {
			// The fog is flat: the cell's middle without its height, which costs a terrain lookup.
			var rect = MapGrid.Rect(cell);
			return Fog.Explored(new Vector3(rect.center.x, 0f, rect.center.y));
		}

		/// <summary>Where to find a thing that covers ground: its middle if that is explored, else the
		/// explored cell of its ground nearest the middle, else its middle, still under fog.</summary>
		public static Vector3 ExploredPart(Vector3 middle, Rect ground, Func<Vector2Int, bool> covers) {
			var centre = MapGrid.CellOf(middle);
			if (centre != null && Explored(centre.Value)) return middle;
			float node = MapGrid.Rect(Vector2Int.zero).width;
			var best = middle;
			float nearest = float.MaxValue;
			for (float x = ground.xMin; x < ground.xMax + node; x += node)
				for (float z = ground.yMin; z < ground.yMax + node; z += node) {
					var cell = MapGrid.CellOf(new Vector3(x, 0f, z));
					if (cell == null || !covers(cell.Value) || !Explored(cell.Value)) continue;
					var at = MapGrid.Rect(cell.Value).center;
					float distance = (at - new Vector2(middle.x, middle.z)).sqrMagnitude;
					if (distance >= nearest) continue;
					nearest = distance;
					best = new Vector3(at.x, middle.y, at.y);
				}
			return best;
		}

		// A thing that stands on a rectangle of ground: a pit, a den.
		private static Found OnGround(Found found, Rect? ground) =>
			ground == null ? found : found.On(ground.Value, cell => ground.Value.Overlaps(MapGrid.Rect(cell)));

		public static void BuildTaxonomy(ScanTaxonomy taxonomy) {
			taxonomy.Add(new ScanCategoryDef(TownSites, ScanLabel.Key("scanner.sites")));

			// Buildings, by the build menu's own categories in its order.
			var buildings = taxonomy.Add(new ScanCategoryDef(Buildings, ScanLabel.Key("scanner.buildings")));
			foreach (var (category, term) in BuildCategories())
				buildings.Sub(BuildSub(category), ScanLabel.Live(() => GameText.Get(term)));

			taxonomy.Add(new ScanCategoryDef(Construction, ScanLabel.Key("scanner.construction")));

			taxonomy.Add(new ScanCategoryDef(Resources, ScanLabel.Key("scanner.resources")))
				.Sub(Deposits, ScanLabel.Key("scanner.resources.deposits"))
				.Sub(Forests, ScanLabel.Key("scanner.resources.forests"))
				.Sub(Forage, ScanLabel.Key("scanner.resources.forage"))
				.Sub(Fish, ScanLabel.Key("scanner.resources.fish"));

			taxonomy.Add(new ScanCategoryDef(Animals, ScanLabel.Key("scanner.animals")))
				.Sub(Game, ScanLabel.Key("scanner.animals.game"))
				.Sub(Dangerous, ScanLabel.Key("scanner.animals.dangerous"))
				.Sub(Livestock, ScanLabel.Key("scanner.animals.livestock"));

			taxonomy.Add(new ScanCategoryDef(Raiders, ScanLabel.Key("scanner.raiders")));

			taxonomy.Add(new ScanCategoryDef(Places, ScanLabel.Key("scanner.places")))
				.Sub(Camps, ScanLabel.Key("scanner.places.camps"))
				.Sub(Dens, ScanLabel.Key("scanner.places.dens"))
				.Sub(WildHerds, ScanLabel.Key("scanner.places.herds"))
				.Sub(Ruins, ScanLabel.Key("scanner.places.ruins"))
				.Sub(Salvage, ScanLabel.Key("scanner.places.salvage"))
				.Sub(Excavation, ScanLabel.Key("scanner.places.excavation"))
				.Sub(Exploration, ScanLabel.Key("scanner.places.exploration"));

			taxonomy.Add(new ScanCategoryDef(Villagers, ScanLabel.Key("scanner.villagers")));

			var attention = taxonomy.Add(new ScanCategoryDef(Attention, ScanLabel.Key("scanner.attention")));
			foreach (var problem in AttentionBackend.Problems)
				attention.Sub(problem.Key, ScanLabel.Key(problem.LabelKey));
			foreach (var problem in AttentionBackend.FieldProblems)
				attention.Sub(problem.Key, ScanLabel.Live(problem.Label));
		}

		public static IEnumerable<IScanBackend> CreateBackends() {
			yield return new SitesBackend();
			yield return new ObjectsBackend("buildings", Buildings, FinishedBuildings, throughFog: true);
			yield return new ObjectsBackend("sites", Construction, Sites, throughFog: true);
			yield return new ObjectsBackend("deposits", Resources, DepositThings);
			yield return new ForestsBackend();
			yield return new ObjectsBackend("forage", Resources, ForageThings);
			yield return new ObjectsBackend("fish", Resources, FishThings);
			yield return new ObjectsBackend("animals", Animals, AnimalThings);
			yield return new ObjectsBackend("raiders", Raiders, RaiderThings);
			// A raid's banner is on the game's minimap through the fog.
			yield return new ObjectsBackend("raids", Raiders, BannerThings, throughFog: true);
			yield return new ObjectsBackend("places", Places, PlaceThings);
			// The player set these, mostly out in the fog they are meant to explore.
			yield return new ObjectsBackend("exploration", Places, ExplorationThings, throughFog: true);
			yield return new ObjectsBackend("villagers", Villagers, VillagerThings, throughFog: true);
			yield return new AttentionBackend();
		}

		// ---- buildings ----

		// The build menu's categories that some building has, in the menu's order, each with the
		// game's term for its name.
		private static List<(BuildingData.BuildCategory, string)> BuildCategories() {
			var found = new SortedDictionary<int, (BuildingData.BuildCategory, string)>();
			var all = GlobalAssets.buildingSetupData?.buildingData;
			if (all != null)
				foreach (var data in all) {
					if (data == null || data.uiBuildCategory == BuildingData.BuildCategory.NONE) continue;
					int order = (int)data.uiBuildCategory;
					if (!found.ContainsKey(order)) found[order] = (data.uiBuildCategory, data.GetCategoryString());
				}
			return new List<(BuildingData.BuildCategory, string)>(found.Values);
		}

		// The key is the same for a category every time: made once, since naming an enum value is
		// slow and a scan asks for every building.
		private static readonly Dictionary<BuildingData.BuildCategory, string> _buildSubs = new Dictionary<BuildingData.BuildCategory, string>();

		private static string BuildSub(BuildingData.BuildCategory category) {
			if (!_buildSubs.TryGetValue(category, out string key)) _buildSubs[category] = key = "build:" + category;
			return key;
		}

		/// <summary>The build menu category of a building, as a subcategory key, or null.</summary>
		public static string BuildSubOf(Building building) {
			var data = GlobalAssets.buildingSetupData?.GetBuildingData(building.buildingDataRecordName);
			if (data == null || data.uiBuildCategory == BuildingData.BuildCategory.NONE) return null;
			return BuildSub(data.uiBuildCategory);
		}

		private static IEnumerable<Found> FinishedBuildings() {
			var resources = Manager?.resourceManager;
			if (resources == null) yield break;
			foreach (var building in resources.allBuildingsRO)
				if (building != null) yield return Found.Of(building, BuildSubOf(building), Name(building));
			// Bridges are buildings the game keeps apart, with their bridge manager. A bridge is
			// found by the end it was started from.
			var bridges = Manager?.bridgeManager?.bridgeContainers;
			if (bridges == null) yield break;
			foreach (var container in bridges) {
				var bridge = container != null ? container.bridgeBuilding : null;
				if (bridge != null) yield return Found.Of(bridge, BuildSubOf(bridge), Name(bridge));
			}
		}

		/// <summary>A building's name as the game shows it.</summary>
		public static string Name(Building building) =>
			GameNames.Clean(building.displayName) ?? GameNames.Of(building.buildingWidgetBlackboard);

		private static IEnumerable<Found> Sites() {
			var sites = Manager?.resourceManager?.buildSiteByType;
			if (sites == null) yield break;
			foreach (var list in sites.Values)
				foreach (var site in list) {
					if (site == null) continue;
					var s = site;
					yield return new Found {
						Thing = s,
						Where = () => { var c = s.rect.center; return new Vector3(c.x, 0f, c.y); },
						Item = GameNames.Of(s.widgetBlackboard),
					};
				}
		}

		// ---- resources ----

		internal static IEnumerable<Found> DepositThings() {
			var resources = Manager?.resourceManager;
			if (resources != null)
				foreach (var rock in resources.stoneResourceInstancesRO)
					if (rock != null) yield return Found.Counted(rock, Deposits, GameNames.Of(rock));
			var minerals = Manager?.mineralManager;
			if (minerals == null) yield break;
			if (minerals.claySites != null)
				foreach (var site in minerals.claySites)
					if (site?.claySite != null) yield return Pit(site.claySite, "Clay");
			if (minerals.sandSites != null)
				foreach (var site in minerals.sandSites)
					if (site?.sandSite != null) yield return Pit(site.sandSite);
			if (minerals.stoneSites != null)
				foreach (var site in minerals.stoneSites)
					if (site?.stoneSite != null) yield return Pit(site.stoneSite);
			// Iron, gold and coal: the game keeps each as data, and puts a deposit object exactly where
			// the data says, which holds its name and what it has left.
			var circles = new Dictionary<int, List<MineralSite>>();
			if (minerals.mineralSites != null)
				foreach (var circle in minerals.mineralSites) {
					if (circle == null) continue;
					if (!circles.TryGetValue(circle.id, out var of)) circles[circle.id] = of = new List<MineralSite>();
					of.Add(circle);
				}
			if (minerals.mineralSitePrefabData != null)
				foreach (var site in minerals.mineralSitePrefabData) {
					var at = site.position;
					var spot = Spot(at);
					var placed = CellScope.DepositAt(at, d => Spot(d.transform.position) == spot);
					string item = (placed != null ? GameNames.Of(placed) : null) ?? GameNames.OfOre(site.type);
					var ore = new Found {
						Thing = minerals,
						Where = () => at,
						Subcategory = Deposits,
						Item = item,
						Mineral = site.type.ToString(),
						Endless = Endless(placed),
						Id = site.type + "@" + Mathf.RoundToInt(at.x) + "," + Mathf.RoundToInt(at.z),
						Spoken = placed != null ? () => GameNames.WithAmount(item, placed) : (Func<string>)null,
					};
					if (placed == null || !circles.TryGetValue(placed.id, out var ground)) {
						yield return ore;
						continue;
					}
					// All the deposit's circles, which are what the cursor reads it by.
					var bounds = Rect.MinMaxRect(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
					foreach (var circle in ground)
						bounds = Rect.MinMaxRect(Mathf.Min(bounds.xMin, circle.position.x - circle.radius), Mathf.Min(bounds.yMin, circle.position.z - circle.radius),
							Mathf.Max(bounds.xMax, circle.position.x + circle.radius), Mathf.Max(bounds.yMax, circle.position.z + circle.radius));
					yield return ore.On(bounds, cell => {
						var point = MapGrid.Rect(cell).center;
						foreach (var circle in ground) {
							float dx = point.x - circle.position.x, dz = point.y - circle.position.z;
							if (dx * dx + dz * dz <= circle.radius * circle.radius) return true;
						}
						return false;
					});
				}
		}

		private static Found Pit(GameObject site, string mineral = null) {
			var found = Found.Counted(site.transform, Deposits, GameNames.Of(site.transform));
			found.Mineral = mineral;
			found.Endless = Endless(site.transform);
			return OnGround(found, Cell.Footprint(site.GetComponentInChildren<Resource>()));
		}

		private static bool Endless(Component thing) {
			var board = thing != null ? thing.GetComponent<ResourceWidgetBlackboard>() : null;
			return board != null && board.hasInfiniteResources;
		}

		private static Vector2Int Spot(Vector3 at) => new Vector2Int(Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.z));

		private static IEnumerable<Found> ForageThings() {
			var resources = Manager?.resourceManager;
			if (resources == null) yield break;
			foreach (var plant in resources.forageableResourceInstancesRO)
				if (plant != null) yield return Found.Counted(plant, Forage, GameNames.Of(plant));
		}

		internal static IEnumerable<Found> FishThings() {
			var schools = Manager?.fishingManager?.allFishSchools;
			if (schools == null) yield break;
			string name = GameText.Get("ResourceInfo_Title_FishSchool");
			foreach (var school in schools)
				if (school != null) yield return Found.Of(school, Fish, name);
		}

		// ---- animals, raiders, villagers ----

		private static bool Away(Component thing, System.Func<Vector3, bool> near) =>
			near != null && (!near(thing.transform.position) || !thing.gameObject.activeInHierarchy);

		/// <summary>What moves about and is no villager, where <paramref name="near"/> says: animals,
		/// raiders and their engines, wagons. For the cursor. The game's own table of what lies where
		/// (TerrainManager.GetObjectsInRect) is behind for most animals.</summary>
		internal static IEnumerable<Found> Movers(System.Func<Vector3, bool> near) {
			foreach (var animal in AnimalThings(near)) yield return animal;
			foreach (var raider in RaiderThings(near)) yield return raider;
			var wagons = Manager?.resourceManager?.transportWagonsRO;
			if (wagons != null)
				foreach (var wagon in wagons)
					if (wagon != null && !Away(wagon, near)) yield return Found.Of(wagon, null, GameNames.Of(wagon));
		}

		private static IEnumerable<Found> AnimalThings() => AnimalThings(null);

		private static IEnumerable<Found> AnimalThings(System.Func<Vector3, bool> near) {
			var animals = Manager?.animalManager;
			if (animals != null)
				foreach (var animal in animals.allSpawnedAnimalsRO) {
					var thing = animal?.gameObject;
					if (thing == null || Away(thing.transform, near)) continue;
					bool dangerous = thing.GetComponent<AggressiveAnimal>() != null;
					yield return Found.Of(thing.transform, dangerous ? Dangerous : Game, GameNames.Of(thing.transform)).Moving();
				}
			var resources = Manager?.resourceManager;
			if (resources == null) yield break;
			foreach (var herd in new IEnumerable<LivestockAnimal>[] {
				resources.cowsRO, resources.horsesRO, resources.goatsRO, resources.chickensRO, resources.catsRO, resources.dogsRO })
				if (herd != null)
					foreach (var beast in herd)
						if (beast != null && !Away(beast, near)) yield return Found.Of(beast, Livestock, GameNames.Of(beast));
		}

		private static IEnumerable<Found> RaiderThings() => RaiderThings(null);

		// Each party of raiders whose banner bearer is out of sight, found where the bearer is. In
		// sight, the bearer is a raider like the rest.
		private static IEnumerable<Found> BannerThings() {
			var raids = Manager?.combatManager?.raidIncursionTrackersRO;
			if (raids == null) yield break;
			foreach (var raid in raids) {
				if (raid == null || raid.isRaidCampIncurson) continue;
				foreach (var party in raid.activeRaiderGroupsRO) {
					var bearer = party?.bannerHolder;
					if (bearer != null && Fog.Hides(bearer)) yield return Found.Of(bearer, null, GameText.Get("UnitWidgetDisplayName_Raider"));
				}
			}
		}

		private static IEnumerable<Found> RaiderThings(System.Func<Vector3, bool> near) {
			var combat = Manager?.combatManager;
			if (combat == null) yield break;
			foreach (var raider in combat.raidersRO)
				if (raider != null && !Away(raider, near)) yield return Found.Of(raider, null, RaiderName(raider)).Moving();
			// The siege engines carry no name of their own: the game's terms for them, the ram's from
			// its widget and the catapult's from its soldier type.
			foreach (var ram in combat.batteringRamsRO)
				if (ram != null && !Away(ram, near)) yield return Found.Of(ram, null, Named(GameNames.Of(ram), "UnitWidgetDisplayName_BatteringRam")).Moving();
			foreach (var catapult in combat.catapultsRO)
				if (catapult != null && !Away(catapult, near)) yield return Found.Of(catapult, null, Named(GameNames.Of(catapult), "SoldierType_Catapult")).Moving();
		}

		private static string Named(string name, string term) => string.IsNullOrEmpty(name) ? TextUtil.StripRichText(GameText.Get(term)) : name;

		// A raider's name is a term the game translates for its window (UIRaiderInfo).
		internal static string RaiderName(Raider raider) =>
			TextUtil.StripRichText(GameText.Get(raider.displayNameTag)) ?? GameNames.Of(raider);

		private static IEnumerable<Found> VillagerThings() {
			var resources = Manager?.resourceManager;
			if (resources == null) yield break;
			foreach (var villager in resources.villagersRO)
				if (villager != null) {
					var found = Found.Of(villager, null, villager.villagerName);
					var v = villager;
					found.Spoken = () => GameNames.OfVillager(v);
					yield return found;
				}
		}

		// ---- places ----

		internal static IEnumerable<Found> PlaceThings() {
			var resources = Manager?.resourceManager;
			if (resources != null) {
				foreach (var camp in resources.raiderCampsRO)
					if (camp != null) yield return Found.Of(camp, Camps, GameNames.Of(camp));
				foreach (var tower in resources.raiderCampGuardTowersRO)
					if (tower != null) yield return Found.Of(tower, Camps, GameNames.Of(tower));
				foreach (var ruin in resources.stoneRuinsResourceInstancesRO)
					if (ruin != null) yield return Found.Counted(ruin, Ruins, GameNames.Of(ruin));
				foreach (var ruin in resources.buildingRuinsRO)
					if (ruin != null) yield return Found.Of(ruin, Ruins, GameNames.OfRuins(ruin));
				foreach (var ruin in resources.tCBuildingRuinsRO)
					if (ruin != null) yield return Found.Of(ruin, Ruins, GameNames.OfRuins(ruin));
				foreach (var site in resources.salvagingResourceInstancesRO)
					if (site != null) yield return Found.Of(site, Salvage, GameNames.Of(site));
				foreach (var site in resources.relicExtractionResourceInstancesRO)
					if (site != null) yield return Found.Of(site, Excavation, GameNames.Of(site));
			}
			var animals = Manager?.animalManager;
			if (animals != null)
				foreach (var den in animals.animalDensRO)
					if (den != null) yield return OnGround(Found.Counted(den, Dens, CellReadout.DenName(den)), Ground(den.gridCollider));
			foreach (var herd in Herds.All()) yield return Found.Counted(herd, WildHerds, Herds.Name(herd));
		}

		private static Rect? Ground(BoxCollider box) {
			if (box == null) return null;
			var bounds = box.bounds;
			return new Rect(bounds.min.x, bounds.min.z, bounds.size.x, bounds.size.z);
		}

		// The player's exploration points; the game's other flags are combat's.
		private static IEnumerable<Found> ExplorationThings() {
			var flags = Manager?.resourceManager?.flags;
			if (flags == null) yield break;
			foreach (var flag in flags)
				if (flag is ExploreFlagResource explore && explore != null) yield return Found.Of(explore, Exploration, GameNames.OfThing(explore));
		}
	}
}
