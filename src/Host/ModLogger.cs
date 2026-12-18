namespace FarthestSight {
	/// <summary>
	/// The mod's logger. Writes through MelonLoader, so lines land in MelonLoader/Latest.log and,
	/// in debug builds, in the dev server's /log ring.
	/// </summary>
	public sealed class ModLogger {
		private readonly MelonLoader.MelonLogger.Instance _source;

		public ModLogger(MelonLoader.MelonLogger.Instance source) { _source = source; }

		public void Log(string message) { _source.Msg(message); Tap("Info", message); }
		public void Warning(string message) { _source.Warning(message); Tap("Warning", message); }
		public void Error(string message) { _source.Error(message); Tap("Error", message); }

		private static void Tap(string level, string message) {
#if DEBUG
			Dev.DevServer.Instance.TapLog("[" + level + ":FarthestSight] " + message);
#endif
		}
	}
}
