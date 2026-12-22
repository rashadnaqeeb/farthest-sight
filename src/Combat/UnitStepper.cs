using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Map;
using FarthestSight.UI.Controls;

namespace FarthestSight.Combat {
	/// <summary>
	/// Comma and period step through the villagers and soldiers in the big cursor's square, by
	/// name, and Space puts the one landed on in or out of the selection, as Shift and Ctrl with a
	/// click do in the game (<c>Input_Default.OnLMBReleased</c>). Space does that only while
	/// stepping: right after a step or a toggle. Any other map key ends the stepping, and Space is
	/// pause again.
	///
	/// The list is read again at each press, so units walking in and out are followed; the one
	/// landed on is held by its id.
	/// </summary>
	internal static class UnitStepper {
		private static int _current;      // the instance id of the villager landed on; 0 for none
		private static int _press = -1;   // the map key count at the last step or toggle

		internal static void Step(int by) {
			if (!SettlementMap.Loaded) return;
			var units = Units.VillagersInBox();
			if (units.Count == 0) {
				_current = 0;
				Tts.Speak(Loc.T("combat.step.none"), interrupt: true);
				return;
			}
			int at = units.FindIndex(v => v.GetInstanceID() == _current);
			at = at < 0 ? (by > 0 ? 0 : units.Count - 1) : (at + by + units.Count) % units.Count;
			var villager = units[at];
			_current = villager.GetInstanceID();
			_press = SettlementMap.Keys.PressCount;
			Tts.Speak(Spoken.Join(GameNames.OfVillager(villager), Units.IsSelected(villager) ? Loc.T("map.cell.selected") : null,
				Loc.T("combat.step.position", new { index = at + 1, count = units.Count })), interrupt: true);
		}

		/// <summary>Space: true when it toggled a unit and is spent.</summary>
		internal static bool TakeSpace() {
			// Space itself is counted before its handler runs: it follows the step directly when the
			// count has gone up by one.
			if (_current == 0 || SettlementMap.Keys.PressCount != _press + 1) return false;
			_press = SettlementMap.Keys.PressCount;
			Toggle();
			return true;
		}

		private static void Toggle() {
			var input = Units.Input;
			Villager villager = null;
			foreach (var v in Units.VillagersInBox())
				if (v.GetInstanceID() == _current) { villager = v; break; }
			if (input == null || villager == null) {
				Tts.Speak(Loc.T("combat.step.gone"), interrupt: true);
				return;
			}
			if (Units.IsSelected(villager)) {
				input.DeselectSelectable(villager);
				Tts.Speak(Loc.T("combat.step.deselected", new { name = villager.villagerName, count = Units.Count }), interrupt: true);
				return;
			}
			if (!villager.canBeSelected) {
				Tts.Speak(Loc.T("combat.step.cannot", new { name = villager.villagerName }), interrupt: true);
				return;
			}
			input.SelectSelectable(villager);
			Tts.Speak(Loc.T("combat.step.selected", new { name = villager.villagerName, count = Units.Count }), interrupt: true);
		}

		internal static void Reset() {
			_current = 0;
			_press = -1;
		}
	}
}
