using FarthestSight.Map;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Panels {
	/// <summary>
	/// The game's window for choosing one of several buildings (which barn takes livestock just
	/// bought): it shows one at a time, and turns the camera to it. The mod reads the one shown by
	/// name and place, with the window's own count ("Barn, 12, minus 4, 1/3"), as a stepper: Left
	/// and Right press the window's arrows.
	/// </summary>
	internal static class SelectObjectWindow {
		internal static void Steer(ViewReader reader, GraphBuilder b, UISelectGameObjectWindow window) {
			reader.Skip(window.titleText);
			var count = window.listIndexText;
			var arrows = count != null ? count.transform.parent?.parent?.Find("ArrowParent") : null;
			var left = arrows != null ? arrows.Find("Left Button") : null;
			var right = arrows != null ? arrows.Find("Right Button") : null;
			if (count == null || left == null || right == null) return;
			reader.Skip(arrows.gameObject);
			reader.At(count.transform.parent, () => b.Stepper(() => Shown(window), () => UiText.Of(count), left, right));
		}

		// The building shown now, by name and place.
		private static string Shown(UISelectGameObjectWindow window) {
			var list = window.gameObjectList;
			int index = window.gameObjectListIndex;
			if (list == null || index < 0 || index >= list.Count || list[index] == null) return null;
			var shown = list[index];
			var cell = MapGrid.CellOf(shown.transform.position);
			return Spoken.Join(SelectionNames.Of(shown), cell != null ? MapGrid.Coordinates(cell.Value) : null);
		}
	}
}
