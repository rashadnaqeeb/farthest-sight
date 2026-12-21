using System;
using System.Collections.Generic;
using AIPathfinding;
using FarthestSight.Game;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Map.Scanner {
	/// <summary>
	/// Suggested places for the first Town Center, best first, until it is placed. Saves moving the
	/// big cursor over the whole map: the explored land is judged the way players' guides do, and
	/// the best few places far enough apart to be a choice are listed, each with what it was judged
	/// by, so that the choice stays the player's.
	///
	/// - Never: too close to a wolf or boar den or a raider camp, ground too uneven for the building,
	///   or a pit it would cover whole.
	/// - For it, most first: how much of the land round it is flat; groundwater, and fertile land close
	///   by but not underneath; deer and shoals; open water; clay, coal and iron. Deep deposits do
	///   not count.
	/// - Against it: wolves not far off, more than anything else, and boars somewhat.
	///
	/// Only what the player has explored is known here, as everywhere in the scanner. The game
	/// lets no one scout before the Town Center, so that is the land it reveals at the start. It is
	/// read afresh on every scan, every other cell each way: all distances below are in cells of 5
	/// metres. The order of the weights is the owner's, the figures the mod's.
	/// </summary>
	internal sealed class SitesBackend: IScanBackend {
		private const int Most = 5;             // how many are offered
		private const int Apart = 40;           // no two closer than this
		private const int Step = 2;             // cells between samples
		private const int Village = 10;         // samples each way from the middle: the town's own land, 200 metres across
		private const int Building = 2;         // samples each way that must all be flat, for the Town Center
		private const float FlatRise = 0.5f;    // metres from one sample to the next that still count as flat
		private const float LeastKnown = 0.7f;  // of the town's land that must be explored
		private const float LeastFlat = 0.3f;

		// Farm land: a square of samples, all but a few flat, this near the middle but clear of it.
		private const int Farm = 2, FarmNear = 5, FarmFar = 14;
		private const int FarmLeast = 22;       // of its 25 samples

		// Wolves wander 80 metres from their den (Wolf.SetupSearchEntries), which must not reach the
		// town's land; boars keep to 40 and go for whoever comes within 20.
		private const float WolfNever = 36, WolfClear = 60, BoarNever = 12, BoarClear = 30;
		private const float OreFar = 60, FoodFar = 40, WaterFar = 24;
		private const float Close = 25;         // said as nearby; past it, further off

		// What each thing is worth at its best, in the owner's order: flat land, then groundwater and
		// fertility, then food, then water, then the deposits; against it wolves most, boars some.
		private const float FlatWorth = 36, GroundwaterWorth = 16, FertilityWorth = 16, FoodWorth = 14, WaterWorth = 10,
			ClayWorth = 4, CoalWorth = 2.5f, IronWorth = 1.5f, WolfCost = 40, BoarCost = 12;

		private enum Kind { Clay, Coal, Iron, Deer, Fish, Boar, Wolf, Camp }

		private struct Thing {
			public Kind Kind;
			public Vector2 At;    // in cells
			public int Count;
		}

		private struct Site {
			public int X, Y;      // the sample
			public float Score;
			public int FarmX, FarmY;
		}

		public string Name => "town sites";

		public IEnumerable<ScanEntry> Scan() {
			var found = new List<ScanEntry>();
			if (!Placement.TownCentreToPlace || !Survey()) return found;
			var things = Things();
			var best = Choose(things);
			for (int i = 0; i < best.Count; i++) {
				// Judged from its middle, but found where the player stands to place the building there.
				var corner = Placement.TownCentreCorner(new Vector2Int(best[i].X * Step, best[i].Y * Step));
				found.Add(new ScanEntry {
					Position = new ScanPos(corner.x, corner.y),
					Backend = this,
					Data = Describe(i + 1, best[i], things),
					Category = SettlementScan.TownSites,
					Subcategory = ScanTaxonomy.All,
					ItemName = Loc.T("scanner.sites.site", new { number = i + 1 }),
					Rank = i + 1,
					Key = "site:" + corner.x + "," + corner.y,
				});
			}
			return found;
		}

		public bool Validate(ScanEntry entry, ScanPos? cursor) => Placement.TownCentreToPlace;

		public string FormatName(ScanEntry entry) => entry.Data as string ?? entry.ItemName;

		// ---- the land ----

		// Working room for one scan, kept between scans only to spare the garbage: every scan fills
		// it afresh. A sample is at x * _depth + y. The sums hold, for each corner, the total of
		// all samples below and left of it, so that any square's total is four reads.
		private static int _width, _depth;
		private static bool[] _known, _water, _flat;
		private static float[] _height;
		private static int[] _fertility, _groundwater;
		private static int[] _knownSum, _landSum, _waterSum, _flatSum, _fertilitySum, _farmSum, _groundwaterSum;

		private static bool Survey() {
			var game = FfState.Manager;
			var terrain = game?.terrainManager;
			var farming = game?.agricultureManager;
			var graph = MapGrid.Graph;
			if (terrain == null || farming == null || graph == null) return false;
			_width = MapGrid.Width / Step;
			_depth = MapGrid.Depth / Step;
			int count = _width * _depth, corners = (_width + 1) * (_depth + 1);
			if (_known == null || _known.Length != count || _knownSum.Length != corners) {
				_known = new bool[count];
				_water = new bool[count];
				_flat = new bool[count];
				_height = new float[count];
				_fertility = new int[count];
				_groundwater = new int[count];
				_knownSum = new int[corners];
				_landSum = new int[corners];
				_waterSum = new int[corners];
				_flatSum = new int[corners];
				_fertilitySum = new int[corners];
				_farmSum = new int[corners];
				_groundwaterSum = new int[corners];
			}
			var fog = game.fowSystem;
			bool all = fog == null || fog.revealCompletely;
			Vector2 origin = graph.Get2DGridBottomleftWorldPos();
			float node = graph.nodeSize, sea = terrain.seaLevel;
			for (int x = 0; x < _width; x++)
				for (int y = 0; y < _depth; y++) {
					int at = x * _depth + y;
					float wx = origin.x + (x * Step + 0.5f) * node, wz = origin.y + (y * Step + 0.5f) * node;
					_known[at] = all || fog.IsExplored(new Vector3(wx, 0f, wz));
					if (!_known[at]) continue;
					_height[at] = terrain.GetHeightInWorldSpace(wx, wz);
					var ground = MapGrid.Node(new Vector2Int(x * Step, y * Step));
					_water[at] = _height[at] < sea || ground != null && (ground.pathableFlags & AIGridNode.PathableFlags.InWater) != 0;
					if (_water[at]) continue;
					int soil = farming.GetResourceIndex(new Vector2(wx, wz));
					_fertility[at] = Mathf.RoundToInt(farming.GetFertilityPercent(soil) * 100f);
					_groundwater[at] = Mathf.RoundToInt(farming.GetWaterPercent(soil) * 100f);
				}
			for (int x = 0; x < _width; x++)
				for (int y = 0; y < _depth; y++) {
					int at = x * _depth + y;
					_flat[at] = _known[at] && !_water[at] && Level(at, x + 1, y) && Level(at, x - 1, y) && Level(at, x, y + 1) && Level(at, x, y - 1);
				}
			int row = _depth + 1;
			for (int x = 0; x < _width; x++)
				for (int y = 0; y < _depth; y++) {
					int at = x * _depth + y, corner = (x + 1) * row + y + 1;
					bool land = _known[at] && !_water[at];
					Add(_knownSum, corner, row, _known[at] ? 1 : 0);
					Add(_landSum, corner, row, land ? 1 : 0);
					Add(_waterSum, corner, row, _known[at] && _water[at] ? 1 : 0);
					Add(_flatSum, corner, row, _flat[at] ? 1 : 0);
					Add(_fertilitySum, corner, row, land ? _fertility[at] : 0);
					Add(_farmSum, corner, row, _flat[at] ? _fertility[at] : 0);
					Add(_groundwaterSum, corner, row, land ? _groundwater[at] : 0);
				}
			return true;
		}

		// Whether the ground is level from a sample to its neighbour. One under fog says nothing.
		private static bool Level(int at, int x, int y) {
			if (x < 0 || y < 0 || x >= _width || y >= _depth) return true;
			int next = x * _depth + y;
			return !_known[next] || Mathf.Abs(_height[next] - _height[at]) <= FlatRise;
		}

		private static void Add(int[] sums, int corner, int row, int value) =>
			sums[corner] = value + sums[corner - 1] + sums[corner - row] - sums[corner - row - 1];

		// The total over the square of samples round one, the part of it on the map.
		private static int Sum(int[] sums, int x, int y, int radius) {
			int row = _depth + 1;
			int left = Mathf.Max(0, x - radius), low = Mathf.Max(0, y - radius);
			int right = Mathf.Min(_width, x + radius + 1), high = Mathf.Min(_depth, y + radius + 1);
			return sums[right * row + high] - sums[left * row + high] - sums[right * row + low] + sums[left * row + low];
		}

		private static int Square(int radius) => (2 * radius + 1) * (2 * radius + 1);

		// ---- what lies on it ----

		// From the scanner's own lists, so a den or a deposit is where the scanner puts it: one whose
		// middle is under fog counts from the part of it the player has seen.
		private static List<Thing> Things() {
			var list = new List<Thing>();
			foreach (var found in SettlementScan.DepositThings())
				if (!found.Endless)
					switch (found.Mineral) {
						case "Clay": Put(list, Kind.Clay, found); break;
						case "Coal": Put(list, Kind.Coal, found); break;
						case "Iron": Put(list, Kind.Iron, found); break;
					}
			foreach (var found in SettlementScan.FishThings()) Put(list, Kind.Fish, found);
			foreach (var found in SettlementScan.PlaceThings())
				switch (found.Thing) {
					case SpawnAreaProxy herd:
						Put(list, Kind.Deer, found, herd.animalSpawnArea != null ? herd.animalSpawnArea.GetAnimalCount() : 0);
						break;
					case AnimalDen den:
						// Bears are no better to live beside than wolves.
						bool boar = den.animalGroup != null && den.animalGroup.animalType == AnimalGroupDefinition.AnimalType.Boar;
						Put(list, boar ? Kind.Boar : Kind.Wolf, found);
						break;
					case RaiderCamp _:
						Put(list, Kind.Camp, found);
						break;
				}
			return list;
		}

		private static void Put(List<Thing> list, Kind kind, Found found, int count = 1) {
			var cell = MapGrid.CellOf(found.Where());
			if (cell == null || !SettlementScan.Explored(cell.Value)) return;
			list.Add(new Thing { Kind = kind, At = cell.Value, Count = count });
		}

		// ---- the judging ----

		private static List<Site> Choose(List<Thing> things) {
			// The game's own warning distance for a Town Center near a raider camp.
			var combat = FfState.Manager.combatManager;
			float camp = combat != null ? combat.warningDistanceRaidCampFromTC / MapGrid.Rect(Vector2Int.zero).width : 0f;
			var sites = new List<Site>();
			for (int x = Building; x < _width - Building; x += 2)
				for (int y = Building; y < _depth - Building; y += 2) {
					if (!_flat[x * _depth + y] || Sum(_flatSum, x, y, Building) < Square(Building)) continue;
					if (Sum(_knownSum, x, y, Village) < LeastKnown * Square(Village)) continue;
					if (Sum(_flatSum, x, y, Village) < LeastFlat * Square(Village)) continue;
					var site = new Site { X = x, Y = y };
					if (Judge(ref site, things, camp)) sites.Add(site);
				}
			sites.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
			var best = new List<Site>();
			var pits = Pits();
			foreach (var site in sites) {
				bool clear = !Buries(site, pits);
				foreach (var other in best)
					if (Distance(site, new Vector2(other.X * Step, other.Y * Step)) < Apart) { clear = false; break; }
				if (!clear) continue;
				best.Add(site);
				if (best.Count == Most) break;
			}
			return best;
		}

		// The ground of every pit of clay, sand and stone. A pit's building must stand on it, so one that
		// is covered whole is lost. A mine only has to reach its ore, which stays in reach beside it.
		private static List<Rect> Pits() {
			var pits = new List<Rect>();
			foreach (var found in SettlementScan.DepositThings()) {
				var pit = found.Thing is Component thing ? thing.GetComponentInChildren<Resource>() : null;
				var ground = pit != null ? Cell.Footprint(pit) : null;
				if (ground != null) pits.Add(ground.Value);
			}
			return pits;
		}

		// Whether the Town Center would leave less than a cell of some pit clear on every side.
		private static bool Buries(Site site, List<Rect> pits) {
			var ground = Placement.TownCentreGround(new Vector2Int(site.X * Step, site.Y * Step));
			float spare = 0.9f * MapGrid.Rect(Vector2Int.zero).width;
			foreach (var pit in pits)
				if (pit.xMin > ground.xMin - spare && pit.xMax < ground.xMax + spare
					&& pit.yMin > ground.yMin - spare && pit.yMax < ground.yMax + spare) return true;
			return false;
		}

		private static float Distance(Site site, Vector2 at) => Vector2.Distance(new Vector2(site.X * Step, site.Y * Step), at);

		// 1 up to one distance, 0 from another on, and evenly between.
		private static float Near(float distance, float full, float none) => Mathf.Clamp01((none - distance) / (none - full));

		private static bool Judge(ref Site site, List<Thing> things, float camp) {
			float clay = 0f, coal = 0f, iron = 0f, deer = 0f, fish = 0f, danger = 0f;
			foreach (var thing in things) {
				float distance = Distance(site, thing.At);
				switch (thing.Kind) {
					case Kind.Wolf:
						if (distance < WolfNever) return false;
						danger = Mathf.Max(danger, WolfCost * Near(distance, WolfNever, WolfClear));
						break;
					case Kind.Boar:
						if (distance < BoarNever) return false;
						danger = Mathf.Max(danger, BoarCost * Near(distance, BoarNever, BoarClear));
						break;
					case Kind.Camp:
						if (distance < camp) return false;
						break;
					case Kind.Clay: clay = Mathf.Max(clay, Near(distance, 25, OreFar)); break;
					case Kind.Coal: coal = Mathf.Max(coal, Near(distance, 30, OreFar)); break;
					case Kind.Iron: iron = Mathf.Max(iron, Near(distance, 30, OreFar)); break;
					case Kind.Deer: deer += thing.Count * Near(distance, 15, FoodFar); break;
					case Kind.Fish: fish += Near(distance, 15, FoodFar); break;
				}
			}
			int x = site.X, y = site.Y;
			float farm = BestFarm(ref site);
			float underneath = Sum(_fertilitySum, x, y, Building) / (float)Square(Building);
			int land = Mathf.Max(1, Sum(_landSum, x, y, Village));
			float groundwater = Sum(_groundwaterSum, x, y, Village) / (float)land;
			site.Score = FlatWorth * Sum(_flatSum, x, y, Village) / Square(Village)
				+ GroundwaterWorth * Mathf.Clamp01((groundwater - 30f) / 50f)
				+ FertilityWorth * (Mathf.Clamp01((farm - 20f) / 60f) - 0.25f * Mathf.Clamp01((underneath - 40f) / 40f))
				+ FoodWorth * Mathf.Clamp01(deer / 12f + fish / 3f)
				+ WaterWorth * Mathf.Clamp01(Sum(_waterSum, x, y, (int)WaterFar / Step) / 20f)
				+ ClayWorth * clay + CoalWorth * coal + IronWorth * iron
				- danger;
			return true;
		}

		// The best square of farm land round a site: its fertility in percent, and where it is. A nearer
		// one is worth a little less fertility. 0, and no place, when there is none.
		private static float BestFarm(ref Site site) {
			float best = 0f, worth = 0f;
			site.FarmX = -1;
			for (int dx = -FarmFar; dx <= FarmFar; dx += 2)
				for (int dy = -FarmFar; dy <= FarmFar; dy += 2) {
					if (Mathf.Abs(dx) < FarmNear && Mathf.Abs(dy) < FarmNear) continue;
					int x = site.X + dx, y = site.Y + dy;
					if (x < Farm || y < Farm || x >= _width - Farm || y >= _depth - Farm) continue;
					int flat = Sum(_flatSum, x, y, Farm);
					if (flat < FarmLeast) continue;
					float fertility = Sum(_farmSum, x, y, Farm) / (float)flat;
					float value = fertility - 0.5f * Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
					if (value <= worth) continue;
					worth = value;
					best = fertility;
					site.FarmX = x;
					site.FarmY = y;
				}
			return best;
		}

		// ---- the words ----

		// Plain words, no figures, as the owner chose: "Site 1, very flat, good farmland, fair
		// groundwater, Deer, Clay and Coal nearby, Iron Ore further off, wolves in the distance". What is not said is not within reach.
		private static string Describe(int number, Site site, List<Thing> things) {
			int x = site.X, y = site.Y;
			float flat = Sum(_flatSum, x, y, Village) / (float)Square(Village);
			var parts = new List<string> {
				Loc.T("scanner.sites.site", new { number }),
				Loc.T(flat >= 0.85f ? "scanner.sites.flat.very" : flat >= 0.65f ? "scanner.sites.flat.mostly"
					: flat >= 0.45f ? "scanner.sites.flat.partly" : "scanner.sites.flat.hilly"),
			};
			float farm = site.FarmX < 0 ? 0f : Sum(_farmSum, site.FarmX, site.FarmY, Farm) / (float)Sum(_flatSum, site.FarmX, site.FarmY, Farm);
			parts.Add(Loc.T(farm >= 65f ? "scanner.sites.farm.good" : farm >= 45f ? "scanner.sites.farm.fair" : "scanner.sites.farm.poor"));
			float groundwater = Sum(_groundwaterSum, x, y, Village) / (float)Mathf.Max(1, Sum(_landSum, x, y, Village));
			parts.Add(Loc.T(groundwater >= 60f ? "scanner.sites.groundwater.good" : groundwater >= 40f ? "scanner.sites.groundwater.fair" : "scanner.sites.dry"));

			List<string> near = new List<string>(), far = new List<string>();
			void Sort(float distance, float reach, string name) {
				if (distance <= reach) (distance <= Close ? near : far).Add(name);
			}
			Sort(Nearest(site, things, Kind.Deer), FoodFar, GameText.Get("AnimalDisplayName_Deer"));
			Sort(Nearest(site, things, Kind.Fish), FoodFar, GameText.Get("ResourceInfo_Title_FishSchool"));
			Sort(NearestWater(site), WaterFar, Loc.T("map.ground.water"));
			Sort(Nearest(site, things, Kind.Clay), OreFar, GameText.Get("ItemDescriptionSingular_Clay"));
			Sort(Nearest(site, things, Kind.Coal), OreFar, GameText.Get("ItemDescriptionSingular_Coal"));
			Sort(Nearest(site, things, Kind.Iron), OreFar, GameText.Get("ItemDescriptionSingular_IronOre"));
			if (near.Count > 0) parts.Add(Loc.T("scanner.sites.near", new { things = Listed(near) }));
			if (far.Count > 0) parts.Add(Loc.T("scanner.sites.far", new { things = Listed(far) }));

			// Wolves and raiders any nearer have ruled the site out.
			if (Nearest(site, things, Kind.Wolf) <= WolfClear) parts.Add(Loc.T("scanner.sites.wolves"));
			float boars = Nearest(site, things, Kind.Boar);
			if (boars <= BoarClear) parts.Add(Loc.T(boars <= Close ? "scanner.sites.boars" : "scanner.sites.boars.far"));
			if (Nearest(site, things, Kind.Camp) <= OreFar) parts.Add(Loc.T("scanner.sites.raiders"));
			if (Sum(_knownSum, x, y, Village) < 0.9f * Square(Village)) parts.Add(Loc.T("scanner.sites.unexplored"));
			return Spoken.Join(parts);
		}

		private static float Nearest(Site site, List<Thing> things, Kind kind) {
			float best = float.MaxValue;
			foreach (var thing in things) if (thing.Kind == kind) best = Mathf.Min(best, Distance(site, thing.At));
			return best;
		}

		// "Clay, Coal and Deer".
		private static string Listed(List<string> names) {
			if (names.Count == 1) return names[0];
			string list = Spoken.Join(names.GetRange(0, names.Count - 1));
			return Loc.T("scanner.sites.and", new { list, last = names[names.Count - 1] });
		}

		private static float NearestWater(Site site) {
			float best = float.MaxValue;
			int reach = (int)WaterFar / Step;
			for (int x = Mathf.Max(0, site.X - reach); x <= Mathf.Min(_width - 1, site.X + reach); x++)
				for (int y = Mathf.Max(0, site.Y - reach); y <= Mathf.Min(_depth - 1, site.Y + reach); y++) {
					int at = x * _depth + y;
					if (_known[at] && _water[at]) best = Mathf.Min(best, Distance(site, new Vector2(x * Step, y * Step)));
				}
			return best;
		}
	}
}
