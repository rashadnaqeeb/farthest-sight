using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Screens.Start {
	/// <summary>
	/// The message at the start of a new settlement, when the scouts have found a place: its text
	/// and the button that goes on to placing the town centre.
	/// </summary>
	public sealed class StartScenarioScreen: ViewScreen<UIStartScenarioWindow> {
		public override string Key => "start.scenario";
		public override int Layer => Layers.Popup;

		// The game puts the window straight under its window canvas and holds it nowhere else. Only
		// that canvas's own children are looked at: a scene-wide search, made twice a second for
		// the whole game once the window is gone, costs a fifth of a second in a big town.
		protected override UIStartScenarioWindow Locate() {
			if (Game.FfState.Scene != Game.FfState.GameScene) return null;
			var canvas = Game.FfState.Manager?.uiManager?.windowCanvas;
			if (canvas == null) return null;
			var root = canvas.transform;
			for (int i = 0; i < root.childCount; i++) {
				var window = root.GetChild(i).GetComponent<UIStartScenarioWindow>();
				if (window != null) return window;
			}
			return null;
		}

		protected override bool IsShown(UIStartScenarioWindow window) =>
			window.gameObject.activeInHierarchy && (window.canvasGroup == null || window.canvasGroup.alpha > 0.5f);

		protected override string Title(UIStartScenarioWindow window) => UiText.Of(window.text);

		protected override void Build(GraphBuilder b, UIStartScenarioWindow window) {
			b.BeginStop("buttons");
			b.Button(window.confirmButton);
		}
	}
}
