using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Screens.Front {
	/// <summary>
	/// The game waiting for a new key for an action. The game reads the keyboard itself for five
	/// seconds, so while this is up the mod lets every key through and reads none. The prompt is
	/// the game's own window text.
	/// </summary>
	public sealed class KeyRebindScreen: ViewScreen<UISettingsPanel> {
		public override string Key => "front.keyrebind";
		public override int Layer => Layers.Overlay;
		public override bool CapturesRawInput => true;
		public override bool AllowsGameKey(KeyCode key) => true;
		public override bool AllowsTypeahead => false;

		protected override UISettingsPanel Locate() => Object.FindObjectOfType<UISettingsPanel>(true);
		protected override bool IsShown(UISettingsPanel panel) => panel.isListeningForKeyRebind;

		protected override string Title(UISettingsPanel panel) {
			var window = panel.rebindWindow;
			string text = window != null ? Spoken.Texts(window.transform) : null;
			return string.IsNullOrWhiteSpace(text) ? Loc.T("front.settings.press_key") : text;
		}

		protected override void Build(GraphBuilder b, UISettingsPanel panel) { }
	}

	/// <summary>
	/// The game's warning that the key just pressed is already in use: its text names the actions
	/// that have it, with a button to take the key from them and one to keep both.
	/// </summary>
	public sealed class KeyClashScreen: ViewScreen<UISettingsPanel> {
		public override string Key => "front.keyclash";
		public override int Layer => Layers.Popup;

		protected override UISettingsPanel Locate() => Object.FindObjectOfType<UISettingsPanel>(true);
		protected override bool IsShown(UISettingsPanel panel) =>
			panel.duplicateKeybindWindowObject != null && panel.duplicateKeybindWindowObject.activeInHierarchy;

		protected override string Title(UISettingsPanel panel) => UiText.Of(panel.duplicateKeybindText);

		protected override Component CloseControl(UISettingsPanel panel) => panel.duplicateKeybindButton;

		protected override void Build(GraphBuilder b, UISettingsPanel panel) {
			b.BeginStop("buttons");
			new ViewReader(b).Skip(panel.duplicateKeybindText).Read(panel.duplicateKeybindWindowObject.transform);
		}
	}
}
