using System.Collections.Generic;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Screens.Front {
	/// <summary>
	/// The intro film before a new settlement. Its subtitles are spoken as they appear. Escape goes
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
			Tts.Speak(line); // the film moves on by itself: queued, never interrupting
		}

		protected override void Build(GraphBuilder b, StartSceneManager m) { }
	}
}
