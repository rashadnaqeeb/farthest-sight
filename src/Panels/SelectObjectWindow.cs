using FarthestSight.Game;
using FarthestSight.Map;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Panels {
	/// <summary>
	/// The game's window for choosing one of several buildings (which barn takes livestock just
	/// bought): it shows one at a time, and turns the camera to it. The mod reads the one shown by
	/// name and place, with the window's own count ("Barn, 12, minus 4, 1/3"), as a stepper: Left
	/// and Right press the window's arrows. It comes first, before what the window says of it.
	///
	/// A barn is drawn as icons beside numbers; each number is said with the game's word for it:
	/// "Workers: 1/2", "Herd Size: 0/24", "Herd Status: Healthy", "Graze Status: Fodder Quality 40%".
	/// </summary>
	internal static class SelectObjectWindow {
		internal static void Steer(ViewReader reader, GraphBuilder b, UISelectGameObjectWindow window) {
			reader.Skip(window.titleText);
			reader.On<UISelectGameObjectWindow_BarnWidget>(barn => Barn(b, barn));
			var count = window.listIndexText;
			var arrows = count != null ? count.transform.parent?.parent?.Find("ArrowParent") : null;
			var left = arrows != null ? arrows.Find("Left Button") : null;
			var right = arrows != null ? arrows.Find("Right Button") : null;
			if (count == null || left == null || right == null) return;
			reader.Skip(arrows.gameObject, count.transform.parent.gameObject);
			var node = b.Stepper(() => Shown(window), () => UiText.Of(count), left, right);
			// A step shows another building: say which, not only the count.
			var counted = node.StateText;
			node.StateText = () => Spoken.Join(Shown(window), counted?.Invoke());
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

		private static void Barn(GraphBuilder b, UISelectGameObjectWindow_BarnWidget barn) {
			var reader = new ViewReader(b);
			// The workers' two numbers and the slash between them sit in a group the game gives a tooltip.
			var workers = barn.workersAvailableText != null ? barn.workersAvailableText.transform.parent?.parent : null;
			if (workers != null)
				reader.At(workers, () => Fact(b, workers, () => GameText.Get("UIFertilityHUD_Title_NumWorkers"),
					() => UiText.Of(barn.workersAvailableText) + "/" + UiText.Of(barn.workersAssignedText)));
			if (barn.herdCountText != null)
				reader.At(barn.herdCountText.transform.parent, () => Fact(b, barn.herdCountText,
					() => GameText.Get("UIWidget_LivestockControls_HerdSize"), () => UiText.Of(barn.herdCountText)));
			if (barn.healthSlider != null)
				reader.At(barn.healthSlider, () => Fact(b, barn.healthSlider,
					() => Label(barn.healthSlider, barn.healthText), () => UiText.Of(barn.healthText)));
			var fodder = barn.fertilitySlider;
			if (fodder != null)
				reader.At(fodder, () => Fact(b, fodder, () => Label(fodder, barn.fertilityText),
					() => UiText.Of(barn.fertilityText) + " " + Mathf.RoundToInt(fodder.normalizedValue * 100f) + "%"));
			reader.Read(barn.transform);
		}

		// A label the game draws beside its value inside the same object ("Herd Status:").
		private static string Label(Component group, Graphic value) {
			foreach (var text in group.GetComponentsInChildren<TMPro.TMP_Text>(false))
				if (text != value) return TextUtil.WithoutColon(UiText.Of(text));
			return null;
		}

		private static void Fact(GraphBuilder b, Component place, System.Func<string> label, System.Func<string> value) {
			if (!place.gameObject.activeInHierarchy) return;
			b.AddItem(ControlId.Referenced(place, "barn:" + place.GetInstanceID()),
				UI.GraphNodes.Text(() => Loc.T("tooltips.fact", new { label = label(), value = value() })));
		}
	}
}
