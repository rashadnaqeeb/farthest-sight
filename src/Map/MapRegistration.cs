namespace FarthestSight.Map {
	/// <summary>The settlement map: its screen, keys, settings and readout.</summary>
	internal static class MapRegistration {
		public static void RegisterInput() => SettlementMap.RegisterInput(); // first: it forgets the last load's map registrations

		public static void RegisterSettings() => MapSettings.Register();

		public static void RegisterScreens() {
			SettlementMap.RegisterScreens();
			var screen = new MapScreen();
			SettlementMap.Screen = screen;
			Screens.ScreenManager.Register(screen);
		}

		public static void Dispose() {
			SettlementMap.Reset();
			MapSettings.Reset();
		}
	}
}
