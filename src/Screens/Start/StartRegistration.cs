using UnityEngine;
using UnityEngine.UI;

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
	/// The game's loading screen, for a new map, a save and the way back to the menu. It covers
	/// everything and has no controls, so no screen stands for it. It shows a line of text (a tip, or
	/// the default text) and a progress bar, and nothing about what is being done. Both are spoken,
	/// queued:
	/// - the bar as the screen appears, after the game's word for loading;
	/// - the line as it appears, and again when it changes;
	/// - the bar's number alone when it has moved, at most every <see cref="Gap"/> seconds, since it
	///   goes in bursts. A bar that stands still is not said again (the owner's choice).
	/// </summary>
	internal static class LoadingWatch {
		private const float Gap = 3f;

		private static string _said;
		private static int _percent = -1;
		private static float _at;

		public static void Tick() {
			var loading = UnitySingletonPersistent<UILoadingScreenManager>.Instance;
			if (loading == null || !Game.FfState.LoadingScreenUp) { Reset(); return; }
			Progress(loading.progress);
			string line = UI.Controls.UiText.Of(loading.debugText);
			if (string.IsNullOrWhiteSpace(line) || line == _said || !Known(line)) return;
			_said = line;
			// The default text is the word the bar was just introduced with.
			if (IsDefault(line)) return;
			Tts.Speak(line);
			_at = Time.realtimeSinceStartup;
		}

		public static void Reset() {
			_said = null;
			_percent = -1;
		}

		private static void Progress(Slider bar) {
			bool first = _percent < 0;
			if (!first && Time.realtimeSinceStartup - _at < Gap) return;
			// Before it is started the bar can be hidden: then only the word is said.
			bool shown = bar != null && bar.gameObject.activeInHierarchy;
			// The figure the game gives the bar every frame: the bar's own is a frame behind as it appears.
			int percent = shown ? Mathf.RoundToInt(UnitySingletonPersistent<TimeSliceManager>.Instance.GetPercentageComplete() * 100f) : 0;
			if (!first && (!shown || percent == _percent)) return;
			string word = Game.GameText.Get("LoadingScreen_DefaultText");
			string value = shown ? Loc.T("common.value.percent", new { value = percent }) : null;
			Tts.Speak(first ? (word + " " + value).Trim() : value);
			_percent = percent;
			_at = Time.realtimeSinceStartup;
		}

		// The line the game sets: a tip, or its default text. Until then the text object still
		// holds what the prefab was saved with (a row of glyphs that warms up a font).
		private static bool Known(string line) {
			string tip = Game.GameText.Get("LoadingScreen_Tip");
			return IsDefault(line) || (tip != null && line.StartsWith(tip.Trim(), System.StringComparison.Ordinal));
		}

		private static bool IsDefault(string line) {
			string standard = Game.GameText.Get("LoadingScreen_DefaultText");
			return standard != null && line.Trim() == standard.Trim();
		}
	}
}
