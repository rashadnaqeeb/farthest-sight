using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Screens.Front {
	/// <summary>
	/// The intro film before a new settlement. Its subtitles are spoken as they appear, unless the
	/// film's own voice says them: the game has one film, with one voice, in English. Escape goes
	/// through to the game, which skips the film.
	/// </summary>
	public sealed class CinematicScreen: ViewScreen<StartSceneManager> {
		private string _said;

		public override string Key => "front.cinematic";
		public override int Layer => Layers.Base;

		protected override StartSceneManager Locate() => StartMenu.Manager;
		protected override bool IsShown(StartSceneManager m) =>
			ReferenceEquals(m, StartMenu.Manager) && m.startState == StartSceneManager.StartSceneState.PLAYING_CINEMATIC;
		protected override string Title(StartSceneManager m) => Loc.T("front.cinematic.title");

		public override bool AllowsGameKey(KeyCode key) => key == KeyCode.Escape;
		public override IEnumerable<ElementAction> GetActions() { yield break; }

		public override void OnPush() => _said = null;

		public override void OnUpdate() {
			var m = StartMenu.Manager;
			string line = m != null ? UiText.Of(m.subtitlesText) : null;
			if (string.IsNullOrWhiteSpace(line) || line == _said) return;
			_said = line;
			if (Voiced(m)) return;
			Tts.Speak(line); // the film moves on by itself: queued, never interrupting
		}

		// Whether the film speaks the game's language, by the language its sound track is marked with,
		// and can be heard: the game plays it at its master volume.
		private static bool Voiced(StartSceneManager m) {
			var film = m.videoPlayer;
			if (film == null || film.clip == null || film.clip.audioTrackCount == 0) return false;
			if (film.GetDirectAudioVolume(0) < 0.001f) return false;
			string voice = film.clip.GetAudioLanguage(0), shown = GameText.LanguageCode;
			return !string.IsNullOrEmpty(voice) && !string.IsNullOrEmpty(shown)
				&& string.Equals(voice.Split('-')[0], shown.Split('-')[0], System.StringComparison.OrdinalIgnoreCase);
		}

		protected override void Build(GraphBuilder b, StartSceneManager m) { }
	}
}
