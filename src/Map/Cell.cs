using System.Collections.Generic;
using AIPathfinding;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>What covers a cell: the game's water, or the ground by its hidden biome.</summary>
	public enum Ground { Soil, Sand, Rock, Water, ShallowWater, River }

	/// <summary>
	/// One cell, looked up live for one readout. Handed to every readout piece and to the
	/// footsteps, so each reads the same facts. Each fact is looked up the first time it is
	/// asked. Never kept past the frame.
	///
	/// What the game keeps in lists of the whole map (villagers, planted trees, fields, the
	/// terrain's objects) a cell asks of its <see cref="CellScope"/>. A readout of many cells
	/// gives them all one scope, so each list is walked once.
	///
	/// The game has no single map of cells. A cell's contents come from: the pathing grid's node
	/// (buildings, roads, walls, bridges, dens on it), the terrain's tree grid (one tree per
	/// cell), the terrain's object space (resources and animals at points; pits and build sites
	/// with a footprint), the villager list, the terrain's water and biomes, and the fog.
	/// </summary>
	public sealed class Cell {
		public Vector2Int Position { get; }
		public Rect Rect { get; }
		public Vector3 Center { get; }
		public AIGridNode Node { get; }

		private CellScope _scope;

		private Cell(Vector2Int position, CellScope scope) {
			Position = position;
			Rect = MapGrid.Rect(position);
			Center = MapGrid.Center(position);
			Node = MapGrid.Node(position);
			_scope = scope;
		}

		/// <summary>The live cell, or null outside the grid or with no settlement.</summary>
		public static Cell At(Vector2Int position) => At(position, null);

		/// <summary>The live cell, one of the many of <paramref name="scope"/> read together. A
		/// scope that does not hold the cell is not used.</summary>
		internal static Cell At(Vector2Int position, CellScope scope) =>
			SettlementMap.Loaded && MapGrid.InBounds(position)
				? new Cell(position, scope != null && scope.Holds(position) ? scope : null) : null;

		private CellScope Scope => _scope ?? (_scope = CellScope.Of(Position));

		private static GameManager Game => FarthestSight.Game.FfState.Manager;

		// ---- fog ----

		private bool? _explored;

		/// <summary>Whether the player has explored the cell. Nothing under fog is named.</summary>
		public bool Explored {
			get {
				if (_explored == null) _explored = Fog.Explored(Center);
				return _explored.Value;
			}
		}

		/// <summary>Whether the cell is in view of the town now. Out of view the land still shows, but
		/// not the wild animals and raiders on it.</summary>
		public bool Seen => Fog.Seen(Center);

		/// <summary>The flags the player has set on the cell (exploration points): the game shows them
		/// through the fog.</summary>
		public List<FlagResource> Flags {
			get {
				var here = new List<FlagResource>();
				var all = Game?.resourceManager?.flagsRO;
				if (all != null)
					foreach (var flag in all) {
						if (flag == null) continue;
						var at = flag.transform.position;
						if (Rect.Contains(new Vector2(at.x, at.z))) here.Add(flag);
					}
				return here;
			}
		}

		// ---- the pathing grid's occupants ----

		private List<Building> _buildings;
		private AnimalDen _den;

		/// <summary>The buildings standing on the cell, roads, walls and bridges included.</summary>
		public List<Building> Buildings { get { Occupants(); return _buildings; } }

		/// <summary>An animal den on the cell, or null.</summary>
		public AnimalDen Den { get { Occupants(); return _den; } }

		private void Occupants() {
			if (_buildings != null) return;
			_buildings = new List<Building>();
			var occupants = Node?.occupantsAtNode;
			if (occupants != null)
				foreach (var occupant in occupants) {
					if (occupant.IsNull()) continue;
					if (occupant is Building building) {
						if (!_buildings.Contains(building)) _buildings.Add(building);
					} else if (occupant is AnimalDen den && _den == null) _den = den;
				}
			// A supply wagon stands on the ground without taking cells of the pathing grid: it is on
			// the cells its body covers.
			var wagons = Game?.resourceManager?.supplyWagonsRO;
			if (wagons == null) return;
			foreach (var wagon in wagons) {
				if (wagon == null || _buildings.Contains(wagon)) continue;
				var body = wagon.GetComponent<BoxCollider>();
				var bounds = body != null ? body.bounds : new Bounds(wagon.transform.position, Vector3.zero);
				if (new Rect(bounds.min.x, bounds.min.z, bounds.size.x, bounds.size.z).Overlaps(Rect)) _buildings.Add(wagon);
			}
		}

		/// <summary>What is left of the settlement's destroyed buildings on the cell. Not buildings to
		/// the game, nor resources, as the wild ruins among <see cref="Things"/> are.</summary>
		public List<BuildingRuins> Ruins => Scope.Ruins(Position) ?? NoRuins;

		private static readonly List<BuildingRuins> NoRuins = new List<BuildingRuins>();

		// ---- roads ----

		private bool _roadRead;
		private SplineRoadContainer _road;

		/// <summary>The road crossing the cell, or null. A road is a curve of the game's, not a
		/// building on the grid: the game's own test for a road over a rectangle finds it. A road
		/// still being laid out is not one.</summary>
		public SplineRoadContainer Road {
			get {
				if (_roadRead) return _road;
				_roadRead = true;
				var roads = FarthestSight.Game.FfState.Manager?.roadManager;
				if (roads == null) return null;
				// A little inside the cell: a road along the next cell only touches its edge.
				var cell = MapGrid.Rect(Position);
				var rect = new Rect(cell.x + 0.25f, cell.y + 0.25f, cell.width - 0.5f, cell.height - 0.5f);
				if (roads.RectOverlapsExistingRoad(rect, out var road) && road != null) _road = road.splineRoadContainer;
				return _road;
			}
		}

		// ---- fields and graveyards ----

		private bool _areasRead;
		private Cropfield _field;
		private Graveyard _graveyard;

		/// <summary>The crop field the cell is in, or null. Fields are not on the pathing grid: each
		/// keeps its rectangles as bounds.</summary>
		public Cropfield Field { get { Areas(); return _field; } }

		/// <summary>The graveyard the cell is in, or null.</summary>
		public Graveyard Graveyard { get { Areas(); return _graveyard; } }

		private void Areas() {
			if (_areasRead) return;
			_areasRead = true;
			_field = Scope.Field(Center);
			_graveyard = Scope.Graveyard(Center);
		}

		private List<Herd> _pastures;

		/// <summary>The herds whose grazing area takes in the cell. Pastures may overlap, and lie
		/// over fields and trees alike.</summary>
		public List<Herd> Pastures {
			get {
				if (_pastures != null) return _pastures;
				_pastures = new List<Herd>();
				var animals = FarthestSight.Game.FfState.Manager?.animalManager;
				if (animals == null) return _pastures;
				foreach (var herd in animals.herds)
					if (herd != null && herd.homeBuilding != null && herd.activeGrazingArea != null && Inside(herd.grazingBounds))
						_pastures.Add(herd);
				return _pastures;
			}
		}

		private bool Inside(Bounds bounds) =>
			Center.x > bounds.min.x && Center.x < bounds.max.x && Center.z > bounds.min.z && Center.z < bounds.max.z;

		// ---- the tree grid ----

		private bool _treeRead;
		private TreeResource _tree;

		/// <summary>The tree on the cell, as its species' prefab (the live tree is a terrain
		/// instance with no object of its own until it is cut), or a planted fruit tree, which is
		/// an object of its own two cells square. Null for none.</summary>
		public TreeResource Tree {
			get {
				if (_treeRead) return _tree;
				_treeRead = true;
				var planted = Scope.FruitTree(Center);
				if (planted != null) return _tree = planted;
				int index = TreeIndex;
				if (index < 0) return null;
				// The grid's entries are large structs: only the one field is read, in place.
				var kind = TerrainData.TreeGrid.Objects[index].prototype;
				if (kind == null || kind.prefab == null) return null;
				_tree = kind.prefab.GetComponent<TreeResource>();
				return _tree;
			}
		}

		/// <summary>The object of the cell's wild tree, or null while it is only part of the terrain:
		/// the game gives a tree one the first time it, or a tree beside it, is clicked or marked, and
		/// keeps it.</summary>
		public GameObject TreeObject {
			get {
				int index = TreeIndex;
				return index < 0 ? null : TerrainData.TreeGrid.Objects[index].spawnedInstance;
			}
		}

		// The cell's place in the tree grid, or -1.
		private int TreeIndex {
			get {
				var data = TerrainData;
				if (data == null) return -1;
				float step = data.WorldSize / data.TreeGridSize;
				int x = Mathf.FloorToInt(Center.x / step), z = Mathf.FloorToInt(Center.z / step);
				if (x < 0 || z < 0 || x >= data.TreeGridSize || z >= data.TreeGridSize) return -1;
				int index = x + data.TreeGrid.GetWidth() * z;
				var trees = data.TreeGrid.Objects;
				return trees != null && index < trees.Length ? index : -1;
			}
		}

		private static LibTerrain2.Terrain2Data TerrainData =>
			(Game?.terrainManager as Terrain2Manager)?.terrain?.Data;

		// ---- the object space ----

		private List<Resource> _things;
		private List<BuildSite> _sites;

		/// <summary>What lies on the cell: harvestable and forageable things, pits and deposits.
		/// Not trees (<see cref="Tree"/>), buildings, build sites or animals.</summary>
		public List<Resource> Things { get { Objects(); return _things; } }

		/// <summary>Animals, raiders and wagons on the cell that the player can see.</summary>
		internal List<Scanner.Found> Movers => Scope.Movers(Position) ?? NoMovers;

		private static readonly List<Scanner.Found> NoMovers = new List<Scanner.Found>();

		/// <summary>Build sites whose ground covers the cell.</summary>
		public List<BuildSite> Sites { get { Objects(); return _sites; } }

		private bool _markedHarvest, _markedClear;

		/// <summary>Something on the cell, a tree or a thing, is marked for harvest.</summary>
		public bool MarkedForHarvest { get { Objects(); return _markedHarvest; } }

		/// <summary>Something on the cell is marked to be cleared away.</summary>
		public bool MarkedForClearing { get { Objects(); return _markedClear; } }

		private void Objects() {
			if (_things != null) return;
			_things = new List<Resource>();
			_sites = new List<BuildSite>();
			var scope = Scope;
			foreach (var site in scope.Sites)
				if (site != null && site.rect.Overlaps(Rect)) _sites.Add(site);
			var here = scope.Resources(Position);
			if (here == null) return;
			foreach (var resource in here) {
				if (resource is TreeResource) {
					// A tree is an object only once it has been marked.
					Mark(resource);
					continue;
				}
				if (resource is LandAnimalResource) continue; // among the movers
				_things.Add(resource);
				Mark(resource);
			}
		}

		private void Mark(Resource resource) {
			// The game marks every flag available, which is what set to be harvested reads.
			if (resource is FlagResource) return;
			if (resource.setToBeCleared) _markedClear = true;
			else if (resource.IsSetToBeHarvested()) _markedHarvest = true;
		}

		private bool Covers(Resource resource) => Covers(resource, Rect);

		/// <summary>Whether a thing lies in <paramref name="area"/>: a pit by its footprint,
		/// everything else at its point.</summary>
		internal static bool Covers(Resource resource, Rect area) {
			var footprint = Footprint(resource);
			if (footprint != null) return footprint.Value.Overlaps(area);
			var at = resource.transform.position;
			return area.Contains(new Vector2(at.x, at.z));
		}

		/// <summary>The ground a pit covers, or null for a thing that lies at a point.</summary>
		internal static Rect? Footprint(Resource resource) {
			BoxCollider footprint = null;
			switch (resource) {
				case StonePitResource stone: footprint = stone.gridCollider; break;
				case SandPitResource sand: footprint = sand.gridCollider; break;
				case ClayPitResource clay: footprint = clay.gridCollider; break;
			}
			if (footprint == null) return null;
			var bounds = footprint.bounds;
			return new Rect(bounds.min.x, bounds.min.z, bounds.size.x, bounds.size.z);
		}

		// ---- the clear and manage tools' selection ----

		private bool? _selected;

		/// <summary>Something on the cell is in the clear or manage tool's selection, waiting for
		/// its panel's buttons. The game empties the selection when the tool is turned off.</summary>
		public bool Selected {
			get {
				if (_selected != null) return _selected.Value;
				_selected = false;
				var chosen = Game?.uiManager?.objectSelection?.selectedObjs;
				if (chosen == null || chosen.Count == 0) return false;
				foreach (var obj in chosen) {
					if (obj == null) continue;
					var building = obj.GetComponent<Building>();
					if (building != null) {
						if (Buildings.Contains(building)) return (_selected = true).Value;
						continue;
					}
					var road = obj.GetComponentInParent<SplineRoadContainer>();
					if (road != null) {
						if (Road == road) return (_selected = true).Value;
						continue;
					}
					var resource = obj.GetComponent<Resource>();
					if (resource != null && Covers(resource)) return (_selected = true).Value;
				}
				return false;
			}
		}

		// ---- ore, fish and herds ----

		private List<MineralSite> _oreSites;
		private List<FishSchool> _fish;

		/// <summary>The ore sites the cell's middle lies in: iron, gold and coal under the ground.</summary>
		public List<MineralSite> OreSites {
			get {
				if (_oreSites != null) return _oreSites;
				var here = Scope.OreSites(Center);
				_oreSites = here != null ? new List<MineralSite>(here) : new List<MineralSite>();
				return _oreSites;
			}
		}

		/// <summary>The deposit an ore site belongs to, with its name and count, or null.</summary>
		public MineralDeposit DepositOf(MineralSite site) => Scope.Deposit(site);

		/// <summary>The fish schools on the cell, in water.</summary>
		public List<FishSchool> FishSchools {
			get {
				if (_fish != null) return _fish;
				var here = Scope.FishSchools(Position);
				_fish = here != null ? new List<FishSchool>(here) : new List<FishSchool>();
				return _fish;
			}
		}

		private List<SpawnAreaProxy> _herds;

		/// <summary>The herds of wild animals whose marker stands on the cell.</summary>
		public List<SpawnAreaProxy> WildHerds {
			get {
				if (_herds != null) return _herds;
				var here = Scope.Herds(Position);
				_herds = here != null ? new List<SpawnAreaProxy>(here) : new List<SpawnAreaProxy>();
				return _herds;
			}
		}

		// ---- villagers ----

		private List<Villager> _villagers;

		/// <summary>The villagers standing on the cell.</summary>
		public List<Villager> Villagers {
			get {
				if (_villagers != null) return _villagers;
				// A list of the cell's own: the scope's is shared by every cell that asks.
				var here = Scope.Villagers(Position);
				_villagers = here != null ? new List<Villager>(here) : new List<Villager>();
				return _villagers;
			}
		}

		// ---- ground ----

		private Ground? _ground;

		/// <summary>The water on the cell, or the ground by its biome.</summary>
		public Ground Ground {
			get {
				if (_ground == null) _ground = ReadGround();
				return _ground.Value;
			}
		}

		public bool IsWater => Ground == Ground.Water || Ground == Ground.ShallowWater || Ground == Ground.River;

		/// <summary>Whether villagers can walk on the cell, ignoring buildings: water too deep and
		/// ground the game marks unpathable are not.</summary>
		public bool Walkable => Node == null || (Node.pathableFlags & AIGridGraph.notPathableMask) == 0;

		private Ground ReadGround() {
			var game = Game;
			var terrain = game?.terrainManager;
			if (terrain == null) return Ground.Soil;
			var middle = new Vector2(Center.x, Center.z);
			bool deep = Node != null && (Node.pathableFlags & AIGridNode.PathableFlags.InWater) != 0;
			if (game.fishingManager != null && game.fishingManager.IsInRiver(Center, 1f, 1f, out _)) return Ground.River;
			if (terrain.GetIsWater(middle, 1f, 1f, 1f, out bool _)) return deep ? Ground.Water : Ground.ShallowWater;
			if (deep) return Ground.Water;
			return BiomeGround(terrain);
		}

		// The biome that covers most of the cell. Several biomes can share a type.
		private Ground BiomeGround(TerrainManagerBase terrain) {
			float land = 0f, beach = 0f, mountain = 0f;
			foreach (var pair in terrain.GetBiomePercentsInRect(Rect)) {
				if (pair.Key == null) continue;
				switch (pair.Key.biomeType) {
					case TerrainGen.TerrainBiome.BiomeType.Beach: beach += pair.Value; break;
					case TerrainGen.TerrainBiome.BiomeType.Mountain: mountain += pair.Value; break;
					default: land += pair.Value; break;
				}
			}
			if (mountain > land && mountain >= beach) return Ground.Rock;
			if (beach > land) return Ground.Sand;
			return Ground.Soil;
		}

		/// <summary>Whether the ground is too steep for the game's grid things (fields, roads,
		/// walls) on this cell: its own test for a grid cell (<c>PlacementValidityHelper</c>).</summary>
		public bool Steep {
			get {
				var game = Game;
				if (game?.terrainManager == null || game.buildManager == null) return false;
				return game.terrainManager.CalculateFlatness(Rect.center, Rect.width, Rect.height, 2.5f) >= game.buildManager.gridterrainHeightSdev;
			}
		}

		/// <summary>The height of the ground above the map's water level, in metres.</summary>
		public float Height {
			get {
				var terrain = Game?.terrainManager;
				return terrain == null ? 0f : Center.y - terrain.seaLevel;
			}
		}
	}
}
