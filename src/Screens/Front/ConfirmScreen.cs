using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Screens.Front {
	/// <summary>
	/// The main menu's confirmation box: quit, load or delete a save, missing mods, performance
	/// warnings. Its text is the title; then the save it is about, when it shows one, and its
	/// buttons. Escape presses Cancel, or Confirm when the box has only that.
	/// </summary>
	public sealed class ConfirmScreen: ViewScreen<StartSceneManager> {
		public override string Key => "front.confirm";
		public override int Layer => Layers.Popup;

		protected override StartSceneManager Locate() => StartMenu.Manager;
		protected override bool IsShown(StartSceneManager m) => ReferenceEquals(m, StartMenu.Manager) && StartMenu.Confirming;
		protected override string Title(StartSceneManager m) => UiText.Of(m.confirmationText);

		protected override Component CloseControl(StartSceneManager m) =>
			GraphBuilderControls.Shown(m.cancelButton) ? m.cancelButton : m.confirmButton;

		protected override void Build(GraphBuilder b, StartSceneManager m) {
			b.BeginStop("box");
			// The save the box is about is a copy of its row, a dead button: read it as a line.
			new ViewReader(b).Skip(m.confirmationText)
				.On<UISavedGameWidget>(save => b.AddItem(ControlId.Referenced(save, "confirm:save"),
					GraphNodes.Text(() => Spoken.Join(LoadGameScreen.Name(save), LoadGameScreen.Facts(save)))))
				.Read(m.confirmationGroup.transform);
		}
	}

	/// <summary>
	/// The main menu's one-off notices, each a text and one button: mods were updated, the save
	/// folder is being moved, key bindings were reset.
	/// </summary>
	public sealed class NoticeScreen: ViewScreen<StartSceneManager> {
		public override string Key => "front.notice";
		public override int Layer => Layers.Popup + 1;

		protected override StartSceneManager Locate() => StartMenu.Manager;
		protected override bool IsShown(StartSceneManager m) => ReferenceEquals(m, StartMenu.Manager) && Shown(m) != null;

		private static CanvasGroup Shown(StartSceneManager m) {
			foreach (var group in new[] { m.movingSavedGamesGroup, m.keybindResetGroup, m.modsUpdatedGroup })
				if (group != null && group.gameObject.activeInHierarchy && group.alpha > 0.01f) return group;
			return null;
		}

		protected override Component CloseControl(StartSceneManager m) {
			var group = Shown(m);
			if (group == m.movingSavedGamesGroup) return m.movingSavedGamesConfirmButton;
			if (group == m.keybindResetGroup) return m.keybindResetConfirmButton;
			if (group == m.modsUpdatedGroup) return m.modsUpdatedButton01;
			return null;
		}

		protected override void Build(GraphBuilder b, StartSceneManager m) {
			var group = Shown(m);
			if (group == null) return;
			b.BeginStop("notice");
			new ViewReader(b).Read(group.transform);
		}
	}
}
