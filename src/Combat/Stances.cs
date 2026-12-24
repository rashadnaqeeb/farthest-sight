using FarthestSight.Game;
using FarthestSight.Map;

namespace FarthestSight.Combat {
	/// <summary>
	/// Stances and retreat, chosen then given. Semicolon and apostrophe step back and forth through
	/// the game's three stances and its retreat to the barracks, each said as it comes; backslash
	/// gives the chosen one to the selected soldiers.
	///
	/// A stance goes through the game's own signal, the one its stance keys push. Retreat is the
	/// bottom bar's button, which the game shows only while soldiers are selected.
	///
	/// The choice is the mod's own, and lasts until another settlement; the first step starts from
	/// the stance most of the selected soldiers have (the one the game's bar marks).
	/// </summary>
	internal static class Stances {
		private const int Retreat = 3;

		private static readonly string[] Terms = { "SoldierStance_Offensive", "SoldierStance_Defensive", "SoldierStance_Hold", "SoldierStance_Retreat" };
		private static readonly SoldierStance[] Kinds = { SoldierStance.Offensive, SoldierStance.Defensive, SoldierStance.Hold };

		private static int _chosen = -1;

		internal static void Step(int by) {
			if (!SettlementMap.Loaded) return;
			if (_chosen < 0) _chosen = Current();
			_chosen = (_chosen + by + Terms.Length) % Terms.Length;
			Tts.Speak(Name(_chosen), interrupt: true);
		}

		internal static void Give() {
			if (!SettlementMap.Loaded) return;
			var controls = Units.Controls;
			var machine = FfState.Manager?.inputManager?.inputStateMachine;
			if (controls == null || machine == null) return;
			if (_chosen < 0) _chosen = Current();
			int soldiers = controls.GetSelectedSoldierCount();
			if (soldiers == 0) {
				Audio.InterfaceSounds.ActionRefused();
				Tts.Speak(Loc.T("combat.stance.no_soldiers"), interrupt: true);
				return;
			}
			if (_chosen == Retreat) {
				GiveRetreat(controls);
				return;
			}
			machine.PushGlobalSignal(new SetSelectedSoldierStanceSignal(Kinds[_chosen]));
			Tts.Speak(Loc.T("combat.stance.given", new { stance = Name(_chosen), count = soldiers }), interrupt: true);
		}

		// Only soldiers with a barracks to go to can retreat; the game skips the rest without a word.
		private static void GiveRetreat(SoldierControls controls) {
			int able = 0;
			foreach (var soldier in controls.selectedSoldiers)
				if (soldier != null && soldier.militaryCompany != null && soldier.militaryCompany.garrisonBuilding != null) able++;
			var button = Hud.BottomBars.Right?.retreatButton;
			if (able == 0 || button == null || !UI.Controls.Press.Left(button)) {
				Audio.InterfaceSounds.ActionRefused();
				Tts.Speak(Loc.T("combat.stance.no_barracks"), interrupt: true);
				return;
			}
			Tts.Speak(Loc.T("combat.stance.given", new { stance = Name(Retreat), count = able }), interrupt: true);
		}

		private static int Current() {
			var controls = Units.Controls;
			var stance = controls != null && controls.GetSelectedSoldierCount() > 0 ? controls.GetProminentStance() : SoldierStance.Defensive;
			int at = System.Array.IndexOf(Kinds, stance);
			return at < 0 ? 1 : at;
		}

		/// <summary>The stance most of the selected soldiers hold, by the game's name; null with no
		/// soldier selected.</summary>
		internal static string Prominent() {
			var controls = Units.Controls;
			if (controls == null || controls.GetSelectedSoldierCount() == 0) return null;
			int at = System.Array.IndexOf(Kinds, controls.GetProminentStance());
			return at < 0 ? null : Name(at);
		}

		private static string Name(int index) => TextUtil.StripRichText(GameText.Get(Terms[index])) ?? Terms[index];

		internal static void Reset() => _chosen = -1;
	}
}
