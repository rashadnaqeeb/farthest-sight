using System.Collections.Generic;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using TMPro;
using UnityEngine;

namespace FarthestSight.Screens.Front {
	/// <summary>
	/// The credits, which scroll by on their own and close at the end. Each part of the credits
	/// is a group of its names. Escape goes through to the game, which closes them.
	/// </summary>
	public sealed class CreditsScreen: ViewScreen<StartSceneCredits> {
		public override string Key => "front.credits";
		public override int Layer => Layers.Panel;

		protected override StartSceneCredits Locate() => StartMenu.Manager != null ? Object.FindObjectOfType<StartSceneCredits>(true) : null;
		protected override bool IsShown(StartSceneCredits credits) => credits.gameObject.activeInHierarchy;
		protected override string Title(StartSceneCredits credits) => ControlLabels.Of(StartMenu.Manager?.creditsButton);

		// The credits close themselves on the game's own reading of Escape.
		public override bool AllowsGameKey(KeyCode key) => key == KeyCode.Escape;
		public override IEnumerable<ElementAction> GetActions() { yield break; }

		protected override void Build(GraphBuilder b, StartSceneCredits credits) {
			b.BeginStop("credits");
			// Names are bold, and what they did is not; the first line is the team's, over all of it.
			var first = credits.scrollerLayoutGroup.GetComponentInChildren<TMP_Text>(false);
			new ViewReader(b).Headings(text => text is TMP_Text line && line != first && (line.fontStyle & FontStyles.Bold) == 0)
				.Read(credits.scrollerLayoutGroup);
		}
	}
}
