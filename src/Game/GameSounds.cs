using UnityEngine;

namespace FarthestSight.Game {
	/// <summary>
	/// The game's own interface sounds, played where the mod does a step the game would sound
	/// for. Played on the game's selection panel's audio source, so they go through the game's
	/// own mixer and volume. The game has no refusal sound: refusals are speech alone.
	/// </summary>
	public static class GameSounds {
		/// <summary>The tick the game plays as a building's outline moves a cell.</summary>
		public static void Grid() => Play(Assets?.gridMovement);

		/// <summary>The game's button click.</summary>
		public static void Click() => Play(Assets?.buttonClick01);

		/// <summary>The last clip played, for the test rig, which has no audio device.</summary>
		public static string LastPlayed { get; private set; }

		private static AudioAssetMap Assets => FfState.Manager?.assetMapManager?.audioAssetMap;

		private static void Play(AudioClip clip) {
			if (clip == null) return;
			var source = FfState.Manager?.uiManager?.objectSelection?.GetComponent<AudioSource>();
			if (source == null) return;
			source.PlayOneShot(clip);
			LastPlayed = clip.name;
		}
	}
}
