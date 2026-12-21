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
			foreach (var part in widget.widgetInstance.GetComponentsInChildren<UISubWidget>(false)) {
				// A site's icons are in one part with what it still needs, which the panel lists.
				if (!(part is UIBuildSiteSubWidget) && !part.GetType().Name.EndsWith("Alerts")) continue;
				foreach (var icon in part.GetComponentsInChildren<GenericTooltipDataProvider>(false)) {
					if (icon.GetComponentInParent<BuildSiteHUDUIResourceEntry>() != null) continue;
					string said = TooltipReader.DescriptionOf(icon, null);
					if (!string.IsNullOrWhiteSpace(said) && !alerts.Contains(said) && !Known(said)) alerts.Add(said);
				}
			}
			return alerts;
		}

		private static bool Known(string said) {
			foreach (string tag in SaidElsewhere)
				if (said == GameText.Get(tag)?.Trim()) return true;
			return false;
		}
	}
}
