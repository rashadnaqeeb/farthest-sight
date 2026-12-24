using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The big cursor, as VisionNotIncluded has it: a square of 3, 5, 9 or 21 cells round the
	/// cursor's cell, moved a whole square at a time, and read as a summary of what it holds.
	///
	/// The summary, in order: how much is unexplored, how much explored but out of view, then of the explored cells the ground and
	/// water by share, the buildings, build sites, fields, graveyards, pastures and ore deposits (each
	/// counted once, most first), the trees, the things lying there by name, the villagers and the
	/// animals. Counts are of cells, except buildings and the like, which count once however many
	/// cells they cover.
	/// </summary>
	internal static class BigCursor {
		/// <summary>How far the square reaches from its middle, smallest first: 1, 3, 5, 9, 21 across.</summary>
		public static readonly int[] Radii = { 0, 1, 2, 4, 10 };

		/// <summary>The summary of the square of <paramref name="radius"/> round <paramref name="middle"/>.</summary>
		public static string Summary(Vector2Int middle, int radius) {
			int total = 0, unexplored = 0, unseen = 0, trees = 0;
			var buildings = new Tally();
			var places = new Tally();
			var things = new Tally();
			var animals = new Tally();
			var ground = new Tally();
			var villagers = new HashSet<int>();
			var seen = new HashSet<int>();
			var deposits = new HashSet<int>();
			// One scope for the square: each of the game's lists is walked once, not once a cell.
			var scope = CellScope.Around(middle, radius);
			for (int dx = -radius; dx <= radius; dx++) {
				for (int dy = -radius; dy <= radius; dy++) {
					var cell = Cell.At(middle + new Vector2Int(dx, dy), scope);
					if (cell == null) continue;
					total++;
					if (!cell.Explored) {
						unexplored++;
						foreach (var flag in cell.Flags) things.Add(GameNames.OfThing(flag));
						continue;
					}
					if (!cell.Seen) unseen++;
					foreach (var building in cell.Buildings)
						if (seen.Add(building.GetInstanceID())) buildings.Add(GameNames.Of(building) ?? building.displayName);
					foreach (var ruins in cell.Ruins)
						if (seen.Add(ruins.GetInstanceID())) places.Add(GameNames.OfRuins(ruins));
					foreach (var site in cell.Sites)
						if (seen.Add(site.GetInstanceID())) places.Add(GameNames.Of(site.widgetBlackboard));
					if (cell.Field != null && seen.Add(cell.Field.GetInstanceID())) places.Add(GameText.Get("BuildersData_DisplayName_CropField"));
					if (cell.Graveyard != null && seen.Add(cell.Graveyard.GetInstanceID())) places.Add(GameText.Get("BuildersData_DisplayName_Graveyard"));
					foreach (var herd in cell.Pastures)
						if (seen.Add(~herd.homeBuilding.GetInstanceID())) places.Add(Loc.T("map.cell.pasture", new { building = GameNames.Of(herd.homeBuilding) ?? herd.homeBuilding.displayName }));
					if (cell.Den != null && seen.Add(cell.Den.GetInstanceID())) places.Add(CellReadout.DenName(cell.Den));
					foreach (var herd in cell.WildHerds) places.Add(Herds.Name(herd));
					if (cell.Tree != null) trees++;
					foreach (var thing in cell.Things) things.Add(GameNames.OfThing(thing));
					foreach (var site in cell.OreSites)
						if (deposits.Add(site.id)) {
							var deposit = cell.DepositOf(site);
							places.Add((deposit != null ? GameNames.Of(deposit) : null) ?? GameNames.OfOre(site.type));
						}
					foreach (var school in cell.FishSchools) things.Add(GameText.Get("ResourceInfo_Title_FishSchool"));
					ground.Add(GroundName(cell.Ground));
					foreach (var mover in cell.Movers) animals.Add(mover.Item);
					foreach (var villager in cell.Villagers) villagers.Add(villager.GetInstanceID());
				}
			}
			if (total == 0) return null;
			var parts = new List<string>();
			if (unexplored > 0) parts.Add(Loc.T("map.big.unexplored", new { percent = Percent(unexplored, total) }));
			if (unseen > 0) parts.Add(Loc.T("map.big.unseen", new { percent = Percent(unseen, total) }));
			int explored = total - unexplored;
			foreach (var pair in ground.Sorted())
				parts.Add(Loc.T("map.big.share", new { name = pair.Key, percent = Percent(pair.Value, explored) }));
			buildings.Counted(parts);
			places.Counted(parts);
			if (trees > 0) parts.Add(Localization.Plurals.Text("map.big.trees", trees, new { count = trees }));
			things.Counted(parts);
			if (villagers.Count > 0) parts.Add(Localization.Plurals.Text("map.big.villagers", villagers.Count, new { count = villagers.Count }));
			animals.Counted(parts);
			return Spoken.Join(parts);
		}

		private static string GroundName(Ground ground) {
			switch (ground) {
				case Ground.Water: return Loc.T("map.ground.water");
				case Ground.ShallowWater: return Loc.T("map.ground.shallow");
				case Ground.River: return Loc.T("map.ground.river");
				default: return CellReadout.GroundWord(ground);
			}
		}

		// A share in whole percent; anything there at all is at least 1.
		private static int Percent(int part, int whole) => whole <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(100f * part / whole));

		/// <summary>How many there are of each name.</summary>
		internal sealed class Tally {
			private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();
			private readonly List<string> _order = new List<string>();

			public void Add(string name) {
				if (string.IsNullOrEmpty(name)) return;
				if (_counts.TryGetValue(name, out int n)) _counts[name] = n + 1;
				else {
					_counts[name] = 1;
					_order.Add(name);
				}
			}

			// Most first; equal counts in the order first met.
			public List<KeyValuePair<string, int>> Sorted() {
				var list = new List<KeyValuePair<string, int>>();
				foreach (var name in _order) list.Add(new KeyValuePair<string, int>(name, _counts[name]));
				for (int i = 1; i < list.Count; i++) {
					var item = list[i];
					int j = i - 1;
					while (j >= 0 && list[j].Value < item.Value) {
						list[j + 1] = list[j];
						j--;
					}
					list[j + 1] = item;
				}
				return list;
			}

			public void Counted(List<string> parts) {
				foreach (var pair in Sorted()) parts.Add(Loc.T("map.big.count", new { count = pair.Value, name = pair.Key }));
			}
		}
	}
}
