using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.UI.Graph;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Tooltips;
using UnityEngine;

namespace FarthestSight.Panels {
	/// <summary>
	/// What is wrong with the thing whose panel is open: the game shows it only as icons floating
	/// over the thing on the map, each with a sentence as its tooltip ("Workers are unable to work:
	/// Missing Source Item(s): Iron, Coal"). They are the first lines of the panel, in the game's words
	/// and order, read from the live icons.
	/// </summary>
	internal static class Alerts {
		// Icons that say what the panel says itself, a line or two on: that it can be upgraded, that
		// there is room for workers, that its production or construction is switched off, that it is
		// prioritized.
		private static readonly string[] SaidElsewhere = {
			"UIWidget_CanUpgrade", "UIWidget_NoWorkers", "UIWidget_ProductionStopped", "UIWidget_BuildSite_Halted", "UIWidget_BuildSite_Prioritized",
		};

		internal static void Declare(GraphBuilder b, GameObject target) {
			int count = Of(target).Count;
			for (int i = 0; i < count; i++) {
				int at = i;
				b.Line("panel.alert:" + at, () => {
					var now = Of(target);
					return at < now.Count ? now[at] : null;
				});
			}
		}

		private static List<string> Of(GameObject target) {
			var alerts = new List<string>();
			if (target == null) return alerts;
			var widget = target.GetComponentInParent<WidgetController>()?.widgetParent;
			if (widget == null || widget.widgetInstance == null) return alerts;
			foreach (var part in widget.widgetInstance.GetComponentsInChildren<UISubWidget>(true)) {
				// A site's icons are in one part with what it still needs, which the panel lists.
				if (!(part is UIBuildSiteSubWidget) && !part.GetType().Name.EndsWith("Alerts")) continue;
				foreach (var icon in part.GetComponentsInChildren<GenericTooltipDataProvider>(true)) {
					if (!On(icon.transform, widget.widgetInstance.transform)) continue;
					if (icon.GetComponentInParent<BuildSiteHUDUIResourceEntry>(true) != null) continue;
					string said = Plain(TooltipReader.DescriptionOf(icon, null));
					if (!string.IsNullOrWhiteSpace(said) && !alerts.Contains(said) && !Known(said)) alerts.Add(said);
				}
			}
			return alerts;
		}

		// Whether the game shows this icon. It draws most of them itself and keeps their objects
		// switched off, all but on the building under the mouse: such an icon has a switch of its own.
		private static bool On(Transform icon, Transform widget) {
			for (var at = icon; at != null && at != widget; at = at.parent) {
				var drawn = at.GetComponent<DynamicSprite>();
				if (drawn != null ? drawn.objectIsDisabled : !at.gameObject.activeSelf) return false;
			}
			return true;
		}

		// Without a last line in brackets: "(click for more information)", of the icon itself.
		private static string Plain(string said) =>
			said == null ? null : System.Text.RegularExpressions.Regex.Replace(said, @"[\s,]*[(（][^()（）]*[)）][.。]?\s*$", "").Trim();

		private static bool Known(string said) {
			foreach (string tag in SaidElsewhere)
				if (said == GameText.Get(tag)?.Trim()) return true;
			// The names of a field's diseases: its panel lists them with their figures.
			string diseases = GameText.Get("UIWidget_CropField_Disease")?.Trim();
			return !string.IsNullOrEmpty(diseases) && said.StartsWith(diseases);
		}
	}
}
