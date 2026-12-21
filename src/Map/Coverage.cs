using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// Which of the town's services reach a home, as the game decides it (straight-line reach from
	/// the building's centre to the home's):
	/// - water: a well within its reach (<c>ResourceManager.IsNearWaterSourceBuilding</c>, what the
	///   game's clean-water and "no water" checks use);
	/// - market: a market that serves the home (each home goes to one market, its live set);
	/// - entertainment and spirituality: a building whose list of homes holds it (the game
	///   recounts these monthly, and only homes with people in them).
	///
	/// Three readers of it: a home's cell says the services that miss it, of those the town has
	/// ("no Market"); a service building's panel says how many homes it reaches; placing one says
	/// how many homes it would reach there, and how many of those it would be the first to.
	/// </summary>
	internal static class Coverage {
		private enum Service { Water, Market, Entertainment, Spirituality }

		private static readonly Service[] All = { Service.Water, Service.Market, Service.Entertainment, Service.Spirituality };

		// Homes the game never counts for a market (MarketBuilding.excludedResidenceTags).
		private static bool Counted(Residence home) => home != null && home.tag != "TownCenter" && home.tag != "TemporaryShelter";

		internal static void RegisterPieces() {
			CellReadout.Add("coverage", CellReadout.Order.Building + 2, Missing);
		}

		// ---- a home's cell ----

		private static string Missing(Cell cell) {
			Residence home = null;
			foreach (var building in cell.Buildings)
				if (building is Residence residence && Counted(residence)) { home = residence; break; }
			if (home == null) return null;
			var resources = FfState.Manager?.resourceManager;
			if (resources == null) return null;
			var missing = new List<string>();
			foreach (var service in All)
				if (TownHas(resources, service) && !Reaches(resources, service, home))
					missing.Add(Loc.T("map.coverage.no", new { service = Name(service) }));
			return missing.Count > 0 ? Spoken.Join(missing) : null;
		}

		private static bool TownHas(ResourceManager resources, Service service) {
			switch (service) {
				case Service.Water: return resources.waterSourcesRO != null && resources.waterSourcesRO.Count > 0;
				case Service.Market: return resources.marketBuildingsRO != null && resources.marketBuildingsRO.Count > 0;
			}
			foreach (var building in resources.allBuildingsRO)
				if (building != null && Points(building, service) > 0) return true;
			return false;
		}

		// Whether a building of the service reaches the home now, leaving out one building (the
		// one being moved, which is counted at its new place, not its old).
		private static bool Reaches(ResourceManager resources, Service service, Residence home, UnityEngine.Object except = null) {
			switch (service) {
				case Service.Water: {
					// The game's IsNearWaterSourceBuilding, with the exception.
					var pos = home.transform.position;
					foreach (var source in resources.waterSourcesRO)
						if (source != null && source != except && Vector3.Distance(pos, source.transform.position) <= source.strategicPlanningRadius) return true;
					return false;
				}
				case Service.Market:
					foreach (var market in resources.marketBuildingsRO)
						if (market != null && market != except && market.residencesInRangeRO != null && market.residencesInRangeRO.Contains(home)) return true;
					return false;
			}
			foreach (var building in resources.allBuildingsRO) {
				if (building == null || building == except || Points(building, service) <= 0) continue;
				var homes = Homes(building, service);
				if (homes != null && homes.Contains(home)) return true;
			}
			return false;
		}

		private static int Points(Building building, Service service) =>
			service == Service.Entertainment ? building.entertainmentPoints
			: service == Service.Spirituality ? building.spiritualityPoints : 0;

		private static List<IResidence> Homes(Building building, Service service) =>
			service == Service.Entertainment ? building.residencesInRadiusForEntertainmentPoints : building.residencesInRadiusForSpiritualityPoints;

		private static string Name(Service service) {
			switch (service) {
				case Service.Water: {
					var water = FfState.Manager?.resourceManager?.GetItemInfo("ItemWater");
					return water != null && water.item != null ? ItemNames.Of(water.item) : Loc.T("map.coverage.water");
				}
				case Service.Market: return GameText.Get("BuildersData_DisplayName_MarketBuilding");
				case Service.Entertainment: return TextUtil.WithoutColon(GameText.Get("VillagerWindow_HappinessEntertainmentLabel"));
				default: return TextUtil.WithoutColon(GameText.Get("VillagerWindow_HappinessSpiritualityLabel"));
			}
		}

		// ---- a service building ----

		/// <summary>The service a building gives homes, or null for none.</summary>
		private static Service? Of(Building building) {
			if (building == null) return null;
			if (building is Well) return Service.Water;
			if (building is MarketBuilding) return Service.Market;
			if (building.entertainmentPoints > 0) return Service.Entertainment;
			if (building.spiritualityPoints > 0) return Service.Spirituality;
			return null;
		}

		/// <summary>A built service building's panel line: "12 residences in reach". Null for
		/// another building.</summary>
		internal static string Panel(Building building) {
			var service = Of(building);
			var resources = FfState.Manager?.resourceManager;
			if (service == null || resources == null) return null;
			int count;
			switch (service.Value) {
				case Service.Market:
					count = building is MarketBuilding market && market.residencesInRangeRO != null ? market.residencesInRangeRO.Count : 0;
					break;
				case Service.Water:
					count = InReach(resources, building.transform.position, building.strategicPlanningRadius, flat: false, lived: false, null);
					break;
				default:
					count = Homes(building, service.Value)?.Count ?? 0;
					break;
			}
			return Localization.Plurals.Text("map.coverage.reach", count, new { count });
		}

		// ---- placing one ----

		/// <summary>While placing a service building: the homes it would reach at the ghost's
		/// place, and how many of those no building of its service reaches now. Null for another
		/// building.</summary>
		internal static string Placing(Placeable ghost, Building prefab) {
			var service = Of(prefab);
			var resources = FfState.Manager?.resourceManager;
			if (service == null || resources == null || ghost == null) return null;
			var at = ghost.transform.position;
			// When moving a building, the building itself, at its old place.
			UnityEngine.Object moving = ghost.sceneObject != null ? ghost.sceneObject.GetComponent<Building>() : null;
			int count, fresh;
			switch (service.Value) {
				case Service.Market: {
					var market = (MarketBuilding)prefab;
					// The homes this market would serve there: the game's own sharing out between markets.
					MarketBuilding.GetResidencesInRange(ghost.sceneObject ?? ghost.gameObject, at, market.strategicPlanningRadius, market.tier,
						out var inRange, out _);
					count = inRange.Count;
					fresh = 0;
					foreach (var home in inRange)
						if (!Reaches(resources, Service.Market, home, moving)) fresh++;
					break;
				}
				case Service.Water: {
					var fresh1 = new int[1];
					count = InReach(resources, at, prefab.strategicPlanningRadius, flat: false, lived: false,
						home => { if (!Reaches(resources, Service.Water, home, moving)) fresh1[0]++; });
					fresh = fresh1[0];
					break;
				}
				default: {
					float radius = service == Service.Entertainment ? prefab.entertainmentRadius : prefab.spiritualityRadius;
					var fresh1 = new int[1];
					var kind = service.Value;
					count = InReach(resources, at, radius, flat: true, lived: true,
						home => { if (!Reaches(resources, kind, home, moving)) fresh1[0]++; });
					fresh = fresh1[0];
					break;
				}
			}
			return Localization.Plurals.Text("map.coverage.placing", count, new { count, fresh });
		}

		/// <summary>While placing a building the game shows its effect on homes for: how it would
		/// change the desirability of the homes in its reach, as the game writes over each of them
		/// (<c>UISubWidgetDesirabilityDisplay</c>). "desirability +4% to +10% for 6 residences".
		/// Null when it would change none.</summary>
		internal static string Desirability(Placeable ghost, Building prefab) {
			var resources = FfState.Manager?.resourceManager;
			var happiness = FfState.Manager?.happinessManager;
			if (resources == null || happiness == null || ghost == null || prefab == null || !prefab.showDesirabilityWidgetsWhenPlacing) return null;
			var at = ghost.transform.position;
			var homes = new List<Vector3>();
			InReach(resources, at, prefab.strategicPlanningRadius, flat: false, lived: false, home => homes.Add(home.transform.position));
			// Every home as it is, then every home with the building: the game keeps what it has worked
			// out only as long as the same building is asked about.
			var now = new float[homes.Count];
			for (int i = 0; i < now.Length; i++) now[i] = happiness.GetStrategicPlanningBonusAtLocation(homes[i]);
			List<int> up = new List<int>(), down = new List<int>();
			for (int i = 0; i < now.Length; i++) {
				int change = Mathf.RoundToInt((happiness.GetStrategicPlanningBonusAtLocation(homes[i], null, prefab, at) - now[i]) * 100f);
				if (change > 0) up.Add(change);
				else if (change < 0) down.Add(-change);
			}
			return Spoken.Join(Change(up, "+"), Change(down, null));
		}

		private static string Change(List<int> amounts, string plus) {
			if (amounts.Count == 0) return null;
			amounts.Sort();
			System.Func<int, string> say = n => Loc.T("map.value.percent", new { value = plus != null ? plus + n : MapGrid.Signed(-n) });
			int least = amounts[0], most = amounts[amounts.Count - 1];
			string change = least == most ? say(least) : Loc.T("map.place.range", new { min = say(least), max = say(most) });
			return Localization.Plurals.Text("map.place.desirability", amounts.Count, new { change, count = amounts.Count });
		}

		// Homes within a reach of a place, as the game measures it for the service: flat for
		// entertainment and spirituality, which also count only homes with people in them.
		private static int InReach(ResourceManager resources, Vector3 at, float radius, bool flat, bool lived, System.Action<Residence> each) {
			int count = 0;
			foreach (var shelter in resources.sheltersRO) {
				var home = shelter as Residence;
				if (!Counted(home) || lived && home.numResidents <= 0) continue;
				var pos = home.transform.position;
				float distance = flat ? Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(at.x, at.z)) : Vector3.Distance(pos, at);
				if (distance > radius) continue;
				count++;
				each?.Invoke(home);
			}
			return count;
		}
	}
}
