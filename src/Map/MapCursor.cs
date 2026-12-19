using System;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The settlement's cursor: one cell, moved by the arrows and by the tools (scanner,
	/// bookmarks). Every move reads the cell aloud, plays its footstep and brings the camera along.
	///
	/// The position is the mod's own state and belongs to one loaded settlement: a new settlement
	/// starts with the cursor at home (the town centre, else the middle of the map). Everything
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

		/// <summary>The cursor's cell as spoken on a move, led once by a work area's border just
		/// crossed.</summary>
		public string Describe() => SettlementMap.Loaded ? Spoken.Join(_borders.Take(), CellReadout.Describe(Position)) : null;

		/// <summary>Speak the cursor's cell.</summary>
		public void Announce() => Say(Describe);

		/// <summary>Move one cell (an arrow key). At the edge of the map the cursor stays and says so.</summary>
		public void Step(Vector2Int delta) {
			if (!SettlementMap.Loaded) return;
			var target = Position + delta;
			if (!MapGrid.InBounds(target)) {
				Footsteps.Edge();
				Speak(Loc.T("map.cursor.edge"));
				return;
			}
			Place(target);
			Announce();
		}

		/// <summary>Move in a direction to the first cell of another kind (Ctrl+arrow): forest to
		/// open ground, ground to water, a building starting or ending. Villagers and animals are
		/// left out. With no change before the edge of the map, the cursor stays.</summary>
		public void Skip(Vector2Int delta) {
			if (!SettlementMap.Loaded) return;
			string here = CellReadout.Kind(Cell.At(Position));
			var probe = Position;
			int count = 0;
			while (true) {
				probe += delta;
				count++;
				if (!MapGrid.InBounds(probe)) {
					Footsteps.Edge();
					Speak(Loc.T("map.cursor.skip.none"));
					return;
				}
				if (CellReadout.Kind(Cell.At(probe)) != here) break;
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
			Footsteps.Step(Cell.At(position));
			MapCamera.GoTo(position);
			if (!moved) return;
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
