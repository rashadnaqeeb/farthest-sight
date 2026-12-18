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

		protected override UIStartScenarioWindow Locate() =>
			Game.FfState.Scene == Game.FfState.GameScene ? Object.FindObjectOfType<UIStartScenarioWindow>() : null;

		protected override bool IsShown(UIStartScenarioWindow window) =>
			window.gameObject.activeInHierarchy && (window.canvasGroup == null || window.canvasGroup.alpha > 0.5f);

		protected override string Title(UIStartScenarioWindow window) => UiText.Of(window.text);

		protected override void Build(GraphBuilder b, UIStartScenarioWindow window) {
			b.BeginStop("buttons");
			b.Button(window.confirmButton);
		}
	}
}
