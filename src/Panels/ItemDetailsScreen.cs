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
	/// for an item's storage limits: the item's numbers read in order, then Minimum Quota and
	/// Maximum Quota as steppers. Left and Right press the game's minus and plus (Shift for its
	/// ten), Enter types a number into the game's field. Escape presses the close button.
	/// </summary>
	internal sealed class ItemDetailsScreen: ViewScreen<UIResourceProductionDetails> {
		public override string Key => "panel.itemdetails";
		public override int Layer => Layers.Panel + 2;

		protected override UIResourceProductionDetails Locate() => null;

		// The game holds the open popup and forgets it on closing.
		protected override UIResourceProductionDetails Resolve() {
			if (FfState.Scene != FfState.GameScene) return null;
			var resources = FfState.Manager?.resourceManager;
			return resources != null ? resources.resourceProductionDetailsPopupWindow : null;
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
			reader.Read(view.transform);
		}

		// One limit's row: its name, the number in the game's field, its minus and plus. The row's
		// tooltip (what the limit does) is on Space.
		private static void Quota(GraphBuilder b, ViewReader reader, TMPro.TMP_Text title, TMPro.TMP_InputField input,
			Button minus, Button plus) {
			if (title == null || input == null || minus == null || plus == null) return;
			var row = title.transform.parent;
			if (row == null) return;
			var tip = row.GetComponentInChildren<GenericTooltipDataProvider>(false);
			Func<string> value = () => input.text;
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
