using AIPathfinding;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The settlement's cells: the game's pathing grid (<see cref="AIGridGraph"/>), one node per
	/// 5 metre cell over the playable square, which the building grid lines up with. A cell is
	/// (x, y): x east, y north, from the south-west corner of the playable square; world is
	/// (x, 0, z). Read live: nothing here is kept.
	/// </summary>
	public static class MapGrid {
		/// <summary>The game's grid, or null with no settlement.</summary>
		public static AIGridGraph Graph {
			get {
				var graph = AIGridGraph.Instance;
				return graph != null && graph.grid != null ? graph : null;
			}
		}

		public static int Width => Graph?.gridWidth ?? 0;
		public static int Depth => Graph?.gridDepth ?? 0;

		public static bool InBounds(Vector2Int cell) {
			var graph = Graph;
			return graph != null && cell.x >= 0 && cell.y >= 0 && cell.x < graph.gridWidth && cell.y < graph.gridDepth;
		}

		/// <summary>The game's node for a cell, or null outside the grid.</summary>
		public static AIGridNode Node(Vector2Int cell) {
			var graph = Graph;
			if (graph == null || !InBounds(cell)) return null;
			return graph.grid[cell.y * graph.gridWidth + cell.x];
		}

		/// <summary>The cell's south-west corner in world x and z.</summary>
		public static Vector2 Corner(Vector2Int cell) {
			var graph = Graph;
			if (graph == null) return default;
			Vector2 origin = graph.Get2DGridBottomleftWorldPos();
			return new Vector2(origin.x + cell.x * graph.nodeSize, origin.y + cell.y * graph.nodeSize);
		}

		/// <summary>The cell's square in world x and z.</summary>
		public static Rect Rect(Vector2Int cell) {
			float size = Graph?.nodeSize ?? 0f;
			return new Rect(Corner(cell), new Vector2(size, size));
		}

		/// <summary>The middle of the cell on the ground.</summary>
		public static Vector3 Center(Vector2Int cell) {
			var graph = Graph;
			if (graph == null) return default;
			Vector2 corner = Corner(cell);
			float x = corner.x + graph.nodeSize / 2f, z = corner.y + graph.nodeSize / 2f;
			var terrain = Game.FfState.Manager?.terrainManager;
			return new Vector3(x, terrain != null ? terrain.GetHeight(x, z) : 0f, z);
		}

		/// <summary>The cell a world position lies in, or null outside the grid.</summary>
		public static Vector2Int? CellOf(Vector3 world) {
			var graph = Graph;
			if (graph == null) return null;
			Vector2 origin = graph.Get2DGridBottomleftWorldPos();
			var cell = new Vector2Int(Mathf.FloorToInt((world.x - origin.x) / graph.nodeSize), Mathf.FloorToInt((world.z - origin.y) / graph.nodeSize));
			return InBounds(cell) ? cell : (Vector2Int?)null;
		}

		/// <summary>The zero point of the spoken coordinates: the town centre's cell (its middle,
		/// the same whether built or still a build site). Before there is one, where the settlers
		/// start: the middle of the land the game reveals at first, which does not move as the player
		/// scouts. The middle of the map if the game has no such place.</summary>
		public static Vector2Int Home() {
			var resources = Game.FfState.Manager?.resourceManager;
			var centres = resources?.townCentersRO;
			if (centres != null)
				foreach (var centre in centres)
					if (centre != null) {
						var cell = CellOf(centre.transform.position);
						if (cell != null) return cell.Value;
					}
			var sites = resources?.buildSiteByType;
			if (sites != null)
				foreach (var list in sites.Values)
					foreach (var site in list) {
						var prefab = site != null ? site.constructionData.prefabToConstruct : null;
						if (prefab == null || prefab.GetComponent<TownCenter>() == null) continue;
						var middle = site.rect.center;
						var cell = CellOf(new Vector3(middle.x, 0f, middle.y));
						if (cell != null) return cell.Value;
					}
			var start = Game.FfState.Manager?.villageStartingLocation;
			return (start != null ? CellOf(start.Value) : null) ?? new Vector2Int(Width / 2, Depth / 2);
		}

		/// <summary>A cell's coordinates as spoken: from home, x then y, west and south negative.</summary>
		public static string Coordinates(Vector2Int cell) {
			var home = Home();
			return Loc.T("map.cell.coordinates", new { x = Signed(cell.x - home.x), y = Signed(cell.y - home.y) });
		}

		/// <summary>A whole number as spoken, with the word for minus.</summary>
		public static string Signed(int n) => n < 0 ? Loc.T("map.number.minus", new { n = -n }) : n.ToString();
	}
}
