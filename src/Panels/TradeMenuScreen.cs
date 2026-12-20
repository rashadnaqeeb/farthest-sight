using System;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using TMPro;
using UnityEngine;

namespace FarthestSight.Panels {
	/// <summary>
	/// A small window the trading post opens over its own (<see cref="TradeScreen"/>): buy and sell,
	/// transfer goods or gold, buy a relic or a tome. Named by its title, then read in order, with
	/// the game's names where the reader would find the wrong ones. It is a screen of its own so the
	/// trading post's keeps its place: closing it returns to the good it was opened from.
	///
	/// Escape presses its close button; the game has no key for it.
	/// </summary>
	public sealed class TradeMenuScreen: ViewScreen<UIBuildingInfoWindowTradingPost> {
		public override string Key => "panel.trade.menu";
		public override int Layer => Layers.Panel + 6;

		protected override UIBuildingInfoWindowTradingPost Locate() => null;

		protected override UIBuildingInfoWindowTradingPost Resolve() => TradeScreen.OpenWindow();

		protected override bool IsShown(UIBuildingInfoWindowTradingPost view) =>
			view.isOpen && view.gameObject.activeInHierarchy && TradeScreen.OpenMenu(view) != null;

		protected override object Subject(UIBuildingInfoWindowTradingPost view) => TradeScreen.OpenMenu(view);

		protected override string Title(UIBuildingInfoWindowTradingPost view) => UiText.Of(TitleOf(TradeScreen.OpenMenu(view)));

		private static TMP_Text TitleOf(Transform menu) => menu?.Find("Title Text")?.GetComponent<TMP_Text>();

		// The game has no key for these: Escape presses the small window's close button.
		protected override Component CloseControl(UIBuildingInfoWindowTradingPost view) {
			var menu = TradeScreen.OpenMenu(view);
			if (menu == null) return null;
			foreach (var button in menu.GetComponentsInChildren<UnityEngine.UI.Button>(false))
				if (button.name == "CloseButton") return button;
			return null;
		}

		protected override void Build(GraphBuilder b, UIBuildingInfoWindowTradingPost view) {
			var menu = TradeScreen.OpenMenu(view);
			if (menu == null) return;
			b.BeginStop("menu");
			var reader = new ViewReader(b);
			var title = TitleOf(menu);
			if (title != null) reader.Skip(title);
			var trade = menu.GetComponent<UITradingPostBuySellPanel>();
			if (trade != null && trade.item != null)
				b.AddItem(ControlId.Structural("trade.menu.item"), GraphNodes.Text(() => trade.item != null ? ItemNames.Of(trade.item) : null));
			Names(b, reader, menu);
			// The window itself is a button (a click beside its parts), so it is read part by part.
			for (int i = 0; i < menu.childCount; i++) reader.Read(menu.GetChild(i));
		}

		// The game's names for a menu's controls where the reader would find none or the wrong one.
		private static void Names(GraphBuilder b, ViewReader reader, Transform menu) {
			var stock = menu.GetComponent<UITradingPostStockItemPanel>();
			if (stock != null) {
				if (stock.helpToggle != null) reader.Use(stock.helpToggle, ControlNodes.Toggle(stock.helpToggle, () => GameText.Get("Label_Hints")));
				// Each count field has its name above it, in the group they share.
				foreach (var field in new[] { stock.settlementValueText, stock.tradingPostValueText }) {
					if (field == null) continue;
					var label = field.transform.parent.Find("TextArea")?.GetComponentInChildren<TMP_Text>();
					if (label == null) continue;
					reader.Skip(label);
					reader.Use(field, ControlNodes.TextField(field, () => UiText.Of(label)));
				}
				// The slider sets what the trading post keeps.
				var post = stock.tradingPostValueText?.transform.parent.Find("TextArea")?.GetComponentInChildren<TMP_Text>();
				if (stock.stockCountSlider != null)
					reader.Use(stock.stockCountSlider, ControlNodes.Slider(stock.stockCountSlider, () => UiText.Of(post), () => stock.tradingPostValueText?.text));
				if (stock.keepInStockToggle != null)
					reader.Use(stock.keepInStockToggle, ControlNodes.Toggle(stock.keepInStockToggle, TradeScreen.KeepInStock).NoDescription());
				return;
			}
			var trade = menu.GetComponent<UITradingPostBuySellPanel>();
			if (trade == null) return;
			if (trade.helpToggle != null) reader.Use(trade.helpToggle, ControlNodes.Toggle(trade.helpToggle, () => GameText.Get("Label_Hints")));
			// Left buys and Right sells, as drawn. Said as the game's word for the way and the count.
			Func<string> amount = () => Way(UiText.Of(trade.sliderLabel), Count(trade.sliderBuyValueText?.text));
			if (trade.buySellSlider != null)
				reader.Use(trade.buySellSlider, ControlNodes.Slider(trade.buySellSlider, () => GameText.Get("UITradingPostWindow_BuySell"), amount));
			// Each side once: the inventory and whether the merchant buys or sells, as one line on
			// the arrow; the inventory's own icon (the same count again) is left out.
			Side(b, reader, trade.buyingArrowTooltipProvider, trade.tradingPostInventoryTooltipProvider);
			Side(b, reader, trade.sellingArrowTooltipProvider, trade.merchantInventoryTooltipProvider);
			var price = trade.itemPriceText != null ? trade.itemPriceText.GetComponentInParent<GenericTooltipDataProvider>() : null;
			if (price != null)
				reader.At(price, () => b.Line(price, () => Spoken.Join(TradeScreen.OfferedPrice(), UiText.Of(trade.itemPriceText))));
			// Buy All and Sell All set the slider: they say where it is now.
			foreach (var all in new[] { trade.buyAllButton, trade.sellAllButton })
				if (all != null) reader.Use(all, ControlNodes.Button(all).WithResult(amount));
		}

		private static void Side(GraphBuilder b, ViewReader reader, GenericTooltipDataProvider arrow, GenericTooltipDataProvider inventory) {
			if (arrow == null || inventory == null) return;
			reader.Skip(inventory);
			reader.At(arrow, () => b.Line(arrow, () => Spoken.Join(First(inventory), First(arrow))));
		}

		private static string First(GenericTooltipDataProvider tooltip) {
			var rows = tooltip.toolTipRowKeyNames;
			return rows != null && rows.Count > 0 ? TextUtil.StripRichText(rows[0]) : null;
		}

		// "Buy 5", "Sell 3", or the bare zero when nothing is set.
		private static string Way(string way, string count) => count == "0" || string.IsNullOrEmpty(count) ? count : way + " " + count;

		private static string Count(string text) => string.IsNullOrEmpty(text) ? text : text.TrimStart('-');
	}
}
