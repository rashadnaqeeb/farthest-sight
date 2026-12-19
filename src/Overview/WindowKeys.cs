using System;
using FarthestSight.Input;
using FarthestSight.Map;
using UnityEngine.InputSystem;

namespace FarthestSight.Overview {
	/// <summary>
	/// The game's windows on the function row, anywhere in a settlement. Where the game has a key of
	/// its own for a window (professions, items, crops, military, knowledge, policies, the annual
	/// report, achievements), the mod's key sends the game's own signal, exactly as that key does,
	/// so it toggles as the game's does. The town and happiness pages have no key of the game's: the
	/// mod opens them as the town centre and the top bar do, and closes the overview when that page
	/// is already open. The tutorial list has none either: the mod presses its bottom bar button.
	///
	/// The layout is provisional, for the owner to confirm (see the devlog). F6 to F9 are left to
	/// the game, which selects military units with them, and F12 to Steam's screenshot.
	/// </summary>
	internal static class WindowKeys {
		internal static void RegisterInput() {
			Bind("town", Key.F1, () => Page(UITownOverview.OverviewTab.TOWN, m => m.OpenTownCenterMenu()));
			Bind("professions", Key.F2, () => Signal(new ToggleProfessionMenuSignal()));
			Bind("items", Key.F3, () => Signal(new ToggleResourcesMenuSignal()));
			Bind("happiness", Key.F4, () => Page(UITownOverview.OverviewTab.HAPPINESS, m => m.OpenTownCenterHappinessMenu()));
			Bind("military", Key.F5, () => Signal(new ToggleSoldierMenuSignal()));
			Bind("crops", Key.F10, () => Signal(new ToggleCropMenuSignal()));
			Bind("knowledge", Key.F11, () => Signal(new ToggleTechTreeSignal()));
			Bind("policies", Key.F1, shift: true, () => Signal(new TogglePolicyMenuSignal()));
			Bind("report", Key.F2, shift: true, () => Signal(new ToggleReportWindowSignal()));
			Bind("achievements", Key.F3, shift: true, () => Signal(new ToggleAchievementsWindowSignal()));
			Bind("tutorials", Key.F4, shift: true, Tutorials);
		}

		private static void Bind(string name, Key key, Action press) => Bind(name, key, false, press);

		private static void Bind(string name, Key key, bool shift, Action press) =>
			ModInput.Register("window." + name, "overview.bind." + name, InputCategory.SettlementAnywhere, () => {
				if (SettlementMap.Loaded) press();
			}).AddBinding(key, shift: shift);

		private static void Signal(Signal signal) =>
			Game.FfState.Manager?.inputManager?.inputStateMachine?.PushGlobalSignal(signal);

		// The game has no key for the tutorial list: the mod presses its button on the bottom bar,
		// which also places the list as the game does.
		private static void Tutorials() {
			var bar = UnityEngine.Object.FindObjectOfType<UIBottomLeftBar>();
			if (bar != null && bar.tutorialListButton != null) UI.Controls.ControlNodes.Click(bar.tutorialListButton);
		}

		private static void Page(UITownOverview.OverviewTab tab, Action<UIWindowManager> open) {
			var manager = Game.FfState.Manager?.uiManager?.windowManager;
			if (manager == null) return;
			var overview = manager.townOverviewWindow;
			if (overview != null && overview.isOpen && overview.currentTab == tab) manager.CloseTownCenterMenu();
			else open(manager);
		}
	}
}
