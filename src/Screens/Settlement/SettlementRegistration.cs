namespace FarthestSight.Screens.Settlement {
	/// <summary>The game's own windows in a settlement that are not the map: its message box and its menu.</summary>
	public static class SettlementRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new ModalScreen());
			ScreenManager.Register(new TutorialScreen());
			ScreenManager.Register(new GameOverScreen());
			ScreenManager.Register(new BuildMenuScreen());
			ScreenManager.Register(new PauseMenuScreen());
			ScreenManager.Register(new PauseKeyRebindScreen());
			ScreenManager.Register(new PauseKeyClashScreen());
		}
	}
}
