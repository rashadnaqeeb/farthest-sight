using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Screens.Settlement {
	/// <summary>
	/// The game's one message box (<c>UIModalWindowManager</c>), used for every yes-or-no question
	/// and notice in a settlement: where to put the town centre, default controls, performance
	/// warnings, missing content. Its title and its question are the screen's name; then its
	/// buttons, and whatever else the game put in it.
	/// Escape presses its close button, which the game treats as No.
	/// </summary>
	public sealed class ModalScreen: ViewScreen<RectTransform> {
		public override string Key => "settlement.modal";
		public override int Layer => Layers.Popup + 10; // over the game's menu, which can raise it

		// The box is made once per scene and kept in a static of the game's.
		protected override RectTransform Locate() {
			var box = UIModalWindowManager.modalWindowInstance;
			return box != null ? box.transform as RectTransform : null;
		}

		protected override bool IsShown(RectTransform box) =>
			ReferenceEquals(box.gameObject, UIModalWindowManager.modalWindowInstance) && box.gameObject.activeInHierarchy;

		protected override string Title(RectTransform box) =>
			Spoken.Join(UiText.Of(Text(box, "TitlePanelText")), UiText.Of(Text(box, "DescriptionText")));

		protected override Component CloseControl(RectTransform box) {
			foreach (var name in new[] { "CloseButton", "NoButton", "YesButton" }) {
				var button = Button(box, name);
				if (button != null && GraphBuilderControls.Shown(button)) return button;
			}
			return null;
		}

		// The close button is an icon beside the answers, not one of them.
		protected override bool ClosesApart(RectTransform box, Component close) => close != null && close.name == "CloseButton";

		protected override void Build(GraphBuilder b, RectTransform box) {
			b.BeginStop("box");
			new ViewReader(b).Skip(Text(box, "TitlePanelText"), Text(box, "DescriptionText"), Button(box, "CloseButton")).Read(box);
		}

		private static TMP_Text Text(RectTransform box, string name) {
			foreach (var text in box.GetComponentsInChildren<TMP_Text>(true))
				if (text.name == name) return text;
			return null;
		}

		private static Button Button(RectTransform box, string name) {
			foreach (var button in box.GetComponentsInChildren<Button>(true))
				if (button.name == name) return button;
			return null;
		}
	}
}
