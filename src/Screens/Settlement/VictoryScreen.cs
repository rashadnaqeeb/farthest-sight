using FarthestSight.Game;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Screens.Settlement {
	/// <summary>
	/// The window a monument's victory opens (<c>UIVictory</c>): the game's line as the name
	/// ("You Have Attained A Civic Victory!"), the settlement's stats, each label with its value,
	/// then Continue and Return To Menu. The game pauses under it and takes Escape for nothing.
	/// </summary>
	public sealed class VictoryScreen: ViewScreen<UIVictory> {
		public override string Key => "settlement.victory";
		internal override bool SoundsAsWindow => false; // the game has its own
		public override int Layer => Layers.Popup + 20; // over everything the settlement had open

		// The window lives in the settlement's scene from the start, hidden until a victory, on the
		// game's root canvas.
		protected override UIVictory Locate() =>
			FfState.Scene == FfState.GameScene ? FfState.RootWindow<UIVictory>() : null;

		protected override bool IsShown(UIVictory view) {
			var canvas = view.group != null ? view.group.GetComponent<Canvas>() : null;
			return view.enabled && canvas != null && canvas.enabled;
		}

		protected override string Title(UIVictory view) => UiText.Of(view.gameOverText);

		protected override void Build(GraphBuilder b, UIVictory view) {
			b.BeginStop("victory");
			var reader = new ViewReader(b).Skip(view.gameOverText);
			var stats = view.statYear != null ? view.statYear.transform.parent : null;
			if (stats != null && stats.parent != null)
				foreach (Transform row in stats.parent)
					reader.At(row, () => b.Line(row));
			reader.Read(view.group.transform);
		}
	}
}
