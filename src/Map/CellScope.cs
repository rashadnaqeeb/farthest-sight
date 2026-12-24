using System.Collections.Generic;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The game's lists narrowed to a block of cells, for one readout. A cell asks its scope, not
	/// the game, for the villagers, planted trees, fields, graveyards and objects on it. So a
	/// readout of many cells (the big cursor, a skip) walks each of the game's lists once, not
	/// once a cell: with hundreds of villagers and fruit trees that is the difference between a
	/// stutter and none. A cell read on its own has a scope of itself.
	///
	/// Each list is read from the game the first time it is asked for. Never kept past the frame.
	/// </summary>
	internal sealed class CellScope {
		/// <summary>How far round the block the object space is searched, in metres, for things
		/// whose footprint reaches into it from a middle further off (pits, build sites).</summary>
		private const float FootprintReach = 25f;

		private readonly Vector2Int _min;
		private readonly int _width, _depth;
		private readonly Rect _world;
		private readonly float _node;

		/// <summary>The block from <paramref name="min"/> to <paramref name="max"/>, both in it.</summary>
		public CellScope(Vector2Int min, Vector2Int max) {
			_min = min;
			_width = max.x - min.x + 1;
			_depth = max.y - min.y + 1;
			Rect low = MapGrid.Rect(min), high = MapGrid.Rect(max);
			_world = Rect.MinMaxRect(low.xMin, low.yMin, high.xMax, high.yMax);
			_node = low.width;
		}

		public static CellScope Of(Vector2Int cell) => new CellScope(cell, cell);

		public static CellScope Around(Vector2Int middle, int radius) =>
			new CellScope(middle - new Vector2Int(radius, radius), middle + new Vector2Int(radius, radius));

		/// <summary>The <paramref name="length"/> cells from <paramref name="start"/> along a step.</summary>
		public static CellScope Along(Vector2Int start, Vector2Int step, int length) {
			var end = start + step * (length - 1);
			return new CellScope(Vector2Int.Min(start, end), Vector2Int.Max(start, end));
		}

		public bool Holds(Vector2Int cell) =>
			cell.x >= _min.x && cell.y >= _min.y && cell.x < _min.x + _width && cell.y < _min.y + _depth;

		private static GameManager Game => FarthestSight.Game.FfState.Manager;

		private int Slot(Vector2Int cell) => (cell.x - _min.x) * _depth + (cell.y - _min.y);

		// The slot of the cell a point of the block lies in.
		private int SlotAt(float x, float z) {
			if (_width == 1 && _depth == 1) return 0;
			int cx = Mathf.Clamp(Mathf.FloorToInt((x - _world.xMin) / _node), 0, _width - 1);
			int cy = Mathf.Clamp(Mathf.FloorToInt((z - _world.yMin) / _node), 0, _depth - 1);
			return cx * _depth + cy;
		}

		private bool Reaches(Bounds bounds) =>
			bounds.min.x < _world.xMax && bounds.max.x > _world.xMin && bounds.min.z < _world.yMax && bounds.max.z > _world.yMin;

		private static bool Inside(Bounds bounds, Vector3 point) =>
			point.x > bounds.min.x && point.x < bounds.max.x && point.z > bounds.min.z && point.z < bounds.max.z;

		private static void Put<T>(List<T>[] slots, int slot, T item) {
			if (slots[slot] == null) slots[slot] = new List<T>();
			slots[slot].Add(item);
		}

		// ---- villagers ----

		private List<Villager>[] _villagers;

		/// <summary>The villagers standing on a cell of the block. Null for none.</summary>
		public List<Villager> Villagers(Vector2Int cell) {
			if (_villagers == null) {
				_villagers = new List<Villager>[_width * _depth];
				var all = Game?.resourceManager?.villagersRO;
				if (all != null)
					foreach (var villager in all) {
						if (villager == null) continue;
						var at = villager.transform.position;
						if (_world.Contains(new Vector2(at.x, at.z))) Put(_villagers, SlotAt(at.x, at.z), villager);
					}
			}
			return _villagers[Slot(cell)];
		}

		// ---- animals, raiders, wagons ----

		private List<Scanner.Found>[] _movers;

		/// <summary>The animals, raiders and wagons standing on a cell of the block that the player can
		/// see. Null for none.</summary>
		internal List<Scanner.Found> Movers(Vector2Int cell) {
			if (_movers == null) {
				_movers = new List<Scanner.Found>[_width * _depth];
				foreach (var found in Scanner.SettlementScan.Movers(point => _world.Contains(new Vector2(point.x, point.z)))) {
					// Out of view, the game does not show a wild animal or a raider.
					if (found.Moves && Fog.Hides(found.Thing as Component)) continue;
					var at = found.Where();
					Put(_movers, SlotAt(at.x, at.z), found);
				}
			}
			return _movers[Slot(cell)];
		}

		// ---- planted trees, fields, graveyards: each a rectangle on the ground ----

		private List<KeyValuePair<FruitTreeResource, Bounds>> _fruit;
		private List<KeyValuePair<Cropfield, Bounds>> _fields;
		private List<KeyValuePair<Graveyard, Bounds>> _graveyards;

		/// <summary>The planted fruit tree a point is under, or null.</summary>
		public FruitTreeResource FruitTree(Vector3 point) {
			if (_fruit == null) {
				_fruit = new List<KeyValuePair<FruitTreeResource, Bounds>>();
				var all = Game?.resourceManager?.fruitTreeResourceInstancesRO;
				if (all != null)
					foreach (var planted in all) {
						if (planted == null || planted.gridCollider == null) continue;
						var bounds = planted.gridCollider.bounds;
						if (Reaches(bounds)) _fruit.Add(new KeyValuePair<FruitTreeResource, Bounds>(planted, bounds));
					}
			}
			foreach (var pair in _fruit)
				if (Inside(pair.Value, point)) return pair.Key;
			return null;
		}

		/// <summary>The crop field a point is in, or null. Fields are not on the pathing grid:
		/// each keeps its rectangles as bounds.</summary>
		public Cropfield Field(Vector3 point) {
			if (_fields == null) {
				_fields = new List<KeyValuePair<Cropfield, Bounds>>();
				var all = Game?.resourceManager?.cropFieldsRO;
				if (all != null)
					foreach (var field in all) {
						if (field == null || field.boundsList == null) continue;
						foreach (var bounds in field.boundsList)
							if (Reaches(bounds)) _fields.Add(new KeyValuePair<Cropfield, Bounds>(field, bounds));
					}
			}
			foreach (var pair in _fields)
				if (Inside(pair.Value, point)) return pair.Key;
			return null;
		}

		/// <summary>The graveyard a point is in, or null.</summary>
		public Graveyard Graveyard(Vector3 point) {
			if (_graveyards == null) {
				_graveyards = new List<KeyValuePair<Graveyard, Bounds>>();
				var all = Game?.resourceManager?.graveyardsRO;
				if (all != null)
					foreach (var graveyard in all) {
						if (graveyard == null || graveyard.gridCollider == null) continue;
						var bounds = graveyard.gridCollider.bounds;
						if (Reaches(bounds)) _graveyards.Add(new KeyValuePair<Graveyard, Bounds>(graveyard, bounds));
					}
			}
			foreach (var pair in _graveyards)
				if (Inside(pair.Value, point)) return pair.Key;
			return null;
		}

		// ---- ruins of the settlement's own buildings ----

		private List<BuildingRuins>[] _ruins;

		/// <summary>What is left of destroyed buildings on a cell of the block. The game keeps the
		/// cells each building stood on. Null for none.</summary>
		public List<BuildingRuins> Ruins(Vector2Int cell) {
			if (_ruins == null) {
				_ruins = new List<BuildingRuins>[_width * _depth];
				var resources = Game?.resourceManager;
				if (resources != null) {
					foreach (var ruins in resources.buildingRuinsRO) Put(ruins);
					foreach (var ruins in resources.tCBuildingRuinsRO) Put(ruins);
				}
			}
			return _ruins[Slot(cell)];
		}

		private void Put(BuildingRuins ruins) {
			if (ruins == null) return;
			var cells = ruins.gridCellLocations;
			if (cells != null && cells.Length > 0) {
				foreach (var at in cells)
					if (_world.Contains(at)) Put(SlotAt(at.x, at.y), ruins);
				return;
			}
			var body = ruins.GetComponent<BoxCollider>();
			var bounds = body != null ? body.bounds : new Bounds(ruins.transform.position, Vector3.one);
			if (!Reaches(bounds)) return;
			for (int x = 0; x < _width; x++)
				for (int y = 0; y < _depth; y++)
					if (Inside(bounds, MapGrid.Center(new Vector2Int(_min.x + x, _min.y + y)))) Put(x * _depth + y, ruins);
		}

		// The game lists a town center's ruins twice over.
		private void Put(int slot, BuildingRuins ruins) {
			if (_ruins[slot] == null || !_ruins[slot].Contains(ruins)) Put(_ruins, slot, ruins);
		}

		// ---- the object space ----

		private List<Resource>[] _resources;
		private List<BuildSite> _sites;

		/// <summary>The terrain's objects that lie on a cell of the block, in the game's order: a
		/// pit by its footprint, everything else at its point. Marked trees, animals and things
		/// alike; not planted trees, buildings or build sites. Null for none.</summary>
		public List<Resource> Resources(Vector2Int cell) {
			Objects();
			return _resources[Slot(cell)];
		}

		/// <summary>The build sites near the block, each once. A cell tests each site's ground.</summary>
		public List<BuildSite> Sites {
			get {
				Objects();
				return _sites;
			}
		}

		// What the game keeps as a thing of its own only for villagers to work at: a building's upkeep,
		// a fire to put out, a field's tilling, burning and store. It is the building or the field, and
		// always set to be harvested.
		private static bool IsJob(Resource resource) =>
			resource is BuildingUpkeepResource || resource is ExtinguishFireResource || resource is TillingResource
			|| resource is VegetableFieldCropFireWorkResource || resource is CropfieldStorage;

		private void Objects() {
			if (_resources != null) return;
			_resources = new List<Resource>[_width * _depth];
			_sites = new List<BuildSite>();
			var terrain = Game?.terrainManager;
			if (terrain == null) return;
			var around = Rect.MinMaxRect(_world.xMin - FootprintReach, _world.yMin - FootprintReach,
				_world.xMax + FootprintReach, _world.yMax + FootprintReach);
			foreach (var obj in terrain.GetObjectsInRect(around)) {
				if (obj == null) continue;
				var resource = obj.GetComponent<Resource>();
				// A planted tree is the cell's tree, read with the tree grid. A graveyard's plots are the
				// graveyard; the game has every one of them set to be harvested.
				if (resource == null || resource is Building || resource is FruitTreeResource || resource is GravePlot || IsJob(resource)) continue;
				if (resource is BuildSiteResource) {
					var site = obj.GetComponentInParent<BuildSite>();
					if (site != null && !_sites.Contains(site)) _sites.Add(site);
					continue;
				}
				var footprint = Cell.Footprint(resource);
				if (footprint == null) {
					var at = resource.transform.position;
					if (_world.Contains(new Vector2(at.x, at.z))) Put(_resources, SlotAt(at.x, at.z), resource);
					continue;
				}
				var ground = footprint.Value;
				if (!ground.Overlaps(_world)) continue;
				for (int x = 0; x < _width; x++)
					for (int y = 0; y < _depth; y++)
						if (ground.Overlaps(MapGrid.Rect(new Vector2Int(_min.x + x, _min.y + y)))) Put(_resources, x * _depth + y, resource);
			}
		}

		// ---- ore, fish and herds ----

		private List<MineralSite> _ore;
		private Dictionary<int, MineralDeposit> _deposits;
		private List<FishSchool>[] _fish;

		/// <summary>The ore sites under a point, or null for none. Iron, gold and coal lie under the
		/// ground as circles: a deposit is one or more of them sharing an id. The game paints the
		/// same circles when a mine is being placed (<c>PlaceableResourceGridMinerals</c>).</summary>
		public List<MineralSite> OreSites(Vector3 point) {
			if (_ore == null) {
				_ore = new List<MineralSite>();
				var all = Game?.mineralManager?.mineralSites;
				if (all != null)
					foreach (var site in all)
						if (site != null && Near(site.position, site.radius)) _ore.Add(site);
			}
			List<MineralSite> here = null;
			foreach (var site in _ore) {
				float dx = point.x - site.position.x, dz = point.z - site.position.z;
				if (dx * dx + dz * dz <= site.radius * site.radius) (here ??= new List<MineralSite>()).Add(site);
			}
			return here;
		}

		/// <summary>The deposit object an ore site belongs to, which holds its name and what it has
		/// left, or null.</summary>
		public MineralDeposit Deposit(MineralSite site) {
			if (site == null) return null;
			_deposits ??= new Dictionary<int, MineralDeposit>();
			if (!_deposits.TryGetValue(site.id, out var found))
				_deposits[site.id] = found = DepositAt(site.position, d => d.id == site.id);
			return found;
		}

		/// <summary>A deposit object whose ground takes in a point. The game keeps no list of them,
		/// and a search of the scene takes a quarter of a second; each carries a sphere the size of
		/// its ground (<c>MineralManager.CreateMineralSitePrefab</c>), which the physics finds at once.</summary>
		public static MineralDeposit DepositAt(Vector3 point, System.Func<MineralDeposit, bool> which) {
			foreach (var hit in Physics.OverlapSphere(point, 0.5f, ~0, QueryTriggerInteraction.Collide)) {
				var deposit = hit != null ? hit.GetComponentInParent<MineralDeposit>() : null;
				if (deposit != null && which(deposit)) return deposit;
			}
			return null;
		}

		/// <summary>The fish schools whose middle lies on a cell of the block. Null for none.</summary>
		public List<FishSchool> FishSchools(Vector2Int cell) {
			if (_fish == null) {
				_fish = new List<FishSchool>[_width * _depth];
				var all = Game?.fishingManager?.allFishSchools;
				if (all != null)
					foreach (var school in all) {
						if (school == null) continue;
						var at = school.transform.position;
						if (_world.Contains(new Vector2(at.x, at.z))) Put(_fish, SlotAt(at.x, at.z), school);
					}
			}
			return _fish[Slot(cell)];
		}

		private List<SpawnAreaProxy>[] _herds;

		/// <summary>The herds whose marker stands on a cell of the block. Null for none.</summary>
		public List<SpawnAreaProxy> Herds(Vector2Int cell) {
			if (_herds == null) {
				_herds = new List<SpawnAreaProxy>[_width * _depth];
				foreach (var herd in FarthestSight.Map.Herds.All()) {
					var at = herd.transform.position;
					if (_world.Contains(new Vector2(at.x, at.z))) Put(_herds, SlotAt(at.x, at.z), herd);
				}
			}
			return _herds[Slot(cell)];
		}

		// Whether a circle reaches into the block.
		private bool Near(Vector3 centre, float radius) {
			float x = Mathf.Clamp(centre.x, _world.xMin, _world.xMax) - centre.x;
			float z = Mathf.Clamp(centre.z, _world.yMin, _world.yMax) - centre.z;
			return x * x + z * z <= radius * radius;
		}
	}
}
