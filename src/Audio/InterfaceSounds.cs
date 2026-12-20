using System;

namespace FarthestSight.Audio {
	/// <summary>
	/// The mod's own sounds for moving through its menus, where the game has none: the files in
	/// assets/sounds/interface. Credits are in licenses/SOUNDS.txt.
	/// </summary>
	internal static class InterfaceSounds {
		private static readonly WavSounds _sounds = new WavSounds("interface", Cues.Interface, "FarthestSight.InterfaceSounds");

#if DEBUG
		/// <summary>The sound last played, for the dev server (the rig cannot hear).</summary>
		public static string LastPlayed => _sounds.LastPlayed;
#endif

		/// <summary>The move went round from one end of a list to the other.</summary>
		public static void Wrap() => Play("menu-wrap");

		private static void Play(string sound) {
			try {
				_sounds.Play(sound, 1f);
			} catch (Exception e) {
				LogOnce.Error("[interface sounds]", e);
			}
		}

		public static void Reset() => _sounds.Reset();
	}
}
