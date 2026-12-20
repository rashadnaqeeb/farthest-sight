namespace FarthestSight.Screens.Front {
	/// <summary>The main menu's controller, read live. Null outside the start scene.</summary>
	internal static class StartMenu {
		public static StartSceneManager Manager {
			get {
				var m = StartSceneManager.Instance;
				return m != null && Game.FfState.AtStart ? m : null;
			}
		}

		/// <summary>The menu has slid in and no game is starting.</summary>
		public static bool Ready {
			get {
				var m = Manager;
				return m != null && m.startState == StartSceneManager.StartSceneState.BEFORE_GAME_INITIALIZATION
					&& !Game.FfState.Loading
					&& m.mainPanel != null && m.mainPanel.activeInHierarchy
					&& m.mainMenuPivot != null && m.mainMenuPivot.gameObject.activeInHierarchy;
			}
		}

		/// <summary>The settings panel the player can be in: the main menu's, or the one under the
		/// game's menu in a settlement. Read from the object that holds it: a scene-wide search,
		/// asked twice a second while it finds nothing, costs a fifth of a second in a big town.</summary>
		public static UISettingsPanel SettingsPanel {
			get {
				var start = Manager;
				if (start != null) return start.settingsPanel;
				var pause = Game.FfState.Manager?.uiManager?.windowManager?.pauseWindow;
				return pause != null ? pause.settingsPanel : null;
			}
		}

		/// <summary>Which of the menu's panels is open.</summary>
		public static StartSceneManager.ActiveTab Tab => Manager != null ? Manager.currentTab : StartSceneManager.ActiveTab.NONE;

		/// <summary>The start scene's own confirmation box is up.</summary>
		public static bool Confirming {
			get {
				var m = Manager;
				return m != null && m.confirmationGroup != null && m.confirmationGroup.gameObject.activeInHierarchy;
			}
		}
	}
}
