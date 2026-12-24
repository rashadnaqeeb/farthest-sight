using System;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The settlement's cursor: one cell, moved by the arrows and by the tools (scanner,
	/// bookmarks). Every move reads the cell aloud, plays its footstep and brings the camera along.
	///
	/// The position is the mod's own state and belongs to one loaded settlement: a new settlement
	/// starts with the cursor at home (the town centre, else where the settlers start). Everything
	/// else is read from the game at the moment of use.
	///
	/// Up is north (+y), right is east (+x), whatever way the camera faces: the grid is the
	/// frame of reference, and the camera is turned to face north when a settlement opens.
	/// </summary>
	public sealed class MapCursor {
		private readonly MapModes _modes;
		private Vector2Int _position;
		private int _settlement; // the instance id of the GameManager the position belongs to
		private readonly WorkAreaBorders _borders = new WorkAreaBorders();
		private int _size; // the big cursor's step in BigCursor.Radii; 0 is one cell

		/// <summary>Raised after the cursor has moved to another cell, by any means, before the
		/// cell is read aloud. For modes and tools that follow the cursor (a placement ghost).
		/// Listeners are dropped when the module reloads; subscribe at load.</summary>
		public event Action<Vector2Int> Moved;

		internal MapCursor(MapModes modes) {
			_modes = modes;
		}

		/// <summary>The cursor's cell.</summary>
		public Vector2Int Position {
			get { if (SettlementMap.Loaded) Ensure(); return _position; }
		}

		/// <summary>The live cell under the cursor, or null with no settlement.</summary>
		public Cell Cell => SettlementMap.Loaded ? Cell.At(Position) : null;

		// A cursor carried over from another settlement, or never placed, starts at home.
		private void Ensure() {
			var game = Game.FfState.Manager;
			int settlement = game != null ? game.GetInstanceID() : 0;
			if (settlement == _settlement && MapGrid.InBounds(_position)) return;
			_settlement = settlement;
			_position = MapGrid.Home();
		}

		/// <summary>Forget the position: the next use starts at home.</summary>
		internal void Forget() => _settlement = 0;

		/// <summary>How far the big cursor reaches from the cursor's cell, in cells; 0 for one
		/// cell. Placing a building or a road, or moving a work area, uses one cell whatever the
		/// size; the box tools take the square with Enter.</summary>
		public int Radius {
			get {
				if (_size == 0) return 0;
				var mode = _modes?.Current;
				return mode == null || mode is BoxMode ? BigCursor.Radii[_size] : 0;
			}
		}

		/// <summary>Make the big cursor a size larger (+1) or smaller (-1), and say its size. At
		/// the largest or smallest nothing happens.</summary>
		public void Resize(int change) {
			int size = Mathf.Clamp(_size + change, 0, BigCursor.Radii.Length - 1);
			if (size == _size) {
				Audio.InterfaceSounds.LimitReached();
				return;
			}
			if (size > _size) Audio.InterfaceSounds.Increase();
			else Audio.InterfaceSounds.Decrease();
			_size = size;
			int across = BigCursor.Radii[_size] * 2 + 1;
			Speak(Loc.T("map.place.size", new { width = across, depth = across }));
		}

		/// <summary>The cursor's cell as spoken on a move, led once by a work area's border just
		/// crossed; with the big cursor, the overlays that are on and the summary of its square.</summary>
		public string Describe() {
			if (!SettlementMap.Loaded) return null;
			int radius = Radius;
			if (radius == 0) return Spoken.Join(_borders.Take(), CellReadout.Describe(Position));
			return Spoken.Join(_borders.Take(), (_modes?.Current as BoxMode)?.Facts(), Overlays.Square(Position, radius), BigCursor.Summary(Position, radius),
				MapSettings.Coordinates ? MapGrid.Coordinates(Position) : null);
		}

		/// <summary>Speak the cursor's cell.</summary>
		public void Announce() => Say(Describe);

		/// <summary>Move one cell (an arrow key). At the edge of the map the cursor stays and says so.</summary>
		public void Step(Vector2Int delta) {
			if (!SettlementMap.Loaded) return;
			// The big cursor steps a whole square, and stops with its square at the edge.
			int radius = Radius;
			var from = Position;
			var target = from + delta * (radius * 2 + 1);
			if (radius > 0) {
				target.x = Mathf.Clamp(target.x, Mathf.Min(radius, from.x), Mathf.Max(MapGrid.Width - 1 - radius, from.x));
				target.y = Mathf.Clamp(target.y, Mathf.Min(radius, from.y), Mathf.Max(MapGrid.Depth - 1 - radius, from.y));
			}
			if (!MapGrid.InBounds(target) || target == from) {
				Footsteps.Edge();
				Speak(Loc.T("map.cursor.edge"));
				return;
			}
			Place(target);
			MapTones.Step(Cell.At(from), Cell.At(target));
			Announce();
		}

		// How many cells ahead a skip reads with one scope.
		private const int SkipStretch = 16;

		/// <summary>Move in a direction to the first cell of another kind (Ctrl+arrow): forest to
		/// open ground, ground to water, a building starting or ending. Villagers and animals are
		/// left out. With no change before the edge of the map, the cursor stays.</summary>
		public void Skip(Vector2Int delta) {
			if (!SettlementMap.Loaded) return;
			string here = CellReadout.Kind(Cell.At(Position));
			var probe = Position;
			int count = 0;
			CellScope scope = null;
			while (true) {
				probe += delta;
				// The cells ahead are read a stretch at a time, each stretch with one scope.
				if (count % SkipStretch == 0) scope = CellScope.Along(probe, delta, SkipStretch);
				count++;
				if (!MapGrid.InBounds(probe)) {
					Footsteps.Edge();
					Speak(Loc.T("map.cursor.skip.none"));
					return;
				}
				if (CellReadout.Kind(Cell.At(probe, scope)) != here || Ruler.Enters(probe - delta, probe)) break;
			}
			Place(probe);
			Say(() => Localization.Plurals.Text("map.cursor.skip.cells", count, new { count, cell = Describe() }));
		}

		/// <summary>Put the cursor on a cell (a tool: the scanner, a bookmark). The camera
		/// follows. With <paramref name="announce"/> the cell is read as on any move; without,
		/// the caller speaks. False when the cell is outside the map.</summary>
		public bool JumpTo(Vector2Int position, bool announce = true) {
			if (!SettlementMap.Loaded || !MapGrid.InBounds(position)) return false;
			Place(position);
			if (announce) Announce();
			return true;
		}

		private void Place(Vector2Int position) {
			Ensure();
			bool moved = position != _position;
			_position = position;
			var cell = Cell.At(position);
			Footsteps.Step(cell);
			MapTones.Land(cell);
			MapCamera.GoTo(position);
			if (!moved) return;
			MapTones.Ruler(Ruler.Zone(position));
			_borders.Moved(position);
			var listeners = Moved;
			if (listeners == null) return;
			foreach (Action<Vector2Int> listener in listeners.GetInvocationList()) {
				try {
					listener(position);
				} catch (Exception e) {
					Main.Log?.Error("[map] cursor listener threw: " + e);
				}
			}
		}

		private static void Speak(string text) => Tts.Speak(text, interrupt: true);

		// What a move says, which the active mode may take to say itself, later.
		private void Say(Func<string> speech) {
			if (_modes != null && _modes.OfferSpeech(speech)) return;
			Speak(speech());
		}

		internal void ClearListeners() => Moved = null;
	}
}
