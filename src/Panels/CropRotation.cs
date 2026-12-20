using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarthestSight.Panels {
	/// <summary>
	/// A crop field's rotation: three years, each a bar the player fills with crops by mouse.
	///
	/// In the panel each year is one line, "Year I, Beans March to May", and Enter on it does what a
	/// click on the bar does: selects it, which opens the game's crop choices (<see cref="CropChoiceScreen"/>).
	/// Each crop planted follows its year as a line of its own; Enter selects it as the game's click
	/// does, so the game's Clear Selected Crop button takes it out.
	/// </summary>
	internal static class CropRotation {
		// The bar runs a year from this day, as the game draws it (UICropInfoScheduleBar).
		private const int FirstDay = 78;

		internal static void Declare(GraphBuilder b, ViewReader reader, Transform window) {
			var crops = window.GetComponentInChildren<UICropInfoWindow>(false);
			if (crops != null) {
				if (crops.helpToggle != null) reader.Skip(crops.helpToggle);
				// The game's clear buttons act on the selected crop where the mouse is (the window's
				// click handler measures the pointer against them): the mod presses the button, for
				// its sound, and clears the crop as that handler does.
				foreach (var button in window.GetComponentsInChildren<Button>(false))
					if (button.name == "ClearSelectedCrop" || button.name == "ClearButton") {
						var clear = button;
						reader.Use(clear, Clear(clear, crops));
					}
			}
			foreach (var bar in window.GetComponentsInChildren<UICropInfoScheduleBar>(false)) {
				var area = bar.GetComponent<UIHorizontalDraggableArea>();
				var row = bar.transform.parent;
				if (area == null || row == null) continue;
				// The year's numeral, the hint to click, and the choices (their own screen) are not lines.
				var year = YearText(bar);
				reader.Skip(row.Find("ClickableArea"));
				if (bar.selectionPopup != null) reader.Skip(bar.selectionPopup);
				if (year != null) reader.Skip(year);
				reader.At(bar.transform, () => Year(b, bar, area, year));
			}
		}

		private static NodeVtable Clear(Button button, UICropInfoWindow crops) {
			var node = ControlNodes.Button(button);
			node.OnActivate = () => {
				var selected = UIHorizontalDragItem.selected;
				if (selected == null || !selected.gameObject.activeInHierarchy) {
					ControlNodes.Refuse(() => Loc.T("panels.crop.none_selected"));
					return;
				}
				ControlNodes.Click(button);
				crops.ClearDragItem(selected);
			};
			return node.WithResult(() => {
				var selected = UIHorizontalDragItem.selected;
				return selected != null && selected.data != null ? CropName(selected.data.typeID) : null;
			}, crop => crop != null ? Loc.T("panels.crop.cleared", new { crop }) : null);
		}

		private static TMPro.TMP_Text YearText(UICropInfoScheduleBar bar) =>
			bar.transform.parent?.Find("ButtonArea")?.GetComponentInChildren<TMPro.TMP_Text>(true);

		internal static string YearName(UICropInfoScheduleBar bar) {
			var year = YearText(bar);
			return Loc.T("panels.crop.year", new { year = year != null ? UiText.Of(year) : "" });
		}

		private static void Year(GraphBuilder b, UICropInfoScheduleBar bar, UIHorizontalDraggableArea area, TMPro.TMP_Text year) {
			var node = GraphNodes.Button(() => {
				var crops = new List<string>();
				foreach (var item in Planted(area)) crops.Add(CropName(item.data.typeID));
				return Spoken.Join(YearName(bar), crops.Count > 0 ? Spoken.Join(crops) : Loc.T("panels.crop.empty"));
			}, () => {
				// What a click on the bar does: the event system selects it, and the bar opens its
				// crop choices.
				EventSystem.current?.SetSelectedGameObject(area.gameObject);
			});
			b.AddItem(ControlNodes.Id(area), node);
			foreach (var item in Planted(area)) {
				var planted = item;
				// Enter selects it: the game selects a crop on a click inside it, found by the mouse's
				// place, and the mod calls the same selection. Then the game's clear button takes it out.
				var line = GraphNodes.Tab(() => Planting(bar, area, planted),
					() => UIHorizontalDragItem.selected == planted,
					() => planted.Select());
				line.PressOnFocus = null;
				line.ControlType = ControlTypes.Button;
				b.AddItem(ControlId.Referenced(planted, "crop.planted:" + planted.GetInstanceID()), line);
			}
		}

		// The crops in a year, in the order they grow.
		private static List<UIHorizontalDragItem> Planted(UIHorizontalDraggableArea area) {
			var list = new List<UIHorizontalDragItem>();
			foreach (var item in area.dragItemsRO)
				if (item != null && item.gameObject.activeInHierarchy && item.data != null) list.Add(item);
			list.Sort((a, c) => a.data.x.CompareTo(c.data.x));
			return list;
		}

		// "Beans, March to May".
		private static string Planting(UICropInfoScheduleBar bar, UIHorizontalDraggableArea area, UIHorizontalDragItem item) {
			string crop = CropName(item.data.typeID);
			float width = area.draggableAreaData != null ? area.draggableAreaData.width : 0f;
			if (width <= 0f) return crop;
			string from = Month(item.data.x / width);
			string to = Month((item.data.x + item.data.width) / width - 1f / 360f);
			return Loc.T("panels.crop.planting", new { crop, from, to });
		}

		private static string Month(float share) {
			int day = (FirstDay + Mathf.FloorToInt(Mathf.Clamp01(share) * 360f)) % 360;
			return GameText.Get("Month_" + (day / 30 + 1).ToString("00"));
		}

		/// <summary>A crop by the game's name, from the game's number for it; field maintenance
		/// has none.</summary>
		internal static string CropName(int typeID) =>
			Named(UICropTypeInfo.cropTypeInfo_s.GetRecordName(typeID));

		/// <summary>A choice's name: the crop's, or field maintenance.</summary>
		internal static string ChoiceName(UICropInfoScheduleBarCropIcon icon) => Named(icon.vegetableFieldRecordName);

		private static string Named(string record) {
			var data = string.IsNullOrEmpty(record) ? null : ObjectDataStore.GetDataRecord<VegetableFieldsRecord>(record);
			return data != null ? GameText.Get(data.displayName) : GameText.Get("VillagerState_FieldMaintenance");
		}
	}

	/// <summary>
	/// A crop field year's choices, open over its panel: the crops and field maintenance, a line
	/// each. Enter presses the game's button for it, which plants it in the year where there is room
	/// (the game says when there is none), and closes the choices. Escape closes them.
	/// </summary>
	public sealed class CropChoiceScreen: ViewScreen<UICropInfoScheduleBar> {
		public override string Key => "panel.crop.choice";
		public override int Layer => Layers.Panel + 7;

		protected override UICropInfoScheduleBar Locate() => null;

		// The open crop field panel's year whose choices are open, else null.
		protected override UICropInfoScheduleBar Resolve() {
			var windows = FfState.Manager?.uiManager?.windowManager?.windowInstances;
			if (windows == null) return null;
			foreach (var pair in windows) {
				var window = pair.Value as UICropInfoWindowGameLayer;
				if (window == null || !window.isOpen || !window.gameObject.activeInHierarchy) continue;
				foreach (var bar in window.GetComponentsInChildren<UICropInfoScheduleBar>(false))
					if (bar.isShowingCropSelection) return bar;
			}
			return null;
		}

		protected override bool IsShown(UICropInfoScheduleBar view) => view.isShowingCropSelection;

		protected override string Title(UICropInfoScheduleBar view) => CropRotation.YearName(view);

		protected override void Build(GraphBuilder b, UICropInfoScheduleBar view) {
			b.BeginStop("choices");
			foreach (var icon in view.selectionPopup.GetComponentsInChildren<UICropInfoScheduleBarCropIcon>(false)) {
				var button = icon.GetComponent<Button>();
				if (button == null) continue;
				var choice = icon;
				var node = ControlNodes.Button(button, () => CropRotation.ChoiceName(choice))
					.WithRefusal(() => Locked(choice));
				var pressed = node.OnActivate;
				node.OnActivate = () => {
					pressed?.Invoke();
					if (button.interactable) Close(view);
				};
				var crop = icon.GetComponent<CropInfoTooltipDataProvider>();
				node.OnDetails = crop != null
					? UI.Tooltips.Details.OfText(() => CropRotation.ChoiceName(choice), () => crop.description)
					: UI.Tooltips.Details.OfControl(icon);
				b.AddItem(ControlNodes.Id(button), node);
			}
		}

		// Why a crop cannot be chosen: knowledge not yet researched.
		private static string Locked(UICropInfoScheduleBarCropIcon icon) {
			var button = icon.GetComponent<Button>();
			if (button == null || button.interactable) return null;
			return GameText.Get("CropInfoWindow_CropTooltip_LockedByTech");
		}

		// The game closes the choices when a click lands elsewhere; the mod closes them the same way
		// and lets go of the bar.
		protected override void Close(UICropInfoScheduleBar view) {
			view.TurnOffSelectionPopup();
			if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == view.gameObject)
				EventSystem.current.SetSelectedGameObject(null);
		}
	}
}
