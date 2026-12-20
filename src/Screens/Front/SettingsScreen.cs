using System.Collections.Generic;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Screens.Front {
	/// <summary>
	/// The main menu's settings: the page buttons (General, Interface, Video, Audio, Controls,
	/// Language) and the open page. Two Tab stops: the pages, and the open page's rows. A page of
	/// several headings has a group for each, closed until Right opens it; a page of one is named
	/// by it. A page is
	/// read from the live panel: each row is its control, named by the row's label, with a
	/// slider's value as the game shows it ("10 Minutes"). Key binding rows say the action and its
	/// key; Enter starts the game's own capture of a new key.
	///
	/// Every change is made on the live control, so the game's own listeners save it. Video
	/// changes wait for the page's Apply Changes button, as in the game.
	///
	/// Escape closes the open page, then the panel, by pressing the game's buttons for them.
	/// </summary>
	public sealed class SettingsScreen: ViewScreen<UISettingsPanel> {
		public override string Key => "front.settings";
		public override int Layer => Layers.Panel;

		protected override UISettingsPanel Locate() => StartMenu.Manager?.settingsPanel;

		protected override bool IsShown(UISettingsPanel panel) =>
			StartMenu.Ready && IsSettingsTab(StartMenu.Tab) && ReferenceEquals(panel, StartMenu.Manager.settingsPanel);

		protected override string Title(UISettingsPanel panel) => ControlLabels.Of(StartMenu.Manager.settingsButton);

		// Escape closes the open page first (its button, pressed again, goes back to the list of
		// pages), then the panel.
		protected override Component CloseControl(UISettingsPanel panel) {
			var m = StartMenu.Manager;
			if (m == null) return null;
			foreach (var (button, tab, _, _) in Pages(m))
				if (m.currentTab == tab) return button;
			return m.settingsButton;
		}

		protected override void Close(UISettingsPanel panel) {
			var control = CloseControl(panel);
			if (control == null) return;
			ControlNodes.Click(control);
			// Back from a page, focus goes to its button.
			if (control != StartMenu.Manager.settingsButton) Navigation.FocusNode(ControlNodes.Id(control), quiet: false);
		}

		internal static bool IsSettingsTab(StartSceneManager.ActiveTab tab) {
			switch (tab) {
				case StartSceneManager.ActiveTab.SETTINGS:
				case StartSceneManager.ActiveTab.GENERAL_SETTINGS:
				case StartSceneManager.ActiveTab.INTERFACE_SETTINGS:
				case StartSceneManager.ActiveTab.VIDEO_SETTINGS:
				case StartSceneManager.ActiveTab.AUDIO_SETTINGS:
				case StartSceneManager.ActiveTab.CONTROL_SETTINGS:
				case StartSceneManager.ActiveTab.LANGUAGE_SETTINGS:
					return true;
				default:
					return false;
			}
		}

		// The page buttons in the game's order, each with its tab and the pivot that holds its page.
		// The group is what the game switches off the moment a page starts to close.
		private static IEnumerable<(CEToggle button, StartSceneManager.ActiveTab tab, RectTransform page, CanvasGroup group)> Pages(StartSceneManager m) {
			yield return (m.generalSettingsButton, StartSceneManager.ActiveTab.GENERAL_SETTINGS, m.generalSettingsWindowPivot, m.generalSettingsGroup);
			yield return (m.interfaceSettingsButton, StartSceneManager.ActiveTab.INTERFACE_SETTINGS, m.interfaceSettingsWindowPivot, m.interfaceSettingsGroup);
			yield return (m.videoSettingsButton, StartSceneManager.ActiveTab.VIDEO_SETTINGS, m.videoSettingsWindowPivot, m.videoSettingsGroup);
			yield return (m.audioSettingsButton, StartSceneManager.ActiveTab.AUDIO_SETTINGS, m.audioSettingsWindowPivot, m.audioSettingsGroup);
			yield return (m.controlSettingsButton, StartSceneManager.ActiveTab.CONTROL_SETTINGS, m.controlSettingsWindowPivot, m.controlSettingsGroup);
			yield return (m.languageSettingsButton, StartSceneManager.ActiveTab.LANGUAGE_SETTINGS, m.languageSettingsWindowPivot, m.languageSettingsGroup);
		}

		protected override void Build(GraphBuilder b, UISettingsPanel panel) {
			var m = StartMenu.Manager;
			if (m == null) return;
			RectTransform open = null;
			b.BeginStop("pages");
			foreach (var (button, tab, page, group) in Pages(m)) {
				if (button == null) continue;
				b.Tab(button, () => button.isToggledOn);
				if (m.currentTab == tab) {
					// A page sliding out is not read: its controls are already dead.
					if (group == null || group.interactable) open = page;
					b.SetStart(ControlNodes.Id(button));
				}
			}
			if (open == null) return;
			b.BeginStop("page");
			SettingsPage.Reader(b).Read(open);
		}
	}

	/// <summary>How a settings page is read; the in-game options use the same panel.</summary>
	internal static class SettingsPage {
		public static ViewReader Reader(GraphBuilder b) => new ViewReader(b)
			.RowValues()
			.Headings(IsHeading)
			// A key binding: the action, then its key. Enter starts the game's capture of a new key.
			.On<UIRebindHotkey>(row => b.Button(row.cetoggle, () => Action(row)).WithValue(() => Key(row)));

		// The game's headings on its settings pages: the page's title ("Interface Settings"), a
		// list's ("Notifications", "Hints"), and a group of key bindings' ("Camera Settings", "UI",
		// "Combat"), the text of an object the game calls "... Parent".
		private static bool IsHeading(UnityEngine.UI.Graphic text) {
			switch (text.name) {
				case "Settings Label":
				case "Header Text":
				case "HeaderText":
					return true;
			}
			var parent = text.transform.parent;
			return parent != null && parent.name.EndsWith(" Parent", System.StringComparison.Ordinal);
		}

		private static string Action(UIRebindHotkey row) => UiText.Of(row.labelText)?.TrimEnd(':', ' ');

		private static string Key(UIRebindHotkey row) {
			string key = UiText.Of(row.hotkeyText);
			if (row.modifierKeyParent != null && row.modifierKeyParent.activeSelf) {
				string modifier = UiText.Of(row.modifierKeyText);
				if (!string.IsNullOrEmpty(modifier)) key = modifier + "+" + key;
			}
			if (string.IsNullOrEmpty(key)) key = Loc.T("front.settings.unbound");
			return global::HotkeyManager.HotkeyManager.Instance.HotkeyHasDuplicate(row.hotkey)
				? Loc.T("front.settings.key_clash", new { key }) : key;
		}
	}
}
