using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Map;
using FarthestSight.Map.Scanner;
using UnityEngine;

namespace FarthestSight.Combat {
	/// <summary>
	/// The game's nine control groups, on Ctrl+Alt with 1 to 9 (the game's own keys are the digits,
	/// which are the mod's speeds). Ctrl+Alt+digit selects the group; pressed again straight after,
	/// it moves the cursor to the group's middle, where the game's double press moves the camera
	/// (Backspace comes back, as from any jump). Ctrl+Alt+Shift+digit makes the group the selection.
	/// </summary>
	internal static class ControlGroups {
		internal const int Count = 9;

		private static int _group = -1;  // the group last selected
		private static int _press = -1;  // the map key count when it was

		internal static void Select(int group) {
			if (!SettlementMap.Loaded) return;
			var controls = Units.Controls;
			if (controls == null || Units.Input == null || group < 0 || group >= controls.controlGroups.Count) return;
			var members = Members(controls, group);
			if (members.Count == 0) {
				Tts.Speak(Loc.T("combat.group.empty", new { number = group + 1 }), interrupt: true);
				return;
			}
			// Straight after selecting it: to the group, as the game's second press does with the camera.
			if (_group == group && SettlementMap.Keys.PressCount == _press + 1) {
				_press = SettlementMap.Keys.PressCount;
				Jump(members);
				return;
			}
			_group = group;
			_press = SettlementMap.Keys.PressCount;
			// What the game's ControlGroupSignal does, less its double press: pressed again within
			// a second and a half, it moves the camera instead of selecting, whatever came between.
			var input = Units.Input;
			input.DeselectAllSelectedObjects();
			controls.ClearSelectedMilitaryCompanies();
			foreach (var member in members) input.SelectSelectable(member);
			// With the stance they hold: the game shows it only as a lit button.
			Tts.Speak(UI.Controls.Spoken.Join(
				Loc.T("combat.group.selected", new { number = group + 1, units = Units.Describe(Units.Selected()) ?? Loc.T("combat.selection.none") }),
				Stances.Prominent()), interrupt: true);
		}

		/// <summary>Make the group the selection.</summary>
		internal static void Set(int group) {
			if (!SettlementMap.Loaded) return;
			var controls = Units.Controls;
			if (controls == null || group < 0 || group >= controls.controlGroups.Count) return;
			var units = Units.Selected();
			if (units.Count == 0) {
				Tts.Speak(Loc.T("combat.selection.none"), interrupt: true);
				return;
			}
			// The game's list, written here rather than through its SetControlGroup, which puts the
			// whole selection in once for each soldier in it (100 entries for 10 soldiers on the rig)
			// and refuses a selection with no soldier. The game's own selecting reads the same list.
			var list = controls.controlGroups[group].members;
			list.Clear();
			list.AddRange(units);
			_group = -1;
			Tts.Speak(Loc.T("combat.group.set", new { number = group + 1, units = Units.Describe(units) }), interrupt: true);
		}

		// The group's members still in the game, each once.
		private static List<ISelectable> Members(SoldierControls controls, int group) {
			var list = new List<ISelectable>();
			foreach (var member in controls.controlGroups[group].members)
				if (!member.IsNull() && member.gameObject != null && !list.Contains(member)) list.Add(member);
			return list;
		}

		private static void Jump(List<ISelectable> members) {
			Vector3 sum = Vector3.zero;
			foreach (var member in members) sum += member.gameObject.transform.position;
			var cell = MapGrid.CellOf(sum / members.Count);
			if (cell == null) return;
			MapScanner.Instance.JumpCursor(new ScanPos(cell.Value.x, cell.Value.y));
		}

		internal static void Reset() {
			_group = -1;
			_press = -1;
		}
	}
}
