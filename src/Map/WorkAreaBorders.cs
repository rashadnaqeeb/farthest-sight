using System.Collections.Generic;
using FarthestSight.Game;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// Work areas announced as borders, the way the Civilization V mod announces territory: when
	/// the cursor steps into a work area it was not in, the readout begins with that building's
	/// area, once; stepping out of the last one says so, once. Moving about inside says nothing.
	///
	/// A work area is a circle of the game's (<c>WorkArea</c>) round a hunter, forager,
	/// woodcutter, fisher, arborist, market or rat catcher; the game lists them all. Only which
	/// areas held the cursor's last cell is kept, as instance ids.
	/// </summary>
	internal sealed class WorkAreaBorders {
		private HashSet<int> _inside = new HashSet<int>();
		private string _lastName;
		private string _pending;

		/// <summary>The cursor has moved to <paramref name="cell"/>: work out what crossing a
		/// border there says, for the next readout.</summary>
		public void Moved(Vector2Int cell) {
			_pending = null;
			var now = new HashSet<int>();
			var entered = new List<string>();
			string anyName = null;
			var areas = FfState.Manager?.resourceManager?.workAreasRO;
			if (areas != null) {
				var at = MapGrid.Center(cell);
				var moving = WorkAreaMode.Moving; // follows the cursor: no border to cross
				foreach (var area in areas) {
					if (area == null || area == moving || area.building == null || !Covers(area, at)) continue;
					int id = area.GetInstanceID();
					if (!now.Add(id)) continue;
					string name = GameNames.Of(area.building) ?? area.building.displayName;
					anyName = name;
					if (!_inside.Contains(id) && !string.IsNullOrEmpty(name) && !entered.Contains(name)) entered.Add(name);
				}
			}
			if (entered.Count > 0) {
				var said = new List<string>(entered.Count);
				foreach (var name in entered) said.Add(Loc.T("map.workarea.entered", new { name }));
				_pending = string.Join(", ", said);
			} else if (now.Count == 0 && _inside.Count > 0 && !string.IsNullOrEmpty(_lastName)) {
				_pending = Loc.T("map.workarea.left", new { name = _lastName });
			}
			_inside = now;
			if (anyName != null) _lastName = anyName;
		}

		/// <summary>What the last move's border crossing says, once; null for none.</summary>
		public string Take() {
			string text = _pending;
			_pending = null;
			return text;
		}

		// The circle as the game draws it on the ground: flat distance from its middle.
		private static bool Covers(WorkArea area, Vector3 at) {
			var middle = area.GetCenter();
			float dx = at.x - middle.x, dz = at.z - middle.z;
			float r = area.GetRadius();
			return dx * dx + dz * dz <= r * r;
		}
	}
}
