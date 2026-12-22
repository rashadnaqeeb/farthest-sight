using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Map;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Combat {
	/// <summary>
	/// The game's one selection of units (<c>inputManager.selectedObjs</c>): villagers, soldiers
	/// among them. Every order goes to it. Read live each time; nothing is kept.
	///
	/// Picking units is the game's box drag, which needs a real mouse. The mod's box is the big
	/// cursor's square, and its units are put in through the same calls the drag ends with
	/// (<c>InputManager.SelectSelectable</c>, as <c>Input_SelectUnits.SelectObjsInRect</c> does), under
	/// the drag's own rule.
	/// </summary>
	internal static class Units {
		internal static InputManager Input => FfState.Manager?.inputManager;

		internal static SoldierControls Controls => FfState.Manager?.combatManager?.soldierControls;

		/// <summary>The units selected now.</summary>
		internal static List<ISelectable> Selected() {
			var list = new List<ISelectable>();
			var chosen = Input?.selectedObjs;
			if (chosen == null) return list;
			foreach (var unit in chosen)
				if (!unit.IsNull() && unit.gameObject != null) list.Add(unit);
			return list;
		}

		/// <summary>How many units are selected. Asked every frame (Escape's owner): no list made.</summary>
		internal static int Count {
			get {
				var chosen = Input?.selectedObjs;
				if (chosen == null) return 0;
				int n = 0;
				foreach (var unit in chosen)
					if (!unit.IsNull() && unit.gameObject != null) n++;
				return n;
			}
		}

		internal static bool IsSelected(ISelectable unit) {
			var chosen = Input?.selectedObjs;
			return chosen != null && !unit.IsNull() && chosen.Contains(unit);
		}

		internal static bool IsSoldier(ISelectable unit) => unit is Villager v && v.GetOccupation() == VillagerOccupation.Occupation.Soldier;

		/// <summary>The big cursor's square on the ground (one cell at its smallest).</summary>
		internal static Rect Box() {
			var middle = SettlementMap.Cursor.Position;
			int radius = SettlementMap.Cursor.Radius;
			var low = MapGrid.Rect(middle - new Vector2Int(radius, radius));
			var high = MapGrid.Rect(middle + new Vector2Int(radius, radius));
			return Rect.MinMaxRect(low.xMin, low.yMin, high.xMax, high.yMax);
		}

		private static bool In(Rect box, Component thing) {
			var at = thing.transform.position;
			return box.Contains(new Vector2(at.x, at.z));
		}

		/// <summary>The villagers standing in the box, by name.</summary>
		internal static List<Villager> VillagersInBox() {
			var list = new List<Villager>();
			var all = FfState.Manager?.resourceManager?.villagersRO;
			if (all == null) return list;
			var box = Box();
			foreach (var villager in all)
				if (villager != null && In(box, villager)) list.Add(villager);
			// By name, then by id: units walk about, and an order by distance would shift under the keys.
			list.Sort((a, b) => {
				int byName = string.CompareOrdinal(a.villagerName, b.villagerName);
				return byName != 0 ? byName : a.GetInstanceID().CompareTo(b.GetInstanceID());
			});
			return list;
		}

		/// <summary>Select the box's units in place of the selection. The game's rule for a dragged
		/// box: soldiers only, if there are any in it, else every villager; with
		/// <paramref name="everyone"/> (the drag with Shift held), all of them.</summary>
		internal static void SelectBox(bool everyone) {
			var input = Input;
			var all = FfState.Manager?.resourceManager?.allSelectablesRO;
			if (input == null || all == null) return;
			var box = Box();
			var inside = new List<ISelectable>();
			bool soldiers = false;
			foreach (var unit in all) {
				if (unit.IsNull() || unit.gameObject == null || !unit.canBeSelected || !In(box, unit.gameObject.transform)) continue;
				inside.Add(unit);
				soldiers |= IsSoldier(unit);
			}
			input.DeselectAllSelectedObjects();
			Controls?.ClearSelectedMilitaryCompanies();
			foreach (var unit in inside)
				if (everyone || !soldiers || IsSoldier(unit)) input.SelectSelectable(unit);
			SaySelection();
		}

		/// <summary>Empty the selection, as a click on open ground does.</summary>
		internal static void Clear() {
			Input?.DeselectAllSelectedObjects();
			Controls?.ClearSelectedMilitaryCompanies();
			Tts.Speak(Loc.T("combat.selection.cleared"), interrupt: true);
		}

		/// <summary>Say what is selected, by kind.</summary>
		internal static void SaySelection() => Tts.Speak(Describe(Selected()) ?? Loc.T("combat.selection.none"), interrupt: true);

		/// <summary>Units by kind, in the game's words: "3 Light Infantry, 2 Archers, 1 guard, 4 villagers".
		/// Null for none.</summary>
		internal static string Describe(IEnumerable<ISelectable> units) {
			var order = new List<string>();
			var counts = new Dictionary<string, int>();
			var types = new Dictionary<string, SoldierTypeData>();
			int villagers = 0, guards = 0;
			foreach (var unit in units) {
				var type = SoldierType(unit);
				if (type == null) {
					// A tower's guards fight; the rest are counted as villagers.
					if (unit is Villager v && v.GetOccupation() == VillagerOccupation.Occupation.Guard) guards++;
					else villagers++;
					continue;
				}
				string key = type.typeNameTag ?? type.name;
				if (!counts.ContainsKey(key)) {
					counts[key] = 0;
					order.Add(key);
					types[key] = type;
				}
				counts[key]++;
			}
			var parts = new List<string>();
			foreach (var key in order) parts.Add(Loc.T("map.big.count", new { count = counts[key], name = TypeName(types[key], counts[key]) }));
			if (guards > 0) parts.Add(Localization.Plurals.Text("combat.selection.guards", guards, new { count = guards }));
			if (villagers > 0) parts.Add(Localization.Plurals.Text("map.big.villagers", villagers, new { count = villagers }));
			return parts.Count == 0 ? null : Spoken.Join(parts);
		}

		internal static SoldierTypeData SoldierType(ISelectable unit) =>
			unit is Villager v && v.occupation is VillagerOccupationSoldier soldier ? soldier.soldierTypeData : null;

		/// <summary>A kind of soldier by the game's name, plural for more than one where the game has
		/// a plural.</summary>
		internal static string TypeName(SoldierTypeData type, int count) {
			if (type == null) return null;
			string plural = count != 1 ? GameText.Get(type.typeNamePluralTag) : null;
			return TextUtil.StripRichText(plural ?? GameText.Get(type.typeNameTag)) ?? type.name;
		}

		/// <summary>The cell a unit stands on, or null.</summary>
		internal static Vector2Int? CellOf(ISelectable unit) => unit.IsNull() || unit.gameObject == null ? null : MapGrid.CellOf(unit.gameObject.transform.position);
	}
}
