using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Screens.Settlement {
	/// <summary>
	/// The game's tutorial messages (<c>UITutorialMessage</c>), which come up over the map and pause
	/// the game until confirmed. The message's title is the screen's name; then its text, the
	/// Confirm button and the toggle that turns tutorials off.
	/// Escape presses Confirm; the game takes either as closing the message.
	/// </summary>
	public sealed class TutorialScreen: ViewScreen<UITutorialMessage> {
		public override string Key => "settlement.tutorial";
		public override int Layer => Layers.Popup;

		protected override UITutorialMessage Locate() => Game.FfState.Manager?.hintManager?.tutorialMessage;

		protected override bool IsShown(UITutorialMessage box) => box.isShown && box.gameObject.activeInHierarchy;

		// One message follows another in the same box: each is a new screen to read.
		protected override object Subject(UITutorialMessage box) => box.tutorialScreenInstance;

		protected override string Title(UITutorialMessage box) => UiText.Of(TitleText(box));

		protected override Component CloseControl(UITutorialMessage box) => box.confirmButton;

		protected override bool ClosesApart(UITutorialMessage box, Component close) => false;

		protected override void Build(GraphBuilder b, UITutorialMessage box) {
			b.BeginStop("message");
			new ViewReader(b).Skip(TitleText(box)).Read(box.transform);
		}

		private static TMP_Text TitleText(UITutorialMessage box) {
			var screen = box.tutorialScreenInstance;
			if (screen == null) return null;
			foreach (var text in screen.GetComponentsInChildren<TMP_Text>(true))
				if (text.name == "Title Text") return text;
			return null;
		}
	}
}
