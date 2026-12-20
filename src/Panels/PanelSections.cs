using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using FarthestSight.UI.Tooltips;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Panels {
	/// <summary>
	/// What a selection panel contains: the window read in its own order by the generic reader,
	/// with the parts it cannot read alone declared here.
	///
	/// - A workshop's recipes: the game lays them out in columns (what is made, from what, the
	///   work rate); each recipe is one line here, "Meat 30, Pelts 2 from Carcasses 1, Work Rate:
	///   80%", and a slider where the game lets the player set the share of each.
	/// - An item icon: its name and its count.
	/// - A worker or resident: their name and what they are doing; Enter selects them, as the
	///   game's click does.
	/// </summary>
	internal static class PanelSections {
		internal static void Build(GraphBuilder b, UISelectedObjectInfoWindow view) {
			b.BeginStop("panel");
			var reader = Reader(b);
			// A building's panel: each of the game's folding sections is a Tab stop of its own,
			// its header first.
			if (view is UIBuildingInfoWindow_New building)
				foreach (var (key, part) in Sections(building)) {
					if (part == null) continue;
					var root = part.transform;
					reader.At(root, () => {
						b.BeginStop(key);
						var inside = Reader(b);
						Upgrades(b, inside, root);
						inside.Read(root);
					});
				}
			if (view is UICropInfoWindowGameLayer) {
				CropRows(b, reader, view.transform);
				CropRotation.Declare(b, reader, view.transform);
			}
			Upgrades(b, reader, view.transform);
			reader.Read(view.transform);
			// A service building: the homes it reaches.
			if (view is UIBuildingInfoWindow_New && view.targetObject != null) {
				var target = view.targetObject.GetComponent<Building>();
				// Back in the panel's own stop, after the folding sections' stops.
				if (target != null) b.BeginStop("panel").Line("panel.coverage", () => Map.Coverage.Panel(target));
			}
		}

		// An upgrade's requirements, cost and bonuses: each column's heading said with its rows
		// ("Upgrade Cost, 10 Wood Planks"), not as a line of its own.
		internal static void Upgrades(GraphBuilder b, ViewReader reader, Transform window) {
			foreach (var panel in window.GetComponentsInChildren<UIBuildingProgressionSimple>(false))
				foreach (var part in new[] { panel.upgradeReqsParent, panel.upgradeMaterialsParent, panel.upgradeBonusParent }) {
					if (part == null) continue;
					var column = part.transform;
					var title = Title(column);
					if (title == null) continue;
					// The heading is said on entering its rows, so each row is heard with it.
					reader.At(column, () => {
						b.PushContext(TextUtil.WithoutColon(UiText.Of(title)), positions: false);
						Reader(b).Skip(title).Read(column);
						b.PopContext();
					});
				}
		}

		// A column's heading: its first text that ends in a colon ("Upgrade Cost:"), directly under
		// it or in a backing just under it (the town centre's "Cost:").
		private static TMPro.TMP_Text Title(Transform column) {
			for (int i = 0; i < column.childCount; i++) {
				var child = column.GetChild(i);
				if (!child.gameObject.activeSelf) continue;
				if (IsTitle(child)) return child.GetComponent<TMPro.TMP_Text>();
				for (int j = 0; j < child.childCount; j++)
					if (IsTitle(child.GetChild(j))) return child.GetChild(j).GetComponent<TMPro.TMP_Text>();
			}
			return null;
		}

		private static bool IsTitle(Transform t) {
			var text = t.GetComponent<TMPro.TMP_Text>();
			return text != null && t.gameObject.activeSelf && (UiText.Of(text) ?? "").TrimEnd().EndsWith(":");
		}

		// A crop field's yield factors are rows of a percentage, then a bar holding its name: one
		// line each, name first, with the row's tooltip (its effect on the yield) on Space.
		private static void CropRows(GraphBuilder b, ViewReader reader, Transform window) {
			foreach (var bar in window.GetComponentsInChildren<Slider>(false)) {
				if (bar.interactable) continue;
				var row = bar.transform.parent;
				if (row == null || row.GetComponentsInChildren<Slider>(false).Length != 1) continue;
				var tip = row.GetComponentInChildren<GenericTooltipDataProvider>(false);
				var label = UiText.First(bar);
				if (label == null) continue;
				reader.At(row, () => {
					var node = b.Line(row, () => {
						string name = UiText.Of(label);
						string rest = null;
						UiText.Under(row, _texts);
						foreach (var text in _texts)
							if (text != label && GraphBuilderControls.Shown(text) && !string.IsNullOrWhiteSpace(UiText.Of(text))) { rest = UiText.Of(text); break; }
						return Spoken.Join(name, rest);
					});
					if (tip != null) node.WithDetails(Details.OfControl(tip));
				});
			}
		}

		private static readonly List<Graphic> _texts = new List<Graphic>();

		private static IEnumerable<(string key, GameObject part)> Sections(UIBuildingInfoWindow_New w) {
			yield return ("occupancy", w.collapsibleParent_occupancy);
			yield return ("efficiency", w.collapsibleParent_efficiency);
			yield return ("misc", w.collapsibleParent_misc);
			yield return ("storage", w.collapsibleParent_storage);
			yield return ("yearly", w.collapsibleParent_yearlyProduction);
		}

		internal static ViewReader Reader(GraphBuilder b) => new ViewReader(b)
			.On<UIBuildingInfoWindowSubWidgetManufacturingSliders>(widget => Recipes(b, widget))
			.On<UIBuildingInfoWindowSubWidgetManufactureItemIcon>(icon => {
				if (icon.button != null) b.Button(icon.button, () => ItemIcon(icon));
				else b.Line(icon, () => ItemIcon(icon));
			})
			.On<UIVillagerWindowResident>(row => Resident(b, row))
			.On<UIBuildingInfoWidgetCompostYard>(widget => Compost(b, widget));

		// ---- a compost yard ----

		// The piles under their heading, a line each ("Compost Pile Status, Empty 0%"); the
		// Auto-Compost choice named by its switch, and shown only while the switch is on, as the
		// game shows it.
		private static void Compost(GraphBuilder b, UIBuildingInfoWidgetCompostYard widget) {
			var inside = new ViewReader(b).On<UIBuildingInfoWidgetCompostPile>(pile => b.Line(pile, () => Spoken.Join(
				pile.statusText != null && pile.statusText.gameObject.activeInHierarchy ? UiText.Of(pile.statusText) : null,
				UiText.Of(pile.valueText))));
			// A lone colon beside the switch: the switch's tooltip is its name.
			foreach (var text in widget.GetComponentsInChildren<UnityEngine.UI.Graphic>(false))
				if ((text is TMPro.TMP_Text || text is UnityEngine.UI.Text) && UiText.Of(text)?.Trim() == ":") inside.Skip(text);
			var toggle = widget.autoCompostToggle;
			var dropdown = widget.autoCompostDropdown;
			if (dropdown != null) {
				if (widget.compostDropdownGroup != null && widget.compostDropdownGroup.alpha < 0.05f) inside.Skip(dropdown);
				else inside.Use(dropdown, ControlNodes.Dropdown(dropdown, () => toggle != null ? ControlLabels.Of(toggle) : null));
			}
			var piles = widget.compostPileWidgetLayout != null ? widget.compostPileWidgetLayout.transform : null;
			if (piles != null && piles.parent != null) {
				TMPro.TMP_Text title = null;
				foreach (var text in piles.parent.GetComponentsInChildren<TMPro.TMP_Text>(false))
					if (!text.transform.IsChildOf(piles) && UiText.Of(text)?.TrimEnd().EndsWith(":") == true) { title = text; break; }
				if (title != null) {
					inside.Skip(title);
					var heading = title;
					inside.At(piles, () => {
						b.PushContext(TextUtil.WithoutColon(UiText.Of(heading)), positions: false);
						for (int i = 0; i < piles.childCount; i++) inside.Read(piles.GetChild(i));
						b.PopContext();
					});
				}
			}
			for (int i = 0; i < widget.transform.childCount; i++) inside.Read(widget.transform.GetChild(i));
		}

		// ---- recipes ----

		private static void Recipes(GraphBuilder b, UIBuildingInfoWindowSubWidgetManufacturingSliders widget) {
			for (int i = 0; i < widget.manuDefEntries.Count; i++) {
				int index = i;
				var entry = widget.manuDefEntries[i];
				if (entry.producedItemsRow == null) continue;
				System.Func<string> label = () => {
					if (index >= widget.manuDefEntries.Count) return null;
					return Recipe(widget.manuDefEntries[index]);
				};
				var slider = entry.sliderWidget != null ? entry.sliderWidget.slider : null;
				if (slider != null && slider.gameObject.activeInHierarchy)
					b.Slider(slider, label, () => UiText.Of(entry.sliderWidget.numBatchesText));
				else
					b.Line(entry.producedItemsRow.transform, label);
			}
			if (widget.productionHaltedObj != null && widget.productionHaltedObj.activeInHierarchy)
				b.Line(widget.productionHaltedObj.transform, () => GameText.Get("ResourcesWindow_ProductionDetails_Status_Halted"));
		}

		private static string Recipe(UIBuildingInfoWindowSubWidgetManufacturingSliders.ManuDefEntry entry) {
			string made = Icons(entry.producedItemWidgets);
			string from = Icons(entry.sourceItemWidgets);
			string rate = entry.workRateImage != null ? TooltipSources.FirstRow(entry.workRateImage.GetComponent<GenericTooltipDataProvider>()).name : null;
			string recipe = from != null ? Loc.T("panels.recipe", new { made, from }) : made;
			return Spoken.Join(recipe, rate);
		}

		private static string Icons(List<UIBuildingInfoWindowSubWidgetManufactureItemIcon> icons) {
			if (icons == null) return null;
			var parts = new List<string>();
			foreach (var icon in icons)
				if (icon != null && icon.gameObject.activeInHierarchy) {
					string said = ItemIcon(icon);
					if (!string.IsNullOrEmpty(said)) parts.Add(said);
				}
			return parts.Count == 0 ? null : string.Join(", ", parts);
		}

		private static string ItemIcon(UIBuildingInfoWindowSubWidgetManufactureItemIcon icon) {
			string name = ItemNames.Of(icon.currentItem) ?? TooltipSources.FirstRow(icon.tooltipProvider).name;
			string count = icon.itemCountText != null && icon.itemCountText.gameObject.activeInHierarchy ? UiText.Of(icon.itemCountText) : null;
			string halted = icon.stoppedProductionObj != null && icon.stoppedProductionObj.activeInHierarchy
				? GameText.Get("ResourcesWindow_ProductionDetails_Status_Halted") : null;
			string named = name != null && count != null ? name + " " + count : name ?? count;
			return Spoken.Join(named, halted);
		}

		// ---- workers and residents ----

		private static void Resident(GraphBuilder b, UIVillagerWindowResident row) {
			System.Func<string> label = () => Spoken.Join(
				UiText.Of(row.residentValueText),
				row.residentStatusText != null && row.residentStatusText.gameObject.activeInHierarchy ? UiText.Of(row.residentStatusText) : null,
				row.productionHaltedImage != null && row.productionHaltedImage.gameObject.activeInHierarchy ? GameText.Get("ResourcesWindow_ProductionDetails_Status_Halted") : null);
			if (row.fillVacancyParent != null && row.fillVacancyParent.activeInHierarchy && row.fillVacancyButton != null)
				b.Button(row.fillVacancyButton, label);
			else if (row.button != null)
				b.Button(row.button, label);
			else
				b.Line(row, label);
			// The game's own button to take the worker out, beside the name.
			var fire = row.fireVillagerButtonObj != null && row.fireVillagerButtonObj.activeInHierarchy
				? row.fireVillagerButtonObj.GetComponentInChildren<Button>() : null;
			if (fire != null) b.Button(fire);
		}
	}
}
