using FarthestSight.Screens.Front;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Screens.Settlement {
	/// <summary>
	/// The game's menu in a settlement (<c>UIPauseWindow</c>), opened by Escape on the map or while
	/// placing the first town centre. It shows one page at a time: the main menu (Resume, Save,
	/// Load, Settings, Achievements, Restart Map, Reroll Map, Main Menu, Quit), the save or load
	/// list, the settings pages, which are the main menu's own settings panel, and a confirmation
	/// box. Each page is read from the live window, named by its own header; a new page starts the
	/// screen afresh.
	///
	/// Escape is the game's: it goes back a page, or closes the menu from the main page, as the game
	/// decides.
	/// </summary>
	public sealed class PauseMenuScreen: ViewScreen<UIPauseWindow> {
		// One object per page of the window, so that a new page is a new subject.
		private static readonly object[] Pages = MakePages();

		public override string Key => "settlement.menu";
		public override int Layer => Layers.Popup;

		protected override UIPauseWindow Locate() {
			if (Game.FfState.Scene != Game.FfState.GameScene) return null;
			return Game.FfState.Manager?.uiManager?.windowManager?.pauseWindow;
		}

		protected override bool IsShown(UIPauseWindow w) => w.isOpen;

		protected override object Subject(UIPauseWindow w) {
			int tab = (int)w.currentTab;
			return tab >= 0 && tab < Pages.Length ? Pages[tab] : null;
		}

		protected override string Title(UIPauseWindow w) {
			switch (w.currentTab) {
				case UIPauseWindow.Tab.CONFIRMATION:
				case UIPauseWindow.Tab.CONTROLS_CONFIRMATION:
					// The save the box is about (its name, in the window's title), then the question.
					string name = w.titleText != null && w.titleText.gameObject.activeInHierarchy ? UiText.Of(w.titleText) : null;
					return Spoken.Join(name, UiText.Of(w.confirmationText));
				case UIPauseWindow.Tab.LOAD_GAME:
				case UIPauseWindow.Tab.SAVE_GAME:
					return UiText.Of(w.saveLoadTitleText);
				default:
					return UiText.Of(Header(Page(w)));
			}
		}

		// Escape is left to the game: it knows which page is the one before.
		public override System.Collections.Generic.IEnumerable<ElementAction> GetActions() { yield break; }

		public override bool AllowsGameKey(KeyCode key) => key == KeyCode.Escape;

		// The object that holds the open page.
		private static Transform Page(UIPauseWindow w) {
			switch (w.currentTab) {
				case UIPauseWindow.Tab.MAIN_MENU: return Of(w.mainLayoutGameObject);
				case UIPauseWindow.Tab.LOAD_GAME:
				case UIPauseWindow.Tab.SAVE_GAME: return Of(w.saveLoadGameGroup);
				case UIPauseWindow.Tab.SETTINGS: return Of(w.settingsGroup);
				case UIPauseWindow.Tab.GENERAL_SETTINGS: return Of(w.generalSettingsGroup);
				case UIPauseWindow.Tab.INTERFACE_SETTINGS: return Of(w.interfaceSettingsGroup);
				case UIPauseWindow.Tab.VIDEO_SETTINGS: return Of(w.videoSettingsGroup);
				case UIPauseWindow.Tab.AUDIO_SETTINGS: return Of(w.audioSettingsGroup);
				case UIPauseWindow.Tab.CONTROLS_SETTINGS: return Of(w.controlsSettingsGroup);
				case UIPauseWindow.Tab.ACHIEVEMENTS: return Of(w.achievementsGroup);
				case UIPauseWindow.Tab.CONFIRMATION:
				case UIPauseWindow.Tab.CONTROLS_CONFIRMATION: return Of(w.confirmationGroup);
				default: return null;
			}
		}

		private static Transform Of(Component c) => c != null ? c.transform : null;
		private static Transform Of(GameObject g) => g != null ? g.transform : null;

		// A page's own heading: the first text called HeaderText in it.
		private static TMP_Text Header(Transform page) {
			if (page == null) return null;
			foreach (var text in page.GetComponentsInChildren<TMP_Text>(false))
				if (text.name == "HeaderText") return text;
			return null;
		}

		protected override void Build(GraphBuilder b, UIPauseWindow w) {
			var page = Page(w);
			if (page == null) return;
			switch (w.currentTab) {
				case UIPauseWindow.Tab.LOAD_GAME:
				case UIPauseWindow.Tab.SAVE_GAME:
					BuildSaves(b, w);
					return;
				case UIPauseWindow.Tab.GENERAL_SETTINGS:
				case UIPauseWindow.Tab.INTERFACE_SETTINGS:
				case UIPauseWindow.Tab.VIDEO_SETTINGS:
				case UIPauseWindow.Tab.AUDIO_SETTINGS:
				case UIPauseWindow.Tab.CONTROLS_SETTINGS:
					b.BeginStop("page");
					SettingsPage.Reader(b).Skip(Header(page)).Read(page);
					return;
				case UIPauseWindow.Tab.CONFIRMATION:
				case UIPauseWindow.Tab.CONTROLS_CONFIRMATION:
					b.BeginStop("box");
					// The save the box is about is a copy of its row: read it as a line.
					new ViewReader(b).Skip(w.confirmationText)
						.On<UISavedGameWidget>(save => b.AddItem(ControlId.Referenced(save, "menu:save"),
							GraphNodes.Text(() => Spoken.Join(LoadGameScreen.Name(save), LoadGameScreen.Facts(save)))))
						.Read(page);
					return;
				default:
					b.BeginStop("page");
					new ViewReader(b).Skip(Header(page)).Read(page);
					return;
			}
		}

		// The saves, newest first: each is a button that saves over it or loads it (the game asks
		// first), with its restart and delete buttons beside it. While the game is still reading
		// them, its own message.
		private static void BuildSaves(GraphBuilder b, UIPauseWindow w) {
			b.BeginStop("saves");
			if (w.loadingSavesObject != null && w.loadingSavesObject.activeInHierarchy) {
				new ViewReader(b).Read(w.loadingSavesObject.transform);
				return;
			}
			var content = w.saveLoadGameScrollRect != null ? w.saveLoadGameScrollRect.content : null;
			if (content == null) return;
			for (int i = 0; i < content.childCount; i++) {
				var child = content.GetChild(i);
				if (!child.gameObject.activeInHierarchy) continue;
				var save = child.GetComponent<UISavedGameWidget>();
				if (save == null) {
					// Anything else in the list (the new save row) is read as the game shows it.
					new ViewReader(b).Read(child);
					continue;
				}
				b.StartRow("save");
				b.AddItem(ControlId.Referenced(save, "save:" + save.GetInstanceID()),
					GraphNodes.Button(() => LoadGameScreen.Name(save), () => Open(save)).WithValue(() => LoadGameScreen.Facts(save), live: false));
				if (save.rerollButton != null) b.Button(save.rerollButton, () => Game.GameText.Get("ButtonText_RestartMap"));
				if (save.deleteButton != null) b.Button(save.deleteButton, () => Game.GameText.Get("ResourceInfo_Button_Delete"));
				b.EndRow();
			}
		}

		// A save saves over it or loads it. New Save shows the game's name field, filled with the
		// settlement's name; the edit is the player's, and Enter saves under the name typed.
		private static void Open(UISavedGameWidget save) {
			save.OnClick();
			if (!save.isEmptySlot || save.inputField == null || !save.inputField.gameObject.activeInHierarchy) return;
			UI.Controls.TextEntry.Begin(save.inputField, () => LoadGameScreen.Name(save), () => {
				// A name the game refuses (a character a file name cannot hold) keeps the field open.
				if (save.invalidNameText != null && save.invalidNameText.gameObject.activeInHierarchy)
					Tts.Speak(UiText.Of(save.invalidNameText), interrupt: false);
			});
		}

		private static object[] MakePages() {
			var pages = new object[System.Enum.GetValues(typeof(UIPauseWindow.Tab)).Length];
			for (int i = 0; i < pages.Length; i++) pages[i] = new object();
			return pages;
		}
	}

	/// <summary>
	/// The game waiting for a new key, from the menu's controls page. As on the main menu: every
	/// key goes to the game while it listens, and the prompt is its window's text.
	/// </summary>
	public sealed class PauseKeyRebindScreen: ViewScreen<UIPauseWindow> {
		public override string Key => "settlement.keyrebind";
		public override int Layer => Layers.Overlay;
		public override bool CapturesRawInput => true;
		public override bool AllowsGameKey(KeyCode key) => true;
		public override bool AllowsTypeahead => false;

		protected override UIPauseWindow Locate() =>
			Game.FfState.Scene == Game.FfState.GameScene ? Game.FfState.Manager?.uiManager?.windowManager?.pauseWindow : null;

		protected override bool IsShown(UIPauseWindow w) => w.isOpen && w.isListeningForKeyRebind;

		protected override string Title(UIPauseWindow w) {
			var window = w.rebindWindow;
			string text = window != null ? Spoken.Texts(window.transform) : null;
			return string.IsNullOrWhiteSpace(text) ? Loc.T("front.settings.press_key") : text;
		}

		public override System.Collections.Generic.IEnumerable<ElementAction> GetActions() { yield break; }

		protected override void Build(GraphBuilder b, UIPauseWindow w) { }
	}

	/// <summary>The menu's warning that a new key is already in use, with its two buttons.</summary>
	public sealed class PauseKeyClashScreen: ViewScreen<UIPauseWindow> {
		public override string Key => "settlement.keyclash";
		public override int Layer => Layers.Popup + 5;

		protected override UIPauseWindow Locate() =>
			Game.FfState.Scene == Game.FfState.GameScene ? Game.FfState.Manager?.uiManager?.windowManager?.pauseWindow : null;

		protected override bool IsShown(UIPauseWindow w) =>
			w.isOpen && w.duplicateKeybindWindowObject != null && w.duplicateKeybindWindowObject.activeInHierarchy;

		protected override string Title(UIPauseWindow w) => UiText.Of(w.duplicateKeybindText);

		protected override Component CloseControl(UIPauseWindow w) => w.duplicateKeybindButton;

		protected override void Build(GraphBuilder b, UIPauseWindow w) {
			b.BeginStop("buttons");
			new ViewReader(b).Skip(w.duplicateKeybindText).Read(w.duplicateKeybindWindowObject.transform);
		}
	}
}
