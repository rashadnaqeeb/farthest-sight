using System;
using System.Collections.Generic;
using FarthestSight.Game;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// What the cursor says about a cell: an ordered list of pieces, each answering one short
	/// phrase or nothing, joined with commas. The core's own pieces are registered the same way
	/// as any other area's, so adding a line never means editing this file:
	///
	/// <c>CellReadout.Add("workarea", 30, cell => ...);</c>
	///
	/// A piece reads the live game and returns text in the player's language, or null.
	/// </summary>
	public static class CellReadout {
		/// <summary>The order values of the core's pieces. Pick a number between two of them.</summary>
		public static class Order {
			public const int Prefix = 0;       // free for a mode's "first corner", a work area entered
			public const int Fog = 50;
			public const int Building = 100;
			public const int Ruins = 102;
			public const int Road = 105;
			public const int Site = 110;
			public const int Area = 115;
			public const int Pasture = 118;
			public const int Den = 120;
			public const int Herd = 125;
			public const int Tree = 200;
			public const int Things = 300;
			public const int Ore = 310;
			public const int Fish = 320;
			public const int Selected = 340;
			public const int Marks = 350;
			public const int Ground = 400;
			public const int Units = 800;
			public const int Unseen = 850;
			public const int Coordinates = 900;
		}

		private static readonly ReadoutPieces<Cell> _pieces = new ReadoutPieces<Cell>("cell", c => !c.Explored);

		/// <summary>Register a piece. See <see cref="ReadoutPieces{T}.Add"/>.</summary>
		public static void Add(string key, int order, Func<Cell, string> text, PieceVisibility visibility = PieceVisibility.Explored,
			bool transient = false, Func<Cell, string> kind = null)
			=> _pieces.Add(key, order, text, visibility, transient, kind);

		/// <summary>The readout of a cell, or null outside the map.</summary>
		public static string Describe(Vector2Int position) => _pieces.Describe(Cell.At(position));

		public static string Describe(Cell cell) => _pieces.Describe(cell);

		/// <summary>What kind of cell this is: Ctrl+arrow stops where it changes.</summary>
		public static string Kind(Cell cell) => _pieces.Kind(cell);

		internal static void Clear() => _pieces.Clear();

		// ---- the core's pieces ----

		internal static void RegisterCorePieces() {
			Add("fog", Order.Fog, c => Loc.T("map.cell.unexplored"), PieceVisibility.Unexplored);
			Add("flags", Order.Fog + 1, FlagsText, PieceVisibility.Unexplored);
			Add("building", Order.Building, BuildingText, kind: BuildingKind);
			Add("ruins", Order.Ruins, RuinsText, kind: RuinsKind);
			Add("road", Order.Road, c => RoadName(c.Road), kind: c => c.Road != null ? "road:" + c.Road.typeTag : null);
			Add("site", Order.Site, SiteText);
			Add("area", Order.Area, AreaText, kind: AreaKind);
			Add("pasture", Order.Pasture, PastureText, kind: PastureKind);
			Add("den", Order.Den, c => GameNames.WithAmount(DenName(c.Den), c.Den));
			Add("herd", Order.Herd, HerdText, kind: c => c.WildHerds.Count > 0 ? "herd" : null);
			Add("tree", Order.Tree, TreeText, kind: c => c.Tree == null ? null : c.Tree is FruitTreeResource ? "orchard" : "tree");
			Add("things", Order.Things, ThingsText, kind: ThingsKind);
			Add("ore", Order.Ore, OreText, kind: OreKind);
			Add("fish", Order.Fish, FishText, kind: c => c.FishSchools.Count > 0 ? "fish" : null);
			// What the clear or manage tool has selected, before its panel acts on it.
			Add("selected", Order.Selected, c => c.Selected ? Loc.T("map.cell.selected") : null, kind: c => c.Selected ? "selected" : null);
			// What the box tools have marked: Ctrl+arrow stops at the edge of a marked area.
			Add("marks", Order.Marks, c => c.MarkedForClearing ? Loc.T("map.cell.marked.clear")
				: c.MarkedForHarvest ? Loc.T("map.cell.marked.harvest") : null);
			// Ground under a building, road or field is not said, and is no change for a skip.
			Add("ground", Order.Ground, GroundText, kind: c => GroundText(c) != null ? c.Ground.ToString() : null);
			Add("units", Order.Units, UnitsText, transient: true);
			// Explored, but out of view now: no animal or raider there would show. It comes and goes as
			// people walk about, so a skip does not stop for it.
			Add("unseen", Order.Unseen, c => c.Seen ? null : Loc.T("map.cell.unseen"), transient: true);
			Add("coordinates", Order.Coordinates, c => MapSettings.Coordinates ? MapGrid.Coordinates(c.Position) : null,
				PieceVisibility.Both, transient: true);
		}

		// The player's own flags, which show through the fog.
		private static string FlagsText(Cell cell) {
			var names = new List<string>();
			foreach (var flag in cell.Flags) {
				string name = GameNames.OfThing(flag);
				if (!string.IsNullOrEmpty(name) && !names.Contains(name)) names.Add(name);
			}
			return names.Count == 0 ? null : string.Join(", ", names);
		}

		private static string BuildingText(Cell cell) {
			var buildings = cell.Buildings;
			if (buildings.Count == 0) return null;
			var names = new List<string>(buildings.Count);
			foreach (var building in buildings) {
				string name = GameNames.Of(building) ?? building.displayName;
				if (!string.IsNullOrEmpty(name) && !names.Contains(name)) names.Add(name);
			}
			return string.Join(", ", names);
		}

		// A building starting or ending, or another building beside it, is a change; the same
		// building across its cells is not.
		private static string BuildingKind(Cell cell) {
			var buildings = cell.Buildings;
			if (buildings.Count == 0) return null;
			var ids = new List<string>(buildings.Count);
			foreach (var building in buildings) ids.Add(building.GetInstanceID().ToString());
			return string.Join(",", ids);
		}

		private static string RuinsText(Cell cell) {
			var names = new List<string>();
			foreach (var ruins in cell.Ruins) {
				string name = GameNames.OfRuins(ruins);
				if (!names.Contains(name)) names.Add(name);
			}
			return names.Count == 0 ? null : string.Join(", ", names);
		}

		private static string RuinsKind(Cell cell) {
			var ids = new List<string>();
			foreach (var ruins in cell.Ruins) ids.Add(ruins.GetInstanceID().ToString());
			return ids.Count == 0 ? null : string.Join(",", ids);
		}

		/// <summary>The build menu's record for a road's kind ("CobbledSplineRoad"), or null.</summary>
		public static string RoadRecord(SplineRoadContainer road) {
			if (road == null || road.upgradeInfo == null) return null;
			foreach (var tier in road.upgradeInfo)
				if (tier.typeTag == road.typeTag && !string.IsNullOrEmpty(tier.buildingDataRecordName)) return tier.buildingDataRecordName;
			return null;
		}

		/// <summary>A road by its kind, as the build menu names it ("Dirt Road").</summary>
		public static string RoadName(SplineRoadContainer road) {
			if (road == null) return null;
			string record = RoadRecord(road);
			return (record != null ? GameText.Get("BuildersData_DisplayName_" + record) : null)
				?? GameText.Get("BuildersData_DisplayName_DirtSplineRoad");
		}

		private static string AreaText(Cell cell) {
			if (cell.Field != null) return GameText.Get("BuildersData_DisplayName_CropField");
			if (cell.Graveyard != null) return GameText.Get("BuildersData_DisplayName_Graveyard");
			return null;
		}

		// One field or graveyard across its cells; another beside it is a change.
		private static string AreaKind(Cell cell) {
			if (cell.Field != null) return "field:" + cell.Field.GetInstanceID();
			if (cell.Graveyard != null) return "graveyard:" + cell.Graveyard.GetInstanceID();
			return null;
		}

		private static string PastureText(Cell cell) {
			var herds = cell.Pastures;
			if (herds.Count == 0) return null;
			var names = new List<string>(herds.Count);
			foreach (var herd in herds) {
				string building = GameNames.Of(herd.homeBuilding) ?? herd.homeBuilding.displayName;
				string name = Loc.T("map.cell.pasture", new { building });
				if (!names.Contains(name)) names.Add(name);
			}
			return string.Join(", ", names);
		}

		private static string PastureKind(Cell cell) {
			var herds = cell.Pastures;
			if (herds.Count == 0) return null;
			var ids = new List<string>(herds.Count);
			foreach (var herd in herds) ids.Add(herd.homeBuilding.GetInstanceID().ToString());
			return "pasture:" + string.Join(",", ids);
		}

		private static string SiteText(Cell cell) {
			var sites = cell.Sites;
			if (sites.Count == 0) return null;
			var names = new List<string>(sites.Count);
			foreach (var site in sites) {
				string name = GameNames.Of(site.widgetBlackboard);
				if (!string.IsNullOrEmpty(name) && !names.Contains(name)) names.Add(name);
			}
			return string.Join(", ", names);
		}

		/// <summary>A den by the animals it holds. The game's own window names a wolf den only
		/// "Wolf"; its map widget says "Wolf Den", which the mod uses, and the other dens follow it.</summary>
		public static string DenName(AnimalDen den) {
			if (den == null) return null;
			var type = den.animalGroup != null ? den.animalGroup.animalType : AnimalGroupDefinition.AnimalType.Wolf;
			switch (type) {
				case AnimalGroupDefinition.AnimalType.Bear: return Loc.T("map.cell.den", new { animal = GameText.Get("ResourceInfo_Title_Bear") });
				case AnimalGroupDefinition.AnimalType.Boar: return Loc.T("map.cell.den", new { animal = GameText.Get("ResourceInfo_Title_Boar") });
				case AnimalGroupDefinition.AnimalType.Deer: return Loc.T("map.cell.deer_den");
				default: return GameText.Get("UIWidget_WolfDen") ?? GameNames.Of(den.widgetBlackboard);
			}
		}

		private static string HerdText(Cell cell) {
			var herds = cell.WildHerds;
			if (herds.Count == 0) return null;
			var names = new List<string>(herds.Count);
			foreach (var herd in herds) names.Add(GameNames.WithAmount(Herds.Name(herd), herd));
			return string.Join(", ", names);
		}

		// A wild tree is its species' prefab, with nothing of its own to count; a planted fruit tree
		// is a live object and says what fruit it has.
		private static string TreeText(Cell cell) {
			string name = GameNames.OfTree(cell.Tree);
			return cell.Tree is FruitTreeResource fruit ? GameNames.WithAmount(name, fruit) : name;
		}

		private static string ThingsText(Cell cell) {
			var things = cell.Things;
			if (things.Count == 0) return null;
			var names = new List<string>(things.Count);
			foreach (var thing in things) {
				string name = GameNames.WithAmount(GameNames.OfThing(thing), thing);
				if (!string.IsNullOrEmpty(name) && !names.Contains(name)) names.Add(name);
			}
			return string.Join(", ", names);
		}

		// Each deposit once, though its circles overlap.
		private static string OreText(Cell cell) {
			var sites = cell.OreSites;
			if (sites.Count == 0) return null;
			var names = new List<string>(sites.Count);
			foreach (var site in sites) {
				string name = GameNames.OfDeposit(cell.DepositOf(site), site.type);
				if (!string.IsNullOrEmpty(name) && !names.Contains(name)) names.Add(name);
			}
			return string.Join(", ", names);
		}

		// One deposit across its circles; another overlapping it is a change.
		private static string OreKind(Cell cell) {
			var sites = cell.OreSites;
			if (sites.Count == 0) return null;
			var ids = new List<int>(sites.Count);
			foreach (var site in sites) if (!ids.Contains(site.id)) ids.Add(site.id);
			ids.Sort();
			return "ore:" + string.Join(",", ids);
		}

		private static string FishText(Cell cell) =>
			cell.FishSchools.Count > 0 ? GameText.Get("ResourceInfo_Title_FishSchool") : null;

		// By the kind of thing, so a forest's undergrowth of different bushes is one stretch.
		private static string ThingsKind(Cell cell) {
			var things = cell.Things;
			if (things.Count == 0) return null;
			var kinds = new List<string>(things.Count);
			foreach (var thing in things) {
				string kind = thing.GetType().Name;
				if (!kinds.Contains(kind)) kinds.Add(kind);
			}
			kinds.Sort(StringComparer.Ordinal);
			return string.Join(",", kinds);
		}

		// Water is always said. Bare ground only when nothing stands on it.
		private static string GroundText(Cell cell) {
			switch (cell.Ground) {
				case Ground.Water: return Loc.T("map.ground.water");
				case Ground.ShallowWater: return Loc.T("map.ground.shallow");
				case Ground.River: return Loc.T("map.ground.river");
			}
			if (cell.Buildings.Count > 0 || cell.Ruins.Count > 0 || cell.Road != null || cell.Field != null || cell.Graveyard != null || cell.Sites.Count > 0
				|| cell.Den != null || cell.Tree != null || cell.Things.Count > 0 || cell.OreSites.Count > 0)
				return null;
			return GroundWord(cell.Ground);
		}

		public static string GroundWord(Ground ground) {
			switch (ground) {
				case Ground.Sand: return Loc.T("map.ground.sand");
				case Ground.Rock: return Loc.T("map.ground.rock");
				case Ground.Water: return Loc.T("map.ground.water");
				case Ground.ShallowWater: return Loc.T("map.ground.shallow");
				case Ground.River: return Loc.T("map.ground.river");
				default: return Loc.T("map.ground.soil");
			}
		}

		// Animals, raiders and wagons by their kind, then villagers by name with what each is doing.
		private static string UnitsText(Cell cell) {
			var parts = new List<string>();
			// Several of a kind (a herd, a raid) are one count.
			var counts = new Dictionary<string, int>();
			var kinds = new List<string>();
			foreach (var mover in cell.Movers) {
				if (string.IsNullOrEmpty(mover.Item)) continue;
				if (!counts.TryGetValue(mover.Item, out int n)) kinds.Add(mover.Item);
				counts[mover.Item] = n + 1;
			}
			foreach (string kind in kinds)
				parts.Add(counts[kind] == 1 ? kind : Loc.T("map.big.count", new { count = counts[kind], name = kind }));
			foreach (var villager in cell.Villagers) {
				string name = GameNames.OfVillager(villager);
				if (string.IsNullOrEmpty(name)) continue;
				parts.Add(name);
				if (Combat.Units.IsSelected(villager)) parts.Add(Loc.T("map.cell.selected"));
			}
			return parts.Count == 0 ? null : string.Join(", ", parts);
		}
	}
}
