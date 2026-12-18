namespace FarthestSight.Screens.Start {
	/// <summary>The settlement's first moments: from the loading screen to placing the town centre.</summary>
	public static class StartRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new StartScenarioScreen());
		}

		public static void Tick() => LoadingWatch.Tick();

		public static void Dispose() => LoadingWatch.Reset();
	}

	/// <summary>
	/// The game's loading screen covers everything and has no controls, so no screen stands for
	/// it: its line (a tip, or the default text) is spoken once as it appears and again when it
	/// changes, queued behind whatever is speaking.
	/// </summary>
	internal static class LoadingWatch {
		private static string _said;

		public static void Tick() {
			var loading = UnitySingletonPersistent<UILoadingScreenManager>.Instance;
			if (loading == null || !Game.FfState.LoadingScreenUp) { _said = null; return; }
			string line = UI.Controls.UiText.Of(loading.debugText);
			if (string.IsNullOrWhiteSpace(line) || line == _said || !Known(line)) return;
			_said = line;
			Tts.Speak(line);
		}

		public static void Reset() => _said = null;

		// The line the game sets: a tip, or its default text. Until then the text object still
		// holds what the prefab was saved with (a row of glyphs that warms up a font).
		private static bool Known(string line) {
			string tip = Game.GameText.Get("LoadingScreen_Tip");
			string standard = Game.GameText.Get("LoadingScreen_DefaultText");
			return (tip != null && line.StartsWith(tip.Trim(), System.StringComparison.Ordinal))
				|| (standard != null && line.Trim() == standard.Trim());
		}
	}
}
