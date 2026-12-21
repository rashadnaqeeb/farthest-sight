using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// VisionNotIncluded's ruler: an unseen cross along the row and the column of a cell, to line
	/// things up by. Ctrl+B sets it at the cursor, or clears it when it is already set there;
	/// Ctrl+Shift+B clears it from anywhere. One at a time, for the settlement it was set in.
	///
	/// Moving near it clicks with the footstep: low within a cell of a line, high on a line, high
	/// twice where the lines cross (<see cref="MapTones.Ruler"/>). Ctrl+arrow stops
	/// on stepping onto a line, and at the crossing.
	/// </summary>
	internal static class Ruler {
		private static Vector2Int? _at;
		private static int _settlement;

		/// <summary>The ruler's cell, or null with none in this settlement.</summary>
		private static Vector2Int? At {
			get {
				var game = FarthestSight.Game.FfState.Manager;
				return game != null && game.GetInstanceID() == _settlement ? _at : null;
			}
		}

		internal static void RegisterInput() {
			SettlementMap.Keys.Register("map.ruler.set", "map.bind.ruler.set", Set).AddBinding(UnityEngine.InputSystem.Key.B, ctrl: true);
			SettlementMap.Keys.Register("map.ruler.clear", "map.bind.ruler.clear", Clear).AddBinding(UnityEngine.InputSystem.Key.B, ctrl: true, shift: true);
		}

		private static void Set() {
			if (!SettlementMap.Loaded) return;
			// Set where it already is: taken away.
			if (At == SettlementMap.Cursor.Position) {
				Clear();
				return;
			}
			_at = SettlementMap.Cursor.Position;
			_settlement = FarthestSight.Game.FfState.Manager.GetInstanceID();
			SettlementMap.Speak(Loc.T("map.ruler.set"));
		}

		private static void Clear() {
			if (!SettlementMap.Loaded) return;
			_at = null;
			SettlementMap.Speak(Loc.T("map.ruler.cleared"));
		}

		internal static void Reset() => _at = null;

		/// <summary>Whether a move from <paramref name="from"/> to <paramref name="to"/> steps onto
		/// a line of the ruler that <paramref name="from"/> was not on. A cell on the row still
		/// enters the column at the crossing, so a skip along a line stops there.</summary>
		internal static bool Enters(Vector2Int from, Vector2Int to) {
			var at = At;
			if (at == null) return false;
			return (to.y == at.Value.y && from.y != at.Value.y) || (to.x == at.Value.x && from.x != at.Value.x);
		}

		/// <summary>How the cursor's cell lies to the ruler: 0 none, 1 within a cell of a line,
		/// 2 on a line, 3 at the crossing.</summary>
		internal static int Zone(Vector2Int cell) {
			var at = At;
			if (at == null) return 0;
			bool row = cell.y == at.Value.y, column = cell.x == at.Value.x;
			if (row && column) return 3;
			if (row || column) return 2;
			return Mathf.Abs(cell.y - at.Value.y) <= 1 || Mathf.Abs(cell.x - at.Value.x) <= 1 ? 1 : 0;
		}
	}
}
