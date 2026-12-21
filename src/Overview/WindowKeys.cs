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
	/// F1 to F11, in an order chosen with the owner, grouped by use so they can be found in turn.
	/// The game's own F6 to F9 (selecting soldiers) give way to them. F12 is free.
	/// </summary>
	internal static class WindowKeys {
		internal static void RegisterInput() {
			Bind("town", Key.F1, () => Page(UITownOverview.OverviewTab.TOWN, m => m.OpenTownCenterMenu()));
			Bind("happiness", Key.F2, () => Page(UITownOverview.OverviewTab.HAPPINESS, m => m.OpenTownCenterHappinessMenu()));
			Bind("policies", Key.F3, () => Tab(UITownOverview.OverviewTab.POLICY, new TogglePolicyMenuSignal()));
			Bind("professions", Key.F4, () => Tab(UITownOverview.OverviewTab.PROFESSIONS, new ToggleProfessionMenuSignal()));
			Bind("items", Key.F5, () => Tab(UITownOverview.OverviewTab.RESOURCES, new ToggleResourcesMenuSignal()));
			Bind("crops", Key.F6, () => Tab(UITownOverview.OverviewTab.CROPS, new ToggleCropMenuSignal()));
			Bind("knowledge", Key.F7, () => Signal(new ToggleTechTreeSignal()));
			Bind("military", Key.F8, () => Tab(UITownOverview.OverviewTab.SOLDIER, new ToggleSoldierMenuSignal()));
			Bind("report", Key.F9, () => Signal(new ToggleReportWindowSignal()));
			Bind("achievements", Key.F10, () => Signal(new ToggleAchievementsWindowSignal()));
			Bind("tutorials", Key.F11, Tutorials);
		}

		/// <summary>The windows, in the order of their keys.</summary>
		internal static readonly string[] Names = {
			"town", "happiness", "policies", "professions", "items", "crops", "knowledge", "military", "report", "achievements", "tutorials",
		};

		/// <summary>The key of a window's action.</summary>
		internal static string ActionOf(string name) => "window." + name;

		private static void Bind(string name, Key key, Action press) =>
			ModInput.Register(ActionOf(name), "overview.bind." + name, InputCategory.SettlementAnywhere, () => {
				if (SettlementMap.Loaded) press();
			}).AddBinding(key);

		private static void Signal(Signal signal) =>
			Game.FfState.Manager?.inputManager?.inputStateMachine?.PushGlobalSignal(signal);

		// A page of the overview by the game's signal. The game ignores these while the technology window
		// is open: there the mod closes it and opens the page.
		private static void Tab(UITownOverview.OverviewTab tab, Signal signal) {
			if (!KnowledgeScreen.Leave(tab)) Signal(signal);
		}

		// The game has no key for the tutorial list: the mod presses its button on the bottom bar,
		// which also places the list as the game does.
		private static void Tutorials() {
			var bar = Hud.BottomBars.Left;
			if (bar != null && bar.tutorialListButton != null) UI.Controls.ControlNodes.Click(bar.tutorialListButton);
		}

		private static void Page(UITownOverview.OverviewTab tab, Action<UIWindowManager> open) {
			var manager = Game.FfState.Manager?.uiManager?.windowManager;
			if (manager == null || KnowledgeScreen.Leave(tab)) return;
			var overview = manager.townOverviewWindow;
			if (overview != null && overview.isOpen && overview.currentTab == tab) manager.CloseTownCenterMenu();
			else open(manager);
		}
	}
}
