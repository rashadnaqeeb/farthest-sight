using System;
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
	/// does, so the game's Clear Selected Crop button takes it out. Left and Right plant it a month
	/// earlier or later, through the game's own drag of it.
	/// </summary>
	internal static class CropRotation {
		// The bar runs from this day of the year, as the game draws it (UICropInfoScheduleBar).
		private const int FirstDay = 78;

		// The bar's length in days: the year less the winter cut-off, as the game's drag measures it
		// (CropInfoWindowDataHandler.AttemptDrag).
		private static int BarDays {
			get {
				var farming = FfState.Manager != null ? FfState.Manager.agricultureManager : null;
				return 360 - (farming != null ? farming.numWinterCropCutoffDays : 60);
			}
		}

		// A month's move, in days.
		private const int MonthDays = 30;

		internal static void Declare(GraphBuilder b, ViewReader reader, Transform window) {
			var crops = window.GetComponentInChildren<UICropInfoWindow>(false);
			if (crops != null) {
				if (crops.helpToggle != null) reader.Use(crops.helpToggle, ControlNodes.Toggle(crops.helpToggle, () => GameText.Get("Label_Hints")));
				// The game's clear buttons act on the selected crop where the mouse is (the window's
				// click handler measures the pointer against them): the mod presses the button, for
				// its sound, and clears the crop as that handler does.
				foreach (var button in window.GetComponentsInChildren<Button>(false))
					if (button.name == "ClearSelectedCrop" || button.name == "ClearButton") {
						var clear = button;
						reader.Use(clear, Clear(clear, crops));
					}
				Workers(b, reader, crops);
				Soil(reader, crops);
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

		// The field's workers: "Max Workers: 4", then the assigned workers as a stepper, Left and
		// Right pressing the game's minus and plus ("Assigned Workers, 2 / 2"). The game draws each
		// label and number apart, and names neither button.
		private static void Workers(GraphBuilder b, ViewReader reader, UICropInfoWindow crops) {
			var max = crops.workerCountMaxText;
			var maxRow = max != null ? Segment(max.transform) : null;
			if (maxRow != null) {
				var label = maxRow.Find("MaxWorkers");
				// Joined as it reads on screen ("Max Workers: 4").
				reader.At(maxRow, () => b.Line(maxRow, () =>
					((label != null ? string.Concat(Texts(label)).Trim() : "") + " " + UiText.Of(max)).Trim()));
			}
			var count = crops.workerCountText;
			var allocated = crops.workerCountAllocatedText;
			var row = count != null ? Segment(count.transform) : null;
			if (row == null || allocated == null) return;
			var minus = row.Find("ButtonArea/Background/DecreaseSlots");
			var plus = row.Find("ButtonArea/Background/IncreaseSlots");
			var area = row.Find("Workers Assigned Area");
			if (minus == null || plus == null || area == null) return;
			var name = crops.assignedWorkersLabel;
			if (name != null) reader.Skip(name);
			reader.Skip(minus.parent.parent.gameObject);
			reader.At(area, () => b.Stepper(
				() => name != null ? UiText.Of(name)?.TrimEnd().TrimEnd(':') : null,
				() => UiText.Of(count) + " / " + UiText.Of(allocated), minus, plus));
		}

		// The row a worker number sits in: the game's "WorkersSegment".
		private static Transform Segment(Transform text) {
			for (var t = text; t != null; t = t.parent)
				if (t.name.StartsWith("WorkersSegment")) return t;
			return null;
		}

		private static IEnumerable<string> Texts(Transform under) {
			foreach (var text in under.GetComponentsInChildren<TMPro.TMP_Text>(false))
				if (GraphBuilderControls.Shown(text)) yield return UiText.Of(text);
		}

		// Add Clay and Add Sand, each with how much the field has asked for. The two pull one
		// balance: adding clay first takes back sand, and the other way round. A press says what
		// changed, by the items' names ("Clay 10", "Clay 0").
		private static void Soil(ViewReader reader, UICropInfoWindow crops) {
			// The game's fields are crossed: its clay button adds sand and its sand button clay.
			var clay = Amount(crops.sandIncrButton);
			var sand = Amount(crops.clayIncrButton);
			if (clay == null || sand == null) return;
			reader.Skip(clay, sand);
			Func<string> before = () => UiText.Of(clay) + "|" + UiText.Of(sand);
			Func<string, string> result = was => {
				var parts = was.Split('|');
				string clayNow = UiText.Of(clay), sandNow = UiText.Of(sand);
				return Spoken.Join(
					parts[0] != clayNow ? Item("ItemClay") + " " + clayNow : null,
					parts.Length > 1 && parts[1] != sandNow ? Item("ItemSand") + " " + sandNow : null);
			};
			foreach (var pair in new[] { (crops.sandIncrButton, clay), (crops.clayIncrButton, sand) }) {
				var button = pair.Item1;
				var amount = pair.Item2;
				var label = button.GetComponentInChildren<TMPro.TMP_Text>(false);
				reader.Use(button, ControlNodes.Button(button, () => Spoken.Join(UiText.Of(label), UiText.Of(amount)))
					.WithResult(before, result));
			}
		}

		private static TMPro.TMP_Text Amount(Button button) {
			if (button == null) return null;
			foreach (var text in button.transform.parent.parent.GetComponentsInChildren<TMPro.TMP_Text>(false))
				if (text.name == "AmountText" && text.transform.IsChildOf(button.transform.parent)) return text;
			return null;
		}

		private static string Item(string id) {
			var info = FfState.Manager?.resourceManager?.GetItemInfo(id);
			return info != null && info.item != null ? ItemNames.Of(info.item) : id;
		}

		private static NodeVtable Clear(Button button, UICropInfoWindow crops) {
			var node = ControlNodes.Button(button);
			node.OnActivate = () => {
				var selected = UIHorizontalDragItem.selected;
				if (selected == null || !selected.gameObject.activeInHierarchy) {
					ControlNodes.Refuse(() => Loc.T("panels.crop.none_selected"));
					return;
				}
				// The button clears only a crop of a year it belongs to, as the game's does
				// (UICropInfoScheduleBar.ClearDragItem). In the field's window it is all three
				// years' button; elsewhere a year may have its own.
				if (!Clears(button, crops, selected)) {
					ControlNodes.Refuse(() => Loc.T("panels.crop.none_selected"));
					return;
				}
				if (!Press.Left(button)) {
					ControlNodes.Refuse();
					return;
				}
				crops.ClearDragItem(selected);
			};
			return node.WithResult(() => {
				var selected = UIHorizontalDragItem.selected;
				return selected != null && selected.data != null ? CropName(selected.data.typeID) : null;
			}, crop => crop != null ? Loc.T("panels.crop.cleared", new { crop }) : null);
		}

		// Whether the button clears this crop: it is in a year the button belongs to, or the button
		// belongs to no year.
		private static bool Clears(Button button, UICropInfoWindow crops, UIHorizontalDragItem crop) {
			bool any = false;
			foreach (var bar in crops.GetComponentsInChildren<UICropInfoScheduleBar>(false)) {
				if (bar.clearButton != button) continue;
				any = true;
				if (bar.draggableAreaComp != null && bar.draggableAreaComp.dragItemsRO.Contains(crop)) return true;
			}
			return !any;
		}

		private static TMPro.TMP_Text YearText(UICropInfoScheduleBar bar) =>
			bar.transform.parent?.Find("ButtonArea")?.GetComponentInChildren<TMPro.TMP_Text>(true);

		internal static string YearName(UICropInfoScheduleBar bar) {
			var year = YearText(bar);
			return Loc.T("panels.crop.year", new { year = year != null ? UiText.Of(year) : "" });
		}

		/// <summary>A year as one line, where it is only shown and not edited (the crop summary):
		/// "Year I, Beans March to May, Turnip June to August", or the year and "empty".</summary>
		internal static string YearLine(UICropInfoScheduleBar bar) {
			var area = bar.GetComponent<UIHorizontalDraggableArea>();
			var crops = new List<string>();
			if (area != null)
				foreach (var item in Planted(area)) crops.Add(Planting(bar, area, item));
			return Spoken.Join(YearName(bar), crops.Count > 0 ? Spoken.Join(crops) : Loc.T("panels.crop.empty"));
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
					() => {
						// As the game's click does: the crop selected before lets go first.
						var was = UIHorizontalDragItem.selected;
						if (was != null && was != planted) was.Deselect();
						planted.Select();
					});
				line.PressOnFocus = null;
				line.ControlType = ControlTypes.Button;
				line.OnAdjust = (sign, large) => {
					string was = Planting(bar, area, planted);
					var asking = FfState.FindInputState<Input_ModalWindow>();
					Move(area, planted, sign);
					// The crop growing now is not moved at once: the game asks first, in its own
					// dialog, which speaks for itself.
					if (FfState.FindInputState<Input_ModalWindow>() != asking) return;
					if (Planting(bar, area, planted) == was) ControlNodes.Refuse();
				};
				line.StateText = () => Planting(bar, area, planted);
				b.AddItem(ControlId.Referenced(planted, "crop.planted:" + planted.GetInstanceID()), line);
			}
		}

		// A month earlier or later: the game's own drag of the crop, by a month's width of its bar.
		// The game stops it at its neighbours and the year's ends.
		private static void Move(UIHorizontalDraggableArea area, UIHorizontalDragItem item, int sign) {
			var bar = area.draggableAreaData;
			if (bar == null || bar.width <= 0f || item == null || item.data == null) return;
			// Half a day over the month, so the game's rounding down of the width to days keeps it whole.
			float width = sign * (MonthDays + 0.5f) / BarDays * bar.width;
			var drag = new PointerEventData(EventSystem.current) {
				button = PointerEventData.InputButton.Left,
				delta = new Vector2(width, 0f),
			};
			item.OnDrag(drag);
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
			if (width <= 0f) return Spoken.Join(crop, Trouble(item));
			string from = Month(item.data.x / width);
			string to = Month((item.data.x + item.data.width) / width - 1f / BarDays);
			return Spoken.Join(Loc.T("panels.crop.planting", new { crop, from, to }), Trouble(item));
		}

		// What the game marks on a planted crop with a picture, in the picture's words ("Failed To
		// Begin Planting", "Late Harvest").
		private static string Trouble(UIHorizontalDragItem item) {
			var said = new List<string>();
			foreach (var status in new[] { item.failedBeginStatus, item.lateHarvestStatus })
				if (status != null && status.gameObject.activeInHierarchy)
					said.Add(UI.Tooltips.TooltipSources.FirstRow(status.GetComponent<GenericTooltipDataProvider>()).name);
			return said.Count > 0 ? Spoken.Join(said) : null;
		}

		private static string Month(float share) {
			int day = (FirstDay + Mathf.FloorToInt(Mathf.Clamp01(share) * BarDays)) % 360;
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
