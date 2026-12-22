namespace FarthestSight.Map {
	/// <summary>The settlement map: its screen, keys, settings and readout.</summary>
	internal static class MapRegistration {
		public static void RegisterInput() {
			SettlementMap.RegisterInput(); // first: it forgets the last load's map registrations
			Placement.RegisterInput();
			Scanner.MapScanner.Instance.RegisterInput();
			Scanner.Bookmarks.RegisterInput();
			Ruler.RegisterInput();
			Hud.TopBar.RegisterInput();
		}

		public static void RegisterSettings() {
			MapSettings.Register();
			Scanner.ScannerSettings.Register();
		}

		public static void RegisterScreens() {
			GamePointer.Install();
			SettlementMap.RegisterScreens();
			Placement.RegisterScreens();
			Coverage.RegisterPieces();
			Hud.TopBar.RegisterHud();
			Hud.ObjectivesHud.RegisterHud();
			Hud.Waiting.RegisterHud();
			Hud.BottomBars.RegisterHud();
			Screens.ScreenManager.Register(new Hud.TopBarWindowScreen());
			Screens.ScreenManager.Register(new Hud.DifficultyWindowScreen());
			Screens.ScreenManager.Register(new Hud.WaitingPopupScreen());
			var screen = new MapScreen();
			SettlementMap.Screen = screen;
			Screens.ScreenManager.Register(screen);
		}

		/// <summary>Every frame, before the screens: modes that follow the game's state.</summary>
		public static void Tick() {
			Placement.Tick();
		}

		public static void Dispose() {
			SettlementMap.Reset();
			GamePointer.Dispose();
			MapSettings.Reset();
			Scanner.ScanBeep.Dispose();
			MapTones.Dispose();
			Scanner.ScannerSettings.Reset();
			Scanner.MapScanner.Instance.Reset();
			Ruler.Reset();
		}
	}
}
