using System;
using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Screens.Front {
	/// <summary>
	/// The intro film before a new settlement, with an audio description: what it shows, a line at a
	/// time, each at its moment in the film. The opening line stands for the screen's name.
	///
	/// Its subtitles are spoken as they appear, unless the film's own voice says them: the game has
	/// one film, with one voice, in English. Escape goes through to the game, which skips the film.
	/// </summary>
	public sealed class CinematicScreen: ViewScreen<StartSceneManager> {
		// The description, by seconds into the film (the owner's words and times).
		private static readonly (double at, Func<string> line)[] Described = {
			(1.40, () => Loc.T("front.cinematic.washing")),
			(12.29, () => Loc.T("front.cinematic.speaker")),
			(21.47, () => Loc.T("front.cinematic.crumbs")),
			(29.09, () => Loc.T("front.cinematic.feast")),
			(37.43, () => Loc.T("front.cinematic.raid")),
			(52.95, () => Loc.T("front.cinematic.wagon")),
			(59.41, () => Loc.T("front.cinematic.grave")),
			(70.50, () => Loc.T("front.cinematic.woods")),
			(74.00, () => Loc.T("front.cinematic.cliff")),
			(77.50, () => Loc.T("front.cinematic.valley")),
			(83.00, () => Loc.T("front.cinematic.fade")),
		};

		private string _said;
		private int _described; // how many of the lines have been spoken

		public override string Key => "front.cinematic";
		public override int Layer => Layers.Base;

		protected override StartSceneManager Locate() => StartMenu.Manager;
		protected override bool IsShown(StartSceneManager m) =>
			ReferenceEquals(m, StartMenu.Manager) && m.startState == StartSceneManager.StartSceneState.PLAYING_CINEMATIC;
		protected override string Title(StartSceneManager m) => Loc.T("front.cinematic.opening");

		public override bool AllowsGameKey(KeyCode key) => key == KeyCode.Escape;
		public override IEnumerable<ElementAction> GetActions() { yield break; }

		public override void OnPush() {
			_said = null;
			_described = 0;
		}

		// Skipped with Escape: what was still to be said about it goes with it.
		public override void OnPop() {
			if (_described < Described.Length) Tts.Stop();
		}

		public override void OnUpdate() {
			var m = StartMenu.Manager;
			Describe(m != null ? m.videoPlayer : null);
			string line = m != null ? UiText.Of(m.subtitlesText) : null;
			if (string.IsNullOrWhiteSpace(line) || line == _said) return;
			_said = line;
			if (Voiced(m)) return;
			Tts.Speak(line); // the film moves on by itself: queued, never interrupting
		}

		// By the frame on the screen, not a clock of the mod's: the film takes a moment to start, and
		// may stall. Before its first frame there is no time to go by.
		private void Describe(UnityEngine.Video.VideoPlayer film) {
			if (film == null || !film.isPlaying || film.frame < 0) return;
			while (_described < Described.Length && film.time >= Described[_described].at)
				Tts.Speak(Described[_described++].line());
		}

		// Whether the film speaks the game's language, by the language its sound track is marked with,
		// and can be heard: the game plays it at its master volume.
		private static bool Voiced(StartSceneManager m) {
			var film = m.videoPlayer;
			if (film == null || film.clip == null || film.clip.audioTrackCount == 0) return false;
			if (film.GetDirectAudioVolume(0) < 0.001f) return false;
			string voice = film.clip.GetAudioLanguage(0), shown = GameText.LanguageCode;
			return !string.IsNullOrEmpty(voice) && !string.IsNullOrEmpty(shown)
				&& string.Equals(voice.Split('-')[0], shown.Split('-')[0], StringComparison.OrdinalIgnoreCase);
		}

		protected override void Build(GraphBuilder b, StartSceneManager m) { }
	}
}
