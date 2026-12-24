using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// What a box tool would take from a piece of ground before it is given it: "Harvest: 12 trees,
	/// 3 Rock". Only what the tool's filters let through, what the player has explored, and what is
	/// not already marked or selected.
	///
	/// The harvest tool's rules are few and are followed here (<c>TerrainManagerBase.HandleSelection</c>).
	/// Clear and manage have many (walls and their ruins, plazas among decorations, build sites by what
	/// they will be), so the game's own routine is asked (<see cref="GamePointer.WouldSelect"/>).
	/// </summary>
	internal static class BoxPreview {
		private const TerrainManagerBase.SelectMode Trees =
			TerrainManagerBase.SelectMode.SelectTreesMarkAvailable | TerrainManagerBase.SelectMode.SelectTrees;

		private static GameManager Manager => FfState.Manager;

		private static bool UseFow => Manager.cameraManager.IsEnabledFOW();

		private static bool Explored(Vector3 at) => !UseFow || FOWSystem.instance == null || FOWSystem.instance.IsExplored(at);

		/// <summary>The line for <paramref name="area"/>, led by the tool's <paramref name="name"/>, or
		/// that there is nothing for the tool there.</summary>
		public static string Of(StackState tool, string name, Rect area) {
			if (Manager == null || Manager.terrainManager == null) return null;
			bool harvest = tool is Input_HarvestArea, clear = tool is Input_ClearArea;
			var mode = harvest ? Input_HarvestArea.selectMode : clear ? Input_ClearArea.selectMode : Input_ManageMode.selectMode;
			int trees = (mode & Trees) != 0 ? TerrainTrees(area) : 0;
			var things = new List<GameObject>();
			HashSet<GameObject> chosen = null;
			if (!harvest) chosen = new HashSet<GameObject>(Manager.uiManager.objectSelection.selectedObjs);
			foreach (var obj in harvest ? Harvestable(mode, area) : Selectable(mode, area)) {
				if (chosen != null && chosen.Contains(obj)) continue;
				if (clear && (!Clearable(obj) || BeingCleared(obj))) continue;
				things.Add(obj);
			}
			string named = Named(things, trees);
			return string.IsNullOrEmpty(named) ? NothingFor(tool) : Loc.T("map.box.preview", new { tool = name, things = named });
		}

		/// <summary>That there is nothing for the tool.</summary>
		public static string NothingFor(StackState tool) =>
			Loc.T(tool is Input_HarvestArea ? "map.box.nothing.harvest" : tool is Input_ClearArea ? "map.box.nothing.clear" : "map.box.nothing.manage");

		/// <summary>Things counted by name, "12 trees, 3 Rock", with <paramref name="trees"/> more trees
		/// that are not objects yet. Empty for none. A road's decorations go with the road.</summary>
		public static string Named(IEnumerable<GameObject> objects, int trees = 0) {
			var things = new BigCursor.Tally();
			foreach (var obj in objects) {
				if (obj == null || obj.CompareTag("RoadDecoration")) continue;
				if (obj.GetComponent<TreeResource>() != null) trees++;
				else things.Add(NameOf(obj));
			}
			var parts = new List<string>();
			if (trees > 0) parts.Add(Localization.Plurals.Text("map.big.trees", trees, new { count = trees }));
			things.Counted(parts);
			return Spoken.Join(parts);
		}

		/// <summary>Whether the game's Clear button does anything to a selected thing: it leaves the
		/// town centre, a road's decorations and a road's build sites alone.</summary>
		public static bool Clearable(GameObject obj) {
			if (obj.CompareTag("RoadDecoration") || obj.GetComponent<TownCenter>() != null) return false;
			var site = obj.GetComponent<BuildSite>();
			return site == null || site.buildSiteResource == null || site.buildSiteResource.buildGroup != "roadBuildGroup";
		}

		/// <summary>Take the marks for clearing off the trees, stone and forage in an area that the
		/// clear tool's filters let through, and return those that had one. The clear tool itself has no
		/// way back: this is what a thing's own window does (<c>UIHarvestableResourceWindow.RemoveAsTarget</c>).
		/// What a work camp is clearing is the camp's, and stays.</summary>
		public static List<GameObject> LiftClearing(Rect area) {
			var lifted = new List<GameObject>();
			foreach (var obj in Selectable(Input_ClearArea.selectMode, area)) {
				var resource = obj.GetComponent<Resource>();
				if (resource == null || resource is Building || resource is BuildSiteResource || !resource.setToBeCleared || resource.workCamps.Count > 0) continue;
				resource.SetToBeCleared(clear: false);
				lifted.Add(obj);
			}
			return lifted;
		}

		// The trees that are still only part of the terrain: they become objects as they are marked.
		private static int TerrainTrees(Rect area) {
			int count = 0;
			foreach (var at in Manager.terrainManager.SelectTreesInRect(area, Rect.zero, TerrainManagerBase.SelectTreesMode.CountTerrainTrees, null))
				if (Explored(at)) count++;
			return count;
		}

		// The harvest tool's things that are not marked yet.
		private static IEnumerable<GameObject> Harvestable(TerrainManagerBase.SelectMode mode, Rect area) {
			var tags = new List<string>();
			if ((mode & Trees) != 0) tags.Add("TreeResource");
			if ((mode & TerrainManagerBase.SelectMode.SelectTreesMarkAvailable) != 0) tags.Add("LogsResource");
			if ((mode & TerrainManagerBase.SelectMode.SelectStone) != 0) tags.Add("StoneResource");
			if ((mode & TerrainManagerBase.SelectMode.SelectBerries) != 0) tags.Add("BerriesResource");
			if ((mode & TerrainManagerBase.SelectMode.SelectBushes) != 0) tags.Add("BushResource");
			if ((mode & TerrainManagerBase.SelectMode.SelectClay) != 0) tags.Add("ClayResource");
			foreach (string tag in tags)
				foreach (var obj in Manager.terrainManager.GetObjectsInRect(tag, area)) {
					var resource = obj != null ? obj.GetComponent<Resource>() : null;
					if (resource == null || resource.setToBeCleared || resource.IsSetToBeHarvested() || !Explored(obj.transform.position)) continue;
					// The game marks a plant only while it can be harvested.
					if (resource is ForageableResource plant && (!plant.isHarvestable || plant.isRelocating)) continue;
					yield return obj;
				}
		}

		// What the clear or manage tool selects, selected already or not.
		private static HashSet<GameObject> Selectable(TerrainManagerBase.SelectMode mode, Rect area) {
			const TerrainManagerBase.SelectMode roads = TerrainManagerBase.SelectMode.SelectRoads;
			var found = GamePointer.WouldSelect(Manager.uiManager.objectSelection, mode & ~roads, area, UseFow);
			if ((mode & roads) == 0) return found;
			// The game looks for roads with a grid of spheres half a cell apart, too slow to repeat at
			// every step for a large box: one box over the same ground finds them too.
			float reach = Manager.buildManager.cellSize / 2f;
			var middle = new Vector3(area.center.x, 0f, area.center.y);
			var half = new Vector3(area.width / 2f + reach, 200f, area.height / 2f + reach);
			foreach (var hit in Physics.OverlapBox(middle, half, Quaternion.identity, 1 << LayerMask.NameToLayer("Roads"))) {
				if (!Explored(hit.transform.position)) continue;
				if (hit.CompareTag("Road")) found.Add(hit.gameObject);
				if (hit.transform.parent == null) continue;
				foreach (var site in hit.transform.parent.GetComponentsInChildren<BuildSiteResource>()) found.Add(site.gameObject);
			}
			return found;
		}

		/// <summary>Whether a thing is marked for clearing, or a building already being demolished or
		/// otherwise out of the Clear button's reach.</summary>
		public static bool BeingCleared(GameObject obj) {
			var building = obj.GetComponent<Building>();
			if (building != null) return !Manager.uiManager.objectSelection.ValidForUpgradeAndSalvageCheck(building);
			var resource = obj.GetComponent<Resource>();
			return resource != null && resource.setToBeCleared;
		}

		private static string NameOf(GameObject obj) {
			var site = obj.GetComponentInParent<BuildSite>();
			if (site != null) return GameNames.Of(site.widgetBlackboard);
			var road = obj.GetComponentInParent<SplineRoadContainer>();
			if (road != null) return CellReadout.RoadName(road);
			var building = obj.GetComponent<Building>();
			if (building != null) return GameNames.Of(building) ?? building.displayName;
			var ruins = obj.GetComponent<BuildingRuins>();
			if (ruins != null) return GameNames.OfRuins(ruins);
			return GameNames.OfThing(obj.GetComponent<Resource>());
		}
	}
}
