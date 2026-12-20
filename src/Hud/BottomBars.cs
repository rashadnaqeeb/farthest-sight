using FarthestSight.Game;
using HotkeyManager;
using FarthestSight.Map;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Hud {
	/// <summary>
	/// The game's bars along the bottom of the screen, as the HUD's second stop: the speed and pause
	/// buttons, the minimap and tutorial buttons (left), and the tool and window buttons (right),
	/// each the game's own control, read from the live bars in their order.
	/// </summary>
	internal static class BottomBars {
		private static UIBottomMiddleBar _middle;
		private static UIBottomRightBar _right;

		// The game holds the left bar; the other two are looked for once per settlement, among
		// the toolbars only (a search of the whole scene costs a quarter of a second).
		internal static UIBottomLeftBar Left => Game.FfState.Manager?.uiManager?.bottomLeftBar;
		internal static UIBottomMiddleBar Middle => _middle != null ? _middle : (_middle = InToolbars<UIBottomMiddleBar>());
		internal static UIBottomRightBar Right => _right != null ? _right : (_right = InToolbars<UIBottomRightBar>());

		private static T InToolbars<T>() where T : Component {
			var toolbars = Game.FfState.Manager?.uiManager?.toolbarCanvas;
			return toolbars != null ? toolbars.GetComponentInChildren<T>(true) : null;
		}

		internal static void RegisterHud() {
			SettlementMap.Hud.Add("bottom.bars", 200, b => {
				foreach (Component bar in new Component[] { Left, Middle, Right })
					if (bar != null && bar.gameObject.activeInHierarchy) Reader(b, bar).Read(bar.transform);
			});
		}

		private static ViewReader Reader(GraphBuilder b, Component bar) {
			var reader = new ViewReader(b);
			if (bar is UIBottomLeftBar left) {
				// Icons only: named by the game's names for their keys.
				if (left.pauseButton != null)
					reader.Use(left.pauseButton, ControlNodes.Toggle(left.pauseButton, () => Game.FfState.Manager != null && Game.FfState.Manager.paused,
						() => GameText.Get("Hotkey_PauseGame")));
				foreach (var speed in left.gameSpeedTexts)
					if (speed != null) reader.At(speed, () => b.Line(speed, () => Loc.T("map.time.speed", new { speed = UiText.Of(speed) })));
				if (left.slowDownButton != null) reader.Use(left.slowDownButton, ControlNodes.Button(left.slowDownButton, () => GameText.Get("Hotkey_SetSpeedDown")));
				if (left.speedUpButton != null) reader.Use(left.speedUpButton, ControlNodes.Button(left.speedUpButton, () => GameText.Get("Hotkey_SetSpeedUp")));
				if (left.tutorialListButton != null) reader.Use(left.tutorialListButton, ControlNodes.Button(left.tutorialListButton, () => GameText.Get("TutorialWindow_Title")));
			}
			if (bar is UIBottomRightBar right)
				foreach (var road in right.roadToggles)
					if (road != null) reader.Use(road, ControlNodes.Toggle(road, () => Spoken.Join(GameText.Get("Hotkey_ToggleRoadMode"), Key(road))));
			// A button that shows its key ("P") is named by its tooltip, then the key.
			foreach (var control in bar.GetComponentsInChildren<Selectable>(false)) {
				if (reader.Uses(control)) continue;
				var inside = ControlLabels.Inside(control);
				string key = inside != null ? UiText.Of(inside) : null;
				if (key == null || key.Trim().Length > 3) continue;
				var c = control;
				System.Func<string> label = () => Spoken.Join(ControlLabels.TooltipName(c) ?? key, Key(c));
				if (c is Toggle toggle) reader.Use(c, ControlNodes.Toggle(toggle, label));
				else reader.Use(c, ControlNodes.Button(c, label));
			}
			return reader;
		}

		// The game's windows whose letters the function keys replace, with the mod's action for each.
		private static readonly System.Collections.Generic.Dictionary<HotkeyCommand, string> WindowActions =
			new System.Collections.Generic.Dictionary<HotkeyCommand, string> {
				{ HotkeyCommand.ToggleResourcesMenu, "window.items" },
				{ HotkeyCommand.ToggleProfessionMenu, "window.professions" },
				{ HotkeyCommand.ToggleCropSummaryMenu, "window.crops" },
				{ HotkeyCommand.ToggleAchievementsMenu, "window.achievements" },
				{ HotkeyCommand.TogglePolicyMenu, "window.policies" },
				{ HotkeyCommand.ToggleTechTree, "window.knowledge" },
				{ HotkeyCommand.ToggleSoldierManagementMenu, "window.military" },
			};

		// The key that does what a control does: the key the game shows on it, unless the map takes
		// that key from the game, then the mod's key for the same window, or none.
		private static string Key(Component control) {
			var inside = ControlLabels.Inside(control);
			string key = inside != null ? UiText.Of(inside) : null;
			if (key == null || key.Trim().Length > 3) return null;
			key = key.Trim();
			var hotkeys = HotkeyManager.HotkeyManager.Instance;
			if (hotkeys == null) return key;
			foreach (var command in MapScreen.ReplacedHotkeys) {
				var combo = hotkeys.hotkeys.GetKeyCombo(command);
				if (combo.modifier != KeyCode.None || HotkeyManager.HotkeyManager.KeyCodeToString(combo.key) != key) continue;
				return WindowActions.TryGetValue(command, out var action) ? Input.ModInput.KeyOf(action) : null;
			}
			return key;
		}
	}
}
