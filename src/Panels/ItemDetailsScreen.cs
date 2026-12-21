using System;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Panels {
	/// <summary>
	/// The game's popup on one item (<c>UIResourceProductionDetails</c>), which a storehouse opens
	/// for an item's storage limits and the settlement's items for its production limits: the item's numbers read in order, then Minimum Quota and
	/// Maximum Quota as steppers. Left and Right press the game's minus and plus (Shift for its
	/// ten), Enter types a number into the game's field. For the settlement's items these stand
	/// under their switch, and after them come what is built and made with the item and which
	/// buildings make and use it, each a group closed until Right opens it. Throwing some of the
	/// item away is last. Escape presses the close button.
	/// </summary>
	internal sealed class ItemDetailsScreen: ViewScreen<UIResourceProductionDetails> {
		public override string Key => "panel.itemdetails";
		public override int Layer => Layers.Panel + 25; // over the town overview

		protected override UIResourceProductionDetails Locate() => null;

		// The game holds the open popup and forgets it on closing: a storehouse's with the resource
		// manager, the settlement items' own with their page.
		protected override UIResourceProductionDetails Resolve() {
			if (FfState.Scene != FfState.GameScene) return null;
			var resources = FfState.Manager?.resourceManager;
			var limits = resources != null ? resources.resourceProductionDetailsPopupWindow : null;
			if (limits != null) return limits;
			var town = FfState.Manager?.uiManager?.windowManager?.townOverviewWindow;
			return town != null && town.resourcesInStorageComp != null ? town.resourcesInStorageComp.resourceDetails : null;
		}

		protected override bool IsShown(UIResourceProductionDetails view) =>
			view.gameObject.activeInHierarchy && (view.mainCanvasGroup == null || view.mainCanvasGroup.alpha > 0.05f);

		protected override string Title(UIResourceProductionDetails view) => UiText.Of(view.itemNameText);

		protected override Component CloseControl(UIResourceProductionDetails view) {
			foreach (var button in view.GetComponentsInChildren<Button>(false))
				if (button.name == "CloseButton") return button;
			return null;
		}

		protected override void Build(GraphBuilder b, UIResourceProductionDetails view) {
			b.BeginStop("panel");
			var reader = new ViewReader(b);
			reader.Skip(CloseControl(view));
			// The title is the screen's name.
			if (view.itemNameText != null) reader.Skip(view.itemNameText.transform.parent);
			// The count over the item's icon: the panel's item line has it.
			if (view.itemCountText != null) reader.Skip(view.itemCountText);
			var limits = view.resourceLimitSubWindow;
			if (limits != null && limits.gameObject.activeInHierarchy) {
				Quota(b, reader, limits.minQuotaTitleText, limits.minQuotaInput, limits.minDecrementButton, limits.minIncrementButton);
				Quota(b, reader, limits.maxQuotaTitleText, limits.maxQuotaInput, limits.maxDecrementButton, limits.maxIncrementButton);
			}
			reader.On<UIResourcesInStorageWindowProductionIcon>(icon => Icon(b, icon));
			Production(b, reader, view);
			Uses(b, reader, view.constructsBuildingsTitle, view.constructsBuildingsLayout, view.constructsBuildingsParent);
			Uses(b, reader, view.materialForItemsTitle, view.materialForItemsLayout, view.materialForItemsParent);
			Uses(b, reader, view.producedByBuildingsTitle, view.producedByBuildingsLayout, view.producedByBuildingsParent);
			Uses(b, reader, view.usedByBuildingsTitle, view.usedByBuildingsLayout, view.usedByBuildingsParent);
			var dispose = view.disposeButton;
			reader.Skip(dispose).Skip(view.disposePanel);
			reader.Read(view.transform);
			if (dispose != null) Dispose(b, view, dispose);
		}

		// Throwing items away: the button, or, once it is pressed, the game's small panel in its
		// place: how many (typed, stepped, or its Max), then Confirm, which asks, and Exit.
		private void Dispose(GraphBuilder b, UIResourceProductionDetails view, Button dispose) {
			bool open = view.disposePanel != null && view.disposePanel.activeInHierarchy;
			// Confirmed, refused or left: back to the button.
			if (_disposing && !open) FarthestSight.UI.Navigation.FocusNode(ControlNodes.Id(dispose));
			_disposing = open;
			if (!open) {
				b.Button(dispose).OnActivate = () => {
					ControlNodes.Click(dispose);
					if (view.disposePanel != null && view.disposePanel.activeInHierarchy)
						FarthestSight.UI.Navigation.FocusNode(ControlNodes.Id(view.disposeIncrementButton));
				};
				return;
			}
			b.PushContext(GameText.Get("ResourcesWindow_ProductionDetails_DisposeButtonTooltip"));
			b.Add(view.disposeIncrementButton, () => ControlNodes.TypedStepper(() => GameText.Get("ResourcesWindow_ProductionDetails_ItemsToDiscard"),
				() => view.disposeInputField.text, view.disposeDecrementButton, view.disposeIncrementButton, view.disposeInputField));
			b.Button(view.disposeMaxButton).StateText = () => view.disposeInputField.text;
			b.Button(view.confirmDisposeAmountButton);
			b.Button(view.cancelDisposeButton);
			b.PopContext();
		}

		private bool _disposing;

		// Escape leaves the panel for throwing items away before the window.
		protected override void Close(UIResourceProductionDetails view) {
			if (view.disposePanel != null && view.disposePanel.activeInHierarchy) ControlNodes.Click(view.cancelDisposeButton);
			else base.Close(view);
		}

		// The production limits: the switch, a box beside no words, then how production stands and
		// the two quotas. While the least is left to the game its field is empty and "Auto" is drawn
		// over it; the number the game works out is in the tooltip.
		private static void Production(GraphBuilder b, ViewReader reader, UIResourceProductionDetails view) {
			var area = view.productionLimitArea;
			if (area == null || !area.activeInHierarchy) return;
			Quota(b, reader, view.minQuotaTitleText, view.minQuotaInput, view.minDecrementButton, view.minIncrementButton, () =>
				view.autoQuotaText != null && view.autoQuotaText.gameObject.activeInHierarchy && view.itemInfo != null
					? GameText.Get("ResourcesWindow_ProductionDetails_Quota_Min_Default") + " " + view.itemInfo.minQuota : view.minQuotaInput.text);
			Quota(b, reader, view.maxQuotaTitleText, view.maxQuotaInput, view.maxDecrementButton, view.maxIncrementButton);
			var box = view.quotaUncheckedObj != null ? view.quotaUncheckedObj.transform.parent : null;
			if (box == null || view.quotaCheckedObj == null) return;
			reader.Skip(box);
			reader.At(area.transform, () => {
				Func<string> name = () => GameText.Get("Objectives_SideTask02_Name");
				b.PushContext(name());
				b.Add(box, () => ControlNodes.Switch(box, () => (view.quotaCheckedObj.activeInHierarchy ? view.quotaCheckedObj : view.quotaUncheckedObj).GetComponent<Button>(),
					() => ControlNodes.State(view.quotaCheckedObj.activeInHierarchy), name));
				for (int i = 0; i < area.transform.childCount; i++) reader.Read(area.transform.GetChild(i));
				b.PopContext();
			});
		}

		// One of the four lists of icons, a group with their number.
		private static void Uses(GraphBuilder b, ViewReader reader, TMPro.TMP_Text title, Transform icons, GameObject area) {
			if (title == null || icons == null || area == null) return;
			reader.Skip(title);
			reader.At(area.transform, () => {
				int count = icons.GetComponentsInChildren<UIResourcesInStorageWindowProductionIcon>(false).Length;
				if (count == 0) return;
				var id = ControlId.Referenced(area, "item.uses:" + area.GetInstanceID());
				b.BeginGroup(id, UI.GraphNodes.Group(() => Spoken.Join(TextUtil.WithoutColon(UiText.Of(title)), count.ToString()), searchInside: true));
				if (b.IsExpanded(id))
					foreach (var icon in icons.GetComponentsInChildren<UIResourcesInStorageWindowProductionIcon>(false)) Icon(b, icon);
				b.EndGroup();
			});
		}

		// A building by its name, with what the game's tooltip says of it on Space, or an item.
		private static void Icon(GraphBuilder b, UIResourcesInStorageWindowProductionIcon icon) {
			var building = icon.GetComponent<BuildingTooltipDataProvider>();
			if (building != null) {
				b.Line(icon, () => {
					building.PreSendProviderToReceiver();
					return building.buildingDisplayName;
				}).WithDetails(UI.Tooltips.Details.OfText(() => building.buildingDescription));
				return;
			}
			var item = icon.GetComponent<GenericTooltipDataProvider>();
			if (item != null) b.Line(icon, () => UI.Tooltips.TooltipSources.FirstRow(item).name);
		}

		// One limit's row: its name, the number in the game's field, its minus and plus. The row's
		// tooltip (what the limit does) is on Space.
		private static void Quota(GraphBuilder b, ViewReader reader, TMPro.TMP_Text title, TMPro.TMP_InputField input,
			Button minus, Button plus, Func<string> shown = null) {
			if (title == null || input == null || minus == null || plus == null) return;
			var row = title.transform.parent;
			if (row == null) return;
			var tip = row.GetComponentInChildren<GenericTooltipDataProvider>(false);
			Func<string> value = shown ?? (() => input.text);
			reader.At(row, () => {
				var node = b.Add(plus, () => ControlNodes.TypedStepper(() => UiText.Of(title), value, minus, plus, input));
				// The quota's own tooltip, not the buttons' list of click modifiers.
				foreach (var provider in row.GetComponentsInChildren<GenericTooltipDataProvider>(false))
					if (provider.transform.name.StartsWith("QuotaTooltipArea", StringComparison.Ordinal)) { tip = provider; break; }
				if (tip != null) node.WithDetails(UI.Tooltips.Details.OfControl(tip));
			});
		}
	}
}
