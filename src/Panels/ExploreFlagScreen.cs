using System;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Panels {
	/// <summary>
	/// A flag's panel: an exploration point's or a combat flag's. A flag is not shown in the
	/// selection panel but in a window of its own, which the flag makes when it is selected
	/// (<c>FlagResource</c>'s <c>UIInfoWindow</c>): the flag's name, the game's text, and its buttons
	/// (Move, Remove and Remove All; a combat flag's Return to Barracks, Move Flag, Clear All Flags,
	/// Select Units, Disband Company), read in order. Move hands over to the map's flag mode.
	/// Escape presses the window's close button.
	/// </summary>
	internal sealed class ExploreFlagScreen: ViewScreen<UIExploreFlagWindow> {
		public override string Key => "panel.exploreflag";
		public override int Layer => Layers.Panel + 2;

		private static GameManager Game => FfState.Manager;

		private static FlagResource Selected {
			get {
				var selected = Game != null && Game.inputManager != null ? Game.inputManager.selectedObject : null;
				return selected != null ? selected.GetComponent<FlagResource>() : null;
			}
		}

		protected override UIExploreFlagWindow Locate() => null;

		// The selected flag's window, read every frame: the game makes one per flag.
		protected override UIExploreFlagWindow Resolve() {
			if (FfState.Scene != FfState.GameScene) return null;
			var flag = Selected;
			var info = flag != null ? flag.infoWindow : null;
			return info != null && info.window != null ? info.window.GetComponentInChildren<UIExploreFlagWindow>() : null;
		}

		protected override bool IsShown(UIExploreFlagWindow view) => view.isOpen && view.gameObject.activeInHierarchy;

		protected override object Subject(UIExploreFlagWindow view) => Selected;

		protected override string Title(UIExploreFlagWindow view) => GameNames.OfThing(Selected);

		protected override Component CloseControl(UIExploreFlagWindow view) {
			foreach (var button in view.GetComponentsInChildren<Button>(false))
				if (button.name == "Exit Button") return button;
			return null;
		}

		protected override void Build(GraphBuilder b, UIExploreFlagWindow view) {
			b.BeginStop("panel");
			var reader = new ViewReader(b);
			var close = CloseControl(view);
			if (close != null) reader.Skip(close);
			// The title is the screen's name.
			if (view.hiResObjs != null && view.hiResObjs.titleText != null) reader.Skip(view.hiResObjs.titleText);
			// A combat flag's Select Units: what it selected, as the mod's own selecting says it.
			var select = view.hiResObjs != null && view.hiResObjs.selectAllButtonObj != null ? view.hiResObjs.selectAllButtonObj.GetComponentInChildren<Button>(true) : null;
			if (select != null) reader.Use(select, ControlNodes.Button(select).WithResult(() =>
				Combat.Units.Describe(Combat.Units.Selected()) ?? Loc.T("combat.selection.none")));
			reader.Read(view.transform);
		}
	}
}
