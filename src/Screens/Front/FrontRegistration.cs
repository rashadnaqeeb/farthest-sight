namespace FarthestSight.Screens.Front {
	/// <summary>The screens before a game starts: the main menu and everything it opens.</summary>
	public static class FrontRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new MainMenuScreen());
			ScreenManager.Register(new SettingsScreen());
			ScreenManager.Register(new LoadGameScreen());
			ScreenManager.Register(new CreditsScreen());
			ScreenManager.Register(new NewSettlementScreen());
			ScreenManager.Register(new MapTypeScreen());
			ScreenManager.Register(new CustomSettingsScreen());
			ScreenManager.Register(new CinematicScreen());
			ScreenManager.Register(new ConfirmScreen());
			ScreenManager.Register(new NoticeScreen());
			ScreenManager.Register(new KeyClashScreen());
			ScreenManager.Register(new KeyRebindScreen());
		}
	}
}
