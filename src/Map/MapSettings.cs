using FarthestSight.Settings;

namespace FarthestSight.Map {
	/// <summary>The player's map settings.</summary>
	public static class MapSettings {
		private static BoolSetting _coordinates;
		private static BoolSetting _longDirections;
		private static BoolSetting _footsteps;
		private static IntSetting _footstepVolume;
		private static BoolSetting _heightTone;
		private static BoolSetting _warnings;

		/// <summary>The glide up or down when a step changes height.</summary>
		public static bool HeightTone => _heightTone == null || _heightTone.Value;

		/// <summary>The thud on unwalkable land and the buzz on steep ground.</summary>
		public static bool Warnings => _warnings == null || _warnings.Value;

		/// <summary>Whether every cell readout ends with its coordinates.</summary>
		public static bool Coordinates => _coordinates == null || _coordinates.Value;

		/// <summary>Whether directions are said in full ("3 east") rather than short ("3 e").</summary>
		public static bool LongDirections => _longDirections != null && _longDirections.Value;

		/// <summary>Whether the cursor plays a footstep on each move.</summary>
		public static bool Footsteps => _footsteps == null || _footsteps.Value;

		/// <summary>The footsteps' volume, 0 to 100. At 50 they play as the files are; 100 is
		/// twice as loud.</summary>
		public static int FootstepVolume => _footstepVolume != null ? _footstepVolume.Value : 50;

		internal static void Register() {
			var category = new CategorySetting("map", "map.settings", localizationKey: "map.settings");
			_coordinates = new BoolSetting("coordinates", "map.settings.coordinates", true, "map.settings.coordinates");
			_longDirections = new BoolSetting("longDirections", "map.settings.longDirections", false, "map.settings.longDirections");
			_footsteps = new BoolSetting("footsteps", "map.settings.footsteps", true, "map.settings.footsteps");
			_footstepVolume = new IntSetting("footstepVolume", "map.settings.footstepVolume", 50, 0, 100, 5, "map.settings.footstepVolume");
			_footstepVolume.VisibleWhen = () => Footsteps;
			_heightTone = new BoolSetting("heightTone", "map.settings.heightTone", true, "map.settings.heightTone");
			_warnings = new BoolSetting("warnings", "map.settings.warnings", true, "map.settings.warnings");
			category.Add(_coordinates);
			category.Add(_longDirections);
			category.Add(_footsteps);
			category.Add(_footstepVolume);
			category.Add(_heightTone);
			category.Add(_warnings);
			ModSettings.Root.Add(category);
		}

		internal static void Reset() {
			_coordinates = null;
			_longDirections = null;
			_footsteps = null;
			_footstepVolume = null;
			_heightTone = null;
			_warnings = null;
		}
	}
}
