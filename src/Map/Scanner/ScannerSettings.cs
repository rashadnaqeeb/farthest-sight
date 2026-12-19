using FarthestSight.Settings;

namespace FarthestSight.Map.Scanner {
	/// <summary>The scanner's settings (settings path <c>scanner.*</c>). All off by default.</summary>
	public static class ScannerSettings {
		private static BoolSetting _autoMove, _coordinates, _compass, _beep;
		private static IntSetting _beepRange;

		/// <summary>Every landing moves the cursor onto the entry.</summary>
		public static bool AutoMove => _autoMove != null && _autoMove.Value;
		/// <summary>Each entry is followed by its coordinates.</summary>
		public static bool Coordinates => _coordinates != null && _coordinates.Value;
		/// <summary>One distance and a compass point ("6 ne") instead of steps along the axes ("3 e, 3 n").</summary>
		public static bool CompassDirection => _compass != null && _compass.Value;
		/// <summary>A short tone on each entry: left or right by where it is, higher or lower by how far north.</summary>
		public static bool Beep => _beep != null && _beep.Value;
		/// <summary>The distance in cells at which the tone has faded to nothing.</summary>
		public static int BeepRange => _beepRange != null ? _beepRange.Value : 80;

		internal static void Register() {
			var category = new CategorySetting("scanner", "scanner.settings", localizationKey: "scanner.settings");
			_autoMove = new BoolSetting("auto_move", "scanner.settings.auto_move", false, "scanner.settings.auto_move");
			_coordinates = new BoolSetting("coordinates", "scanner.settings.coordinates", false, "scanner.settings.coordinates");
			_compass = new BoolSetting("compass", "scanner.settings.compass", false, "scanner.settings.compass");
			_beep = new BoolSetting("beep", "scanner.settings.beep", false, "scanner.settings.beep");
			_beepRange = new IntSetting("beep_range", "scanner.settings.beep_range", 80, 10, 300, 10, "scanner.settings.beep_range");
			_beepRange.VisibleWhen = () => Beep;
			category.Add(_autoMove).Add(_coordinates).Add(_compass).Add(_beep).Add(_beepRange);
			ModSettings.Root.Add(category);
		}

		internal static void Reset() {
			_autoMove = _coordinates = _compass = _beep = null;
			_beepRange = null;
		}
	}
}
