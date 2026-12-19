namespace FarthestSight.Map {
	/// <summary>
	/// The game's pause and speeds, set as its own controls set them, and spoken.
	/// </summary>
	public static class GameClock {
		// A pause asked for and not yet answered: the frame it was asked, and the state before.
		private static int _pauseAsked = -1;
		private static bool _pausedBefore;

		// The game handles its pause signal within a frame or two; past this, nothing happened.
		private const int PauseWait = 10;

		/// <summary>Pause or resume as the bottom bar's button does: the game's pause signal,
		/// which the input state in force handles. Spoken once the game has answered.</summary>
		public static void TogglePause() {
			var game = Game.FfState.Manager;
			if (game?.inputManager == null) return;
			_pausedBefore = game.paused;
			_pauseAsked = UnityEngine.Time.frameCount;
			game.inputManager.TogglePause();
		}

		/// <summary>Per frame while the map is up: say the pause once the game has changed it.</summary>
		public static void Tick() {
			if (_pauseAsked < 0) return;
			var game = Game.FfState.Manager;
			if (game == null) { _pauseAsked = -1; return; }
			bool changed = game.paused != _pausedBefore;
			if (!changed && UnityEngine.Time.frameCount - _pauseAsked < PauseWait) return;
			_pauseAsked = -1;
			Tts.Speak(Loc.T(game.paused ? "map.time.paused" : "map.time.resumed"), interrupt: true);
		}

		/// <summary>Set the speed by its place in the game's list (0 is the slowest), as the game's
		/// speed keys do (<c>Input_Default</c> calls <c>TimeManager.SetTimeScale</c>), and say the
		/// speed now in force: the game refuses a speed beyond the highest the settings allow.</summary>
		public static void SetSpeed(int index) {
			var time = Game.FfState.Manager?.timeManager;
			if (time == null) return;
			if (index >= 0 && index < time.timeScales.Length) time.SetTimeScale((uint)index);
			Tts.Speak(Loc.T("map.time.speed", new { speed = time.GetTimeScale().ToString("0.#") }), interrupt: true);
		}

		internal static void Reset() => _pauseAsked = -1;
	}
}
