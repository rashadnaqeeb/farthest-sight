using FarthestSight.Game;
using FarthestSight.Map;
using UnityEngine.InputSystem;

namespace FarthestSight.Combat {
	/// <summary>
	/// Commanding units on the map, and the fight's notices: the keys, the per-frame tick, and the
	/// undoing of all of it. Called from <see cref="ModuleMain"/>.
	///
	/// The keys, chosen with the owner (<c>docs/devlog.md</c>, phase 6):
	/// - Right bracket acts on the cursor's cell; left bracket attack-moves there.
	/// - Semicolon and apostrophe choose a stance or retreat; backslash gives it.
	/// - Ctrl+A selects the big cursor's square by the game's rule, Ctrl+Shift+A everyone in it.
	/// - Comma and period step through the units in the square; Space toggles the one landed on.
	/// - Escape clears the selection (<see cref="MapScreen"/>).
	/// - Shift+F1 to F4 select all soldiers, all infantry, all archers, all cavalry.
	/// - Ctrl+Alt+digit selects a control group, Ctrl+Alt+Shift+digit sets it.
	/// </summary>
	internal static class CombatRegistration {
		private static int _settlement;

		public static void RegisterInput() {
			var keys = SettlementMap.Keys;
			keys.Register("combat.act", "combat.bind.act", Orders.Act).AddBinding(Key.RightBracket);
			keys.Register("combat.attackMove", "combat.bind.attack_move", Orders.AttackMove).AddBinding(Key.LeftBracket);
			keys.Register("combat.stance.prev", "combat.bind.stance", () => Stances.Step(-1)).HelpAs("combat.bind.stance").AddBinding(Key.Semicolon);
			keys.Register("combat.stance.next", "combat.bind.stance", () => Stances.Step(1)).HelpAs("combat.bind.stance").AddBinding(Key.Quote);
			keys.Register("combat.stance.give", "combat.bind.stance_give", Stances.Give).AddBinding(Key.Backslash);
			keys.Register("combat.select.box", "combat.bind.select_box", () => Selecting(() => Units.SelectBox(everyone: false))).AddBinding(Key.A, ctrl: true);
			keys.Register("combat.select.boxAll", "combat.bind.select_box_all", () => Selecting(() => Units.SelectBox(everyone: true))).AddBinding(Key.A, ctrl: true, shift: true);
			keys.Register("combat.step.prev", "combat.bind.step", () => UnitStepper.Step(-1)).HelpAs("combat.bind.step").AddBinding(Key.Comma);
			keys.Register("combat.step.next", "combat.bind.step", () => UnitStepper.Step(1)).HelpAs("combat.bind.step").AddBinding(Key.Period);
			keys.Register("combat.select.soldiers", "combat.bind.select_soldiers", () => SelectKind(new SelectAllMilitaryUnitsSignal())).AddBinding(Key.F1, shift: true);
			keys.Register("combat.select.infantry", "combat.bind.select_infantry", () => SelectKind(new SelectAllInfantrySignal())).AddBinding(Key.F2, shift: true);
			keys.Register("combat.select.archers", "combat.bind.select_archers", () => SelectKind(new SelectAllRangedSignal())).AddBinding(Key.F3, shift: true);
			keys.Register("combat.select.cavalry", "combat.bind.select_cavalry", () => SelectKind(new SelectAllCavalrySignal())).AddBinding(Key.F4, shift: true);
			for (int i = 0; i < ControlGroups.Count; i++) {
				int group = i;
				var key = Key.Digit1 + i;
				keys.Register("combat.group" + (i + 1) + ".select", "combat.bind.group_select", () => ControlGroups.Select(group))
					.HelpAs("combat.bind.group_select").Fixed().AddBinding(key, ctrl: true, alt: true);
				keys.Register("combat.group" + (i + 1) + ".set", "combat.bind.group_set", () => ControlGroups.Set(group))
					.HelpAs("combat.bind.group_set").Fixed().AddBinding(key, ctrl: true, shift: true, alt: true);
			}
		}

		private static void Selecting(System.Action select) {
			if (SettlementMap.Loaded) select();
		}

		// The game's own selection by kind (its F6 to F9), then what it selected.
		private static void SelectKind(Signal signal) {
			if (!SettlementMap.Loaded) return;
			var machine = FfState.Manager?.inputManager?.inputStateMachine;
			if (machine == null) return;
			machine.PushGlobalSignal(signal);
			Units.SaySelection();
		}

		/// <summary>Every frame, after the map and before the screens.</summary>
		public static void Tick() {
			var game = FfState.Manager;
			int id = game != null && SettlementMap.Loaded ? game.GetInstanceID() : 0;
			if (id != _settlement) {
				_settlement = id;
				Reset();
			}
			CombatNotices.Tick();
		}

		private static void Reset() {
			Stances.Reset();
			UnitStepper.Reset();
			ControlGroups.Reset();
			CombatNotices.Reset();
		}

		public static void Dispose() {
			CombatNotices.Dispose();
			Reset();
			_settlement = 0;
		}
	}
}
