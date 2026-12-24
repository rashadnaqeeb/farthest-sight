using FarthestSight.Game;
using HotkeyManager;
using FarthestSight.Map;
using FarthestSight.Overview;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Hud {
	/// <summary>
	/// What the game's bars along the bottom of the screen open, as three of the HUD's stops, sorted
	/// by use (the owner's choice, 2026-12-21).
	///
	/// Tools: the building menu and the map's tools, the right bar's switches in its order, each with
	/// its key. Game screens: the game's windows in the order of the function keys that open them,
	/// each by the game's own button where it has one, then the combat settings.
	///
	/// Military, between them, once there is a barracks or a company: the companies' banners, the
	/// selection buttons, and the stances while soldiers are selected. It stands in for the mod's
	/// own combat controls until they are made. No keys: the game's F6 to F9 open windows here.
	///
	/// Left out: the speed and pause controls (the map's keys do what they do); the minimap, its
	/// settings and its overlays, which only draw; and centering the camera, which the cursor does.
	/// </summary>
	internal static class BottomBars {
		private static UIBottomRightBar _right;

		// The game holds the left bar; the right one is looked for once per settlement, among
		// the toolbars only (a search of the whole scene costs a quarter of a second).
		internal static UIBottomLeftBar Left => Game.FfState.Manager?.uiManager?.bottomLeftBar;
		internal static UIBottomRightBar Right => _right != null ? _right : (_right = InToolbars<UIBottomRightBar>());

		private static T InToolbars<T>() where T : Component {
			var toolbars = Game.FfState.Manager?.uiManager?.toolbarCanvas;
			return toolbars != null ? toolbars.GetComponentInChildren<T>(true) : null;
		}

		private static System.Collections.Generic.IEnumerable<Toggle> Tools(UIBottomRightBar bar) {
			foreach (var toggle in bar.GetComponentsInChildren<Toggle>(false))
				if (!bar.buildingFilterToggles.Contains(toggle)) yield return toggle;
		}

		private static string ToolName(UIBottomRightBar bar, Toggle tool) =>
			bar.roadToggles.Contains(tool) ? GameText.Get("Hotkey_ToggleRoadMode") : ControlLabels.TooltipName(tool);

		// The tools' keys that are the game's own, for the list of keys; the mod's list themselves.
		private static System.Collections.Generic.IEnumerable<(string, string)> GameKeys(Input.InputCategory category) {
			var bar = Right;
			if (category != Input.InputCategory.Settlement || bar == null) yield break;
			foreach (var tool in Tools(bar))
				if (!ReplacedBy(tool, out _) && Shown(tool) is string key) yield return (ToolName(bar, tool), key);
		}

		internal static void RegisterHud() {
			Screens.Mod.KeyHelp.GameKeys = GameKeys;
			SettlementMap.Hud.Add("tools", 200, b => {
				var bar = Right;
				if (bar == null) return;
				b.PushList(Loc.T("hud.tools"));
				// The bar's switches are its tools, the building menu first; its plain buttons are the
				// windows and the soldiers' commands. The building filter only hides markers on the map.
				foreach (var t in Tools(bar)) {
					var node = b.Toggle(t, () => Spoken.Join(ToolName(bar, t), Key(t)));
					// Switched on, the tool says so itself, on the map.
					node.StateText = ControlNodes.Unrefused(() => t.isOn ? null : ControlNodes.State(false));
				}
				b.PopContext();
			});
			SettlementMap.Hud.Add("military", 250, Military);
			SettlementMap.Hud.Add("game.screens", 300, b => {
				b.PushList(Loc.T("hud.screens"));
				var buttons = WindowButtons();
				foreach (string name in WindowKeys.Names) {
					string action = WindowKeys.ActionOf(name);
					// The game's button where it has one, for its name and tooltip; else the key's action.
					if (buttons.TryGetValue(action, out var button) && GraphBuilderControls.Shown(button)) {
						b.Button(button, () => Spoken.Join(WindowName(button), Input.ModInput.KeyOf(action)));
						continue;
					}
					b.AddItem(ControlId.Structural("window:" + name), GraphNodes.Button(
						() => Spoken.Join(Input.ModInput.Find(action)?.DisplayLabel, Input.ModInput.KeyOf(action)),
						() => Input.ModInput.Find(action)?.InvokePerformed()));
				}
				CombatSettings(b);
				b.PopContext();
			});
		}

		private static void Military(GraphBuilder b) {
			var manager = FfState.Manager;
			var bar = Right;
			var controls = manager?.combatManager?.soldierControls;
			if (bar == null || controls == null) return;
			var companies = new System.Collections.Generic.List<MilitaryCompany>();
			foreach (var company in manager.combatManager.activeMilitaryCompaniesRO)
				if (company.soldierCount > 0) companies.Add(company);
			if (companies.Count == 0 && manager.resourceManager.barracksRO.Count == 0) return;
			b.PushList(Loc.T("overview.bind.military"));
			foreach (var company in companies) {
				var c = company;
				// Not the banner's own button: the game shows only as many as fit on its bar, and waits
				// for a second click before it lets one go. This is what the button does.
				b.StartRow("company");
				var banner = GraphNodes.Toggle(
					() => Spoken.Join(c.name, Count("MilitaryCompanyButton_Infantry", c.infantryCount), Count("MilitaryCompanyButton_Archers", c.rangedCount),
						Count("MilitaryCompanyButton_Cavalry", c.cavalryCount)),
					() => controls.GetSelectedMilitaryCompanies().Contains(c),
					() => {
						if (controls.GetSelectedMilitaryCompanies().Contains(c)) controls.DeselectMilitaryCompany(c);
						else controls.SelectMilitaryCompany(c);
					});
				banner.NoSound = true;
				b.AddItem(ControlId.Structural("company:" + (c.identifier ?? c.name)), banner);
				// Beside it, the mod's own: the company's formation, which the game sets only by a mouse drag.
				b.AddItem(ControlId.Structural("company:formation:" + (c.identifier ?? c.name)),
					GraphNodes.Button(() => Loc.T("combat.formation.open"), () => Combat.FormationScreen.Open(c)));
				b.EndRow();
			}
			// The game turns a button off while there are none of its kind.
			string none = Spoken.Join(None("MilitaryCompanyButton_Infantry"), None("MilitaryCompanyButton_Archers"), None("MilitaryCompanyButton_Cavalry"));
			foreach (var (button, why) in new[] {
				(bar.infantrySelectButton, None("MilitaryCompanyButton_Infantry")), (bar.rangedSelectButton, None("MilitaryCompanyButton_Archers")),
				(bar.cavalrySelectButton, None("MilitaryCompanyButton_Cavalry")), (bar.allSelectButton, none) })
				if (button != null) b.Button(button, () => ControlLabels.TooltipName(button)).WithRefusal(() => why);
			foreach (var (button, lit) in new[] {
				(bar.offensiveStanceButton, bar.offensiveStanceActiveOverlay), (bar.defensiveStanceButton, bar.defensiveStanceActiveOverlay),
				(bar.holdStanceButton, bar.holdStanceActiveOverlay) })
				if (button != null) b.Choice(button, () => lit != null && lit.activeSelf, () => ControlLabels.TooltipName(button));
			if (bar.retreatButton != null) b.Button(bar.retreatButton, () => ControlLabels.TooltipName(bar.retreatButton));
			b.PopContext();
		}

		private static string None(string term) => Loc.T("hud.resource", new { name = GameText.Get(term), count = 0 });

		private static string Count(string term, int count) =>
			count == 0 ? null : Loc.T("hud.resource", new { name = GameText.Get(term), count });

		// The game's button for each window that has one, by the mod's action for the window.
		private static System.Collections.Generic.Dictionary<string, Component> WindowButtons() {
			var buttons = new System.Collections.Generic.Dictionary<string, Component>();
			if (Right != null)
				foreach (var button in Right.GetComponentsInChildren<Button>(false))
					if (ReplacedBy(button, out string action) && action != null) buttons[action] = button;
			if (Left != null && Left.tutorialListButton != null) buttons[WindowKeys.ActionOf("tutorials")] = Left.tutorialListButton;
			var report = TopBar.ReportButton;
			if (report != null) buttons[WindowKeys.ActionOf("report")] = report;
			return buttons;
		}

		private static string WindowName(Component button) {
			// Two icons with no name of their own.
			if (Left != null && button == Left.tutorialListButton) return GameText.Get("TutorialWindow_Title");
			if (button == TopBar.ReportButton) return GameText.Get("UIAlertButtonAnnualReport_ButtonText");
			return ControlLabels.TooltipName(button);
		}

		// The game's small popup of what slows the game down in an attack, opened and closed by its
		// own button on the left bar. Highlighting raiders only draws.
		private static void CombatSettings(GraphBuilder b) {
			var left = Left;
			if (left == null || left.attackSettingsPopup == null) return;
			var popup = left.attackSettingsPopup;
			b.AddItem(ControlId.Structural("combat.settings"), GraphNodes.Button(() => GameText.Get("CombatSettings_Title"), () => {
				if (!popup.activeSelf) left.ToggleSpeedControls();
				Screens.PartScreen.Open(GameText.Get("CombatSettings_Title"), () => popup != null && popup.activeInHierarchy, inside => {
					var controls = popup.GetComponentInChildren<UIEventSpeedControls>(false);
					if (controls == null) return;
					var reader = new ViewReader(inside).Skip(controls.highlightRaidersToggle);
					foreach (var part in popup.GetComponentsInChildren<Transform>(false))
						if (part.name == "TitlePanel" || part.name == "DescriptionText") reader.Skip(part);
					inside.PushContext(GameText.Get("SpeedControls_Title"));
					reader.Read(popup.transform);
					inside.PopContext();
				}, () => { if (popup != null) left.TurnOffSpeedControls(); });
			}));
		}

		// What the mod has a key of its own for in place of the game's: the windows on the function
		// keys, and flattening. With the mod's action for each.
		private static readonly System.Collections.Generic.Dictionary<HotkeyCommand, string> ReplacedActions =
			new System.Collections.Generic.Dictionary<HotkeyCommand, string> {
				{ HotkeyCommand.ToggleResourcesMenu, "window.items" },
				{ HotkeyCommand.ToggleProfessionMenu, "window.professions" },
				{ HotkeyCommand.ToggleCropSummaryMenu, "window.crops" },
				{ HotkeyCommand.ToggleAchievementsMenu, "window.achievements" },
				{ HotkeyCommand.TogglePolicyMenu, "window.policies" },
				{ HotkeyCommand.ToggleTechTree, "window.knowledge" },
				{ HotkeyCommand.ToggleSoldierManagementMenu, "window.military" },
				{ HotkeyCommand.ToggleFlattenMode, Placement.Actions.Flatten },
			};

		// Whether the map takes from the game the key it shows on a control, and the mod's action for
		// the same thing, or null.
		private static bool ReplacedBy(Component control, out string action) {
			action = null;
			string key = Shown(control);
			var hotkeys = HotkeyManager.HotkeyManager.Instance;
			if (key == null || hotkeys == null) return false;
			foreach (var command in MapScreen.ReplacedHotkeys) {
				var combo = hotkeys.hotkeys.GetKeyCombo(command);
				if (combo.modifier != KeyCode.None || HotkeyManager.HotkeyManager.KeyCodeToString(combo.key) != key) continue;
				ReplacedActions.TryGetValue(command, out action);
				return true;
			}
			return false;
		}

		// The key the game shows on a control ("P"), or null.
		private static string Shown(Component control) {
			var inside = ControlLabels.Inside(control);
			string key = inside != null ? UiText.Of(inside)?.Trim() : null;
			return string.IsNullOrEmpty(key) || key.Length > 3 ? null : key;
		}

		// The key that does what a control does: the one the game shows on it, unless the map takes
		// that key from the game, then the mod's key for the same thing, or none.
		private static string Key(Component control) =>
			!ReplacedBy(control, out string action) ? Shown(control) : action != null ? Input.ModInput.KeyOf(action) : null;
	}
}
