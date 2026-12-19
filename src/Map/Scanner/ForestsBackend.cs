using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarthestSight.Map.Scanner {
	/// <summary>
	/// Trees, grouped into stands. The game keeps its trees in a grid (one tree at most per cell),
	/// with no object for a tree until it is cut, so the scanner groups them itself:
	///
	/// - Trees within <see cref="Link"/> cells of each other (a gap of one empty cell bridged) are
	///   one stand: a forest with a clearing or a path through it is still one forest.
	/// - A stand of fewer than <see cref="Small"/> trees joins the nearest larger stand within
	///   <see cref="Merge"/> cells: a few trees at a forest's edge belong to it.
	/// - Any other small stand is listed on its own. Every explored tree is in some entry.
	///
	/// Each stand is one instance of the item "Trees", named by its size, and is found at its tree
	/// nearest the cursor. Trees under fog are left out. The grid is read fresh on every scan.
	/// </summary>
	internal sealed class ForestsBackend: IScanBackend {
		public const int Link = 2;
		public const int Small = 10;
		public const int Merge = 6;

		private sealed class Stand {
			public List<Vector2Int> Trees = new List<Vector2Int>();
			public int Id;
		}

		public string Name => "forests";

		public IEnumerable<ScanEntry> Scan() {
			var stands = Stands();
			string item = Loc.T("scanner.resources.trees");
			foreach (var stand in stands) {
				var trees = stand.Trees;
				var first = trees[0];
				yield return new ScanEntry {
					Position = new ScanPos(first.x, first.y),
					Backend = this,
					Data = trees,
					Category = SettlementScan.Resources,
					Subcategory = SettlementScan.Forests,
					ItemName = item,
					Key = "forest:" + first.x + "," + first.y,
					NearestTo = from => Nearest(trees, from),
				};
			}
		}

		public bool Validate(ScanEntry entry, ScanPos? cursor) {
			if (!(entry.Data is List<Vector2Int> trees) || trees.Count == 0) return false;
			// Still a stand if any of its trees stands; the entry moves to the nearest that does.
			var grid = Trees();
			if (grid == null) return false;
			ScanPos from = cursor ?? entry.Position;
			bool any = false;
			int best = int.MaxValue;
			foreach (var tree in trees) {
				if (!grid(tree)) continue;
				any = true;
				int d = Math.Max(Math.Abs(tree.x - from.X), Math.Abs(tree.y - from.Y));
				if (d < best) {
					best = d;
					entry.Position = new ScanPos(tree.x, tree.y);
				}
			}
			return any;
		}

		public string FormatName(ScanEntry entry) {
			int count = entry.Data is List<Vector2Int> trees ? trees.Count : 0;
			return Localization.Plurals.Text("scanner.resources.trees.count", count, new { count });
		}

		private static ScanPos Nearest(List<Vector2Int> trees, ScanPos from) {
			int best = int.MaxValue;
			var at = trees[0];
			foreach (var tree in trees) {
				int d = Math.Max(Math.Abs(tree.x - from.X), Math.Abs(tree.y - from.Y));
				if (d < best) { best = d; at = tree; }
			}
			return new ScanPos(at.x, at.y);
		}

		// Whether a cell has an explored tree, or null with no settlement.
		private static Func<Vector2Int, bool> Trees() {
			var data = (Game.FfState.Manager?.terrainManager as Terrain2Manager)?.terrain?.Data;
			var graph = MapGrid.Graph;
			if (data == null || graph == null) return null;
			var grid = data.TreeGrid;
			int size = data.TreeGridSize;
			float step = data.WorldSize / size;
			Vector2 origin = graph.Get2DGridBottomleftWorldPos();
			float node = graph.nodeSize;
			var fog = Game.FfState.Manager.fowSystem;
			bool all = fog == null || fog.revealCompletely;
			return cell => {
				float x = origin.x + (cell.x + 0.5f) * node, z = origin.y + (cell.y + 0.5f) * node;
				int tx = Mathf.FloorToInt(x / step), tz = Mathf.FloorToInt(z / step);
				if (tx < 0 || tz < 0 || tx >= size || tz >= size) return false;
				var tree = grid[tx, tz];
				if (tree.prototype == null || tree.prototype.prefab == null) return false;
				return all || fog.IsExplored(new Vector3(x, 0f, z));
			};
		}

		// The stands of the whole map.
		private static List<Stand> Stands() {
			var result = new List<Stand>();
			var has = Trees();
			if (has == null) return result;
			int width = MapGrid.Width, depth = MapGrid.Depth;
			var tree = new bool[width, depth];
			for (int x = 0; x < width; x++)
				for (int y = 0; y < depth; y++)
					tree[x, y] = has(new Vector2Int(x, y));

			// Stands by flood fill, linking trees up to Link cells apart.
			var owner = new int[width, depth];
			var stands = new List<Stand>();
			var queue = new Queue<Vector2Int>();
			for (int x = 0; x < width; x++)
				for (int y = 0; y < depth; y++) {
					if (!tree[x, y] || owner[x, y] != 0) continue;
					var stand = new Stand { Id = stands.Count + 1 };
					stands.Add(stand);
					owner[x, y] = stand.Id;
					queue.Enqueue(new Vector2Int(x, y));
					while (queue.Count > 0) {
						var at = queue.Dequeue();
						stand.Trees.Add(at);
						for (int dx = -Link; dx <= Link; dx++)
							for (int dy = -Link; dy <= Link; dy++) {
								int nx = at.x + dx, ny = at.y + dy;
								if (nx < 0 || ny < 0 || nx >= width || ny >= depth) continue;
								if (!tree[nx, ny] || owner[nx, ny] != 0) continue;
								owner[nx, ny] = stand.Id;
								queue.Enqueue(new Vector2Int(nx, ny));
							}
					}
				}

			// Small stands join the nearest large one close by.
			foreach (var stand in stands) {
				if (stand.Trees.Count >= Small) continue;
				Stand into = null;
				int best = int.MaxValue;
				foreach (var at in stand.Trees)
					for (int dx = -Merge; dx <= Merge; dx++)
						for (int dy = -Merge; dy <= Merge; dy++) {
							int nx = at.x + dx, ny = at.y + dy;
							if (nx < 0 || ny < 0 || nx >= width || ny >= depth) continue;
							int id = owner[nx, ny];
							if (id == 0 || id == stand.Id) continue;
							var other = stands[id - 1];
							if (other.Trees.Count < Small) continue;
							int d = Math.Max(Math.Abs(dx), Math.Abs(dy));
							if (d < best) { best = d; into = other; }
						}
				if (into != null) {
					into.Trees.AddRange(stand.Trees);
					stand.Trees.Clear();
				}
			}

			foreach (var stand in stands)
				if (stand.Trees.Count > 0) result.Add(stand);
			return result;
		}
	}
}
