using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Screens.Settlement {
	/// <summary>
	/// The window that ends a settlement whose people have all died (<c>UIGameOver</c>): the game's
	/// line as the name, then the settlement's stats, each label with its value ("Year: 3"), and
	/// the buttons (return to menu, reroll, restart). The game takes Escape for nothing here.
	/// </summary>
	public sealed class GameOverScreen: ViewScreen<UIGameOver> {
		public override string Key => "settlement.gameover";
		internal override bool SoundsAsWindow => false; // the game has its own
		public override int Layer => Layers.Popup + 20; // over everything the settlement had open

		// The window lives in the settlement's scene from the start, hidden until the end, on the
		// game's root canvas.
		protected override UIGameOver Locate() =>
			Game.FfState.Scene == Game.FfState.GameScene ? Game.FfState.RootWindow<UIGameOver>() : null;

		protected override bool IsShown(UIGameOver view) {
			var canvas = view.group != null ? view.group.GetComponent<Canvas>() : null;
			return view.enabled && canvas != null && canvas.enabled;
		}

		protected override string Title(UIGameOver view) => UiText.Of(view.gameOverText);

		protected override void Build(GraphBuilder b, UIGameOver view) {
			b.BeginStop("gameover");
			var reader = new ViewReader(b).Skip(view.gameOverText);
			var stats = view.statYear != null ? view.statYear.transform.parent : null;
			if (stats != null && stats.parent != null)
				foreach (Transform row in stats.parent)
					reader.At(row, () => b.Line(row));
			reader.Read(view.group.transform);
		}
	}
}
