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
			var map = TreeMap.Read();
			if (map == null) return false;
			ScanPos from = cursor ?? entry.Position;
			bool any = false;
			int best = int.MaxValue;
			foreach (var tree in trees) {
				if (!map.Has(tree.x, tree.y)) continue;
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

		// The game's tree grid read by map cell: whether a cell has an explored tree. The grid's
		// entries are large structs, so only the one field is read, in place.
		private sealed class TreeMap {
			private LibTerrain2.Terrain2Tree[] _trees;
			private int _across, _size;
			private float _step, _node;
			private Vector2 _origin;
			private FOWSystem _fog;
			private bool _all;
			// The last kind of tree looked at and whether it is one: neighbours are mostly alike.
			private LibTerrain2.Terrain2TreeProto _last;
			private bool _lastIs;

			/// <summary>The map of the loaded settlement, or null without one.</summary>
			public static TreeMap Read() {
				var data = (Game.FfState.Manager?.terrainManager as Terrain2Manager)?.terrain?.Data;
				var graph = MapGrid.Graph;
				var grid = data?.TreeGrid;
				if (grid?.Objects == null || graph == null) return null;
				var fog = Game.FfState.Manager.fowSystem;
				return new TreeMap {
					_trees = grid.Objects,
					_across = grid.GetWidth(),
					_size = data.TreeGridSize,
					_step = data.WorldSize / data.TreeGridSize,
					_origin = graph.Get2DGridBottomleftWorldPos(),
					_node = graph.nodeSize,
					_fog = fog,
					_all = fog == null || fog.revealCompletely,
				};
			}

			public bool Has(int cellX, int cellY) {
				float x = _origin.x + (cellX + 0.5f) * _node, z = _origin.y + (cellY + 0.5f) * _node;
				int tx = Mathf.FloorToInt(x / _step), tz = Mathf.FloorToInt(z / _step);
				if (tx < 0 || tz < 0 || tx >= _size || tz >= _size) return false;
				int index = tx + _across * tz;
				if (index >= _trees.Length) return false;
				var kind = _trees[index].prototype;
				if (!ReferenceEquals(kind, _last)) {
					_last = kind;
					_lastIs = kind != null && kind.prefab != null;
				}
				if (!_lastIs) return false;
				return _all || _fog.IsExplored(new Vector3(x, 0f, z));
			}
		}

		// Working room for one scan, kept between scans only to spare the garbage: every scan
		// fills it afresh. A cell is at x * depth + y.
		private static bool[] _tree;
		private static int[] _owner, _queue;

		// The stands of the whole map.
		private static List<Stand> Stands() {
			var result = new List<Stand>();
			var map = TreeMap.Read();
			if (map == null) return result;
			int width = MapGrid.Width, depth = MapGrid.Depth, cells = width * depth;
			if (_tree == null || _tree.Length != cells) {
				_tree = new bool[cells];
				_owner = new int[cells];
				_queue = new int[cells];
			}
			bool[] tree = _tree;
			int[] owner = _owner, queue = _queue;
			Array.Clear(owner, 0, cells);
			for (int x = 0; x < width; x++)
				for (int y = 0; y < depth; y++)
					tree[x * depth + y] = map.Has(x, y);

			// Stands by flood fill, linking trees up to Link cells apart.
			var stands = new List<Stand>();
			for (int start = 0; start < cells; start++) {
				if (!tree[start] || owner[start] != 0) continue;
				var stand = new Stand { Id = stands.Count + 1 };
				stands.Add(stand);
				owner[start] = stand.Id;
				int head = 0, tail = 0;
				queue[tail++] = start;
				while (head < tail) {
					int at = queue[head++];
					int ax = at / depth, ay = at % depth;
					stand.Trees.Add(new Vector2Int(ax, ay));
					for (int dx = -Link; dx <= Link; dx++) {
						int nx = ax + dx;
						if (nx < 0 || nx >= width) continue;
						for (int dy = -Link; dy <= Link; dy++) {
							int ny = ay + dy;
							if (ny < 0 || ny >= depth) continue;
							int next = nx * depth + ny;
							if (!tree[next] || owner[next] != 0) continue;
							owner[next] = stand.Id;
							queue[tail++] = next;
						}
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
							int id = owner[nx * depth + ny];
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
