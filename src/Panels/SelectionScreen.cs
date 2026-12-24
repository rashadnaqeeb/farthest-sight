using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Panels {
	/// <summary>
	/// The panel the game opens for what is selected on the map (<c>UISelectedObjectInfoWindow</c>
	/// and its kinds: a building, a build site, a villager, a resource, a crop field, a graveyard,
	/// ruins, a wagon, a raider). The window manager keeps one window per kind and opens the kind's
	/// window when a thing is selected; this screen follows whichever is open. The thing shown is
	/// the subject, so "next building" in the panel names the new one.
	///
	/// What is in it is read from the live window, in its order, with sections that a kind adds
	/// (<see cref="PanelSections"/>). Escape is the game's: it closes the most recent menu the panel
	/// opened, else lets go of the selection, which closes the panel.
	/// </summary>
	public sealed class SelectionScreen: ViewScreen<UISelectedObjectInfoWindow> {
		public override string Key => "panel.selection";
		public override int Layer => Layers.Panel;
		internal override bool RestartTurnsPage => true;

		// Not used: Resolve reads the open window every frame.
		protected override UISelectedObjectInfoWindow Locate() => null;

		// The open one of the manager's windows, else null. A dozen at most.
		protected override UISelectedObjectInfoWindow Resolve() => Open();

		internal static UISelectedObjectInfoWindow Open() {
			if (FfState.Scene != FfState.GameScene) return null;
			var windows = FfState.Manager?.uiManager?.windowManager?.windowInstances;
			if (windows == null) return null;
			foreach (var pair in windows) {
				var window = pair.Value;
				if (window != null && window.isOpen && window.targetObject != null) return window;
			}
			return null;
		}

		// Not while its work area is being moved: the game leaves the panel up under that, but the
		// work is on the map, which follows the area (Map.WorkAreaMode). The panel comes back after.
		protected override bool IsShown(UISelectedObjectInfoWindow view) =>
			view.isOpen && view.targetObject != null && view.gameObject.activeInHierarchy
			&& FfState.FindInputState<Input_MoveWorkArea>() == null;

		protected override object Subject(UISelectedObjectInfoWindow view) => view.targetObject;

		protected override string Title(UISelectedObjectInfoWindow view) => SelectionNames.Of(view.targetObject);

		protected override void Build(GraphBuilder b, UISelectedObjectInfoWindow view) => PanelSections.Build(b, view);

		// Escape is left to the game: the panel may have a menu of its own open.
		public override IEnumerable<ElementAction> GetActions() { yield break; }

		public override bool AllowsGameKey(KeyCode key) => key == KeyCode.Escape;
	}
}
