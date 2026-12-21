using System;
using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using FarthestSight.UI.Tooltips;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Panels {
	/// <summary>
	/// The trading post's window (<c>UIBuildingInfoWindowTradingPost</c>), which the trading post
	/// makes for itself instead of using the selection panel.
	///
	/// Three stops. The trader: the visiting traders as tabs when there are several, the one shown
	/// and when they leave, the gold on both sides, the gold transfer and the upgrade. The goods: a
	/// table, a row a good, read by the game's column headings (town storage, the post's stock, the
	/// price to buy and to sell, the trader's stock), then the stocking controls. Enter on a row is
	/// the game's Buy/Sell button. The building: workers and the upgrade, relocate and salvage.
	///
	/// The game's small windows over it (buy and sell, transfer, the relic and the tome) replace the
	/// stops while one is open. Escape is the game's: it closes them, then the window.
	/// </summary>
	public sealed class TradeScreen: ViewScreen<UIBuildingInfoWindowTradingPost> {
		public override string Key => "panel.trade";
		public override int Layer => Layers.Panel + 5;

		protected override UIBuildingInfoWindowTradingPost Locate() => null;

		protected override UIBuildingInfoWindowTradingPost Resolve() => OpenWindow();

		// The open window of the town's trading posts, else null. A handful at most.
		internal static UIBuildingInfoWindowTradingPost OpenWindow() {
			if (FfState.Scene != FfState.GameScene) return null;
			var posts = FfState.Manager?.resourceManager?.tradingPostsRO;
			if (posts == null) return null;
			foreach (var post in posts) {
				var window = post != null ? post.window?.windowComponent as UIBuildingInfoWindowTradingPost : null;
				if (window != null && window.isOpen) return window;
			}
			return null;
		}

		protected override bool IsShown(UIBuildingInfoWindowTradingPost view) => view.isOpen && view.gameObject.activeInHierarchy;

		protected override object Subject(UIBuildingInfoWindowTradingPost view) => view.tradingPost;

		protected override string Title(UIBuildingInfoWindowTradingPost view) =>
			view.tradingPost != null ? SelectionNames.Of(view.tradingPost.gameObject) : null;

		// The game has no key for this window: Escape presses its close button.
		protected override Component CloseControl(UIBuildingInfoWindowTradingPost view) =>
			view.transform.Find("SizePivot/TitlePanel/Upper Right Buttons/CloseButton")?.GetComponent<Button>();

		protected override void Build(GraphBuilder b, UIBuildingInfoWindowTradingPost view) {
			Trader(b, view);
			Goods(b, view);
			Building(b, view);
		}

		// The small window open over the trading post, if any: each is shown by its canvas.
		internal static Transform OpenMenu(UIBuildingInfoWindowTradingPost view) {
			foreach (var canvas in new[] { view.buySellItemsCanvas, view.buyTomeCanvas, view.buyRelicCanvas, view.stockItemsCanvas, view.stockGoldCanvas })
				if (canvas != null && canvas.enabled && canvas.gameObject.activeInHierarchy) return canvas.transform;
			return null;
		}

		// "Keep In Stock", the game's words without their state.
		internal static string KeepInStock() => TextUtil.BeforeColon(GameText.Get("UITradingPostWindow_KeepInStock_False"));

		// ---- the trader ----

		private static void Trader(GraphBuilder b, UIBuildingInfoWindowTradingPost view) {
			b.BeginStop("trader").PushList(GameText.Get("VillagerOccupation_Trader"));
			var post = view.tradingPost;
			if (post == null) return;
			var tabs = Tabs(view);
			if (tabs.Count > 1)
				foreach (var (button, index) in tabs) {
					int i = index;
					var tab = GraphNodes.Tab(
						() => post.GetVisitingTraderByIndex(i)?.merchantName,
						() => view.visitingTraderIndex == i,
						() => ControlNodes.Click(button));
					// Switching trader redraws the whole window: only Enter does it, not passing over.
					tab.PressOnFocus = null;
					b.AddItem(ControlNodes.Id(button), tab);
				}
			if (view.traderNameText != null && view.traderNameText.gameObject.activeInHierarchy)
				b.AddItem(ControlId.Structural("trade.trader"), GraphNodes.Text(() =>
					Spoken.Join(UiText.Of(view.traderNameText), UiText.Of(view.traderDepartingText))));
			var price = view.transform.Find("SizePivot/TraderPanel/PriceArea");
			// The upgrade is the building's: its button goes with what it costs and gives.
			if (price != null) new ViewReader(b).Skip(view.buildingProgression?.upgradeButton).Read(price);
			b.PopContext();
		}

		// The tab buttons the game shows, each with the visiting trader it stands for: the game
		// numbers the shown tabs over the traders present, skipping empty places.
		private static List<(Button button, int index)> Tabs(UIBuildingInfoWindowTradingPost view) {
			var list = new List<(Button, int)>();
			var post = view.tradingPost;
			if (view.traderTabs == null || view.traderTabParent == null || !view.traderTabParent.activeInHierarchy) return list;
			int tab = 0;
			for (int i = 0; i < post.numVisitingTraders && tab < view.traderTabs.Length; i++) {
				if (post.GetVisitingTraderByIndex(i) == null) continue;
				var image = view.traderTabs[tab]?.image;
				var button = image != null ? image.GetComponentInParent<Button>() : null;
				if (button != null && image.gameObject.activeInHierarchy) list.Add((button, i));
				tab++;
			}
			return list;
		}

		// ---- the goods ----

		private static void Goods(GraphBuilder b, UIBuildingInfoWindowTradingPost view) {
			var content = view.scrollViewContentTransform;
			if (content == null) return;
			b.BeginStop("goods");
			var headers = view.transform.Find("SizePivot/TraderPanel/TradeHeaders/Header Text Area");
			string Header(string name) => TextUtil.StripRichText(UiText.Of(headers?.Find(name)?.GetComponent<TMP_Text>()));
			var sheet = new GraphSheet(b, "trade.goods.");
			sheet.Region(GameText.Get("UITradingPostWindow_BuySell"), new[] {
				Header("InStorage Header Text"), Header("Buying Header Text"), Header("Value Header Text"), Header("Selling Header Text"),
				Header("Stocked Header Text"), null, null, null,
			});
			foreach (var entry in content.GetComponentsInChildren<UITradingPostItemEntry>(false))
				Row(sheet, view, entry);
			sheet.Finish();
		}

		private static void Row(GraphSheet sheet, UIBuildingInfoWindowTradingPost view, UITradingPostItemEntry entry) {
			string name = Name(entry);
			if (string.IsNullOrEmpty(name)) return;
			var buySell = entry.buySellItemButton;
			var primary = GraphNodes.Text(() => Name(entry));
			if (buySell != null) {
				primary.OnActivate = () => ControlNodes.Click(buySell);
				primary.OnDetails = PriceDetails(entry);
				primary = primary.WithRefusal(() => Reason(entry));
			}
			var cells = new NodeVtable[8];
			cells[0] = Count(entry.globalStockText, entry.globalInventoryTooltipProvider);
			cells[1] = Count(entry.tradingPostIconText, entry.tradingPostInventoryTooltipProvider);
			cells[2] = GraphNodes.Text(() => Price(entry));
			cells[2].OnDetails = PriceDetails(entry);
			cells[3] = Count(entry.traderIconText, entry.traderInventoryTooltipProvider);
			if (Usable(entry.stockItemButton)) cells[4] = ControlNodes.Button(entry.stockItemButton);
			if (Usable(entry.keepInStockButton)) {
				var keep = entry.keepInStockButton;
				var post = view.tradingPost;
				cells[5] = GraphNodes.Toggle(KeepInStock,
					() => entry.item != null && post != null && post.GetKeepInStock(entry.item), () => ControlNodes.Click(keep));
			}
			if (entry.requestItemToggle != null && entry.requestItemToggle.gameObject.activeInHierarchy)
				cells[6] = ControlNodes.Toggle(entry.requestItemToggle, () => GameText.Get("UITradingPostWindow_ModalRequest_Title"));
			if (Usable(entry.beingStockedButton) && entry.beingStockedButton.interactable)
				cells[7] = ControlNodes.Button(entry.beingStockedButton, () => Loc.T("panels.trade.cancel"));
			sheet.Row(primary, name, cells);
		}

		private static bool Usable(Component control) => control != null && control.gameObject.activeInHierarchy;

		// A good by its name; a relic by its title.
		private static string Name(UITradingPostItemEntry entry) {
			if (entry.relic != null) return GameText.Get(entry.relic.titleTag);
			return entry.item != null ? ItemNames.Of(entry.item) : null;
		}

		// Why the Buy/Sell button cannot be pressed: the first line of its tooltip then (no barn
		// for cattle, no temple for a relic).
		private static string Reason(UITradingPostItemEntry entry) {
			var provider = entry.buySellButtonTooltipProvider;
			if (provider == null || provider.toolTipRowKeyNames == null || provider.toolTipRowKeyNames.Count == 0) return null;
			return TextUtil.StripRichText(provider.toolTipRowKeyNames[0]);
		}

		/// <summary>"Offered Price": the game's line for it without its mouse hint.</summary>
		internal static string OfferedPrice() => TextUtil.BeforeDash(GameText.Get("UITradingPostWindow_Price"));

		// The price's tooltip on Space, without its mouse hint: the game's first line is "Offered
		// Price - Click to open Buy / Sell window", and Enter on the row is what opens it here.
		private static System.Action PriceDetails(UITradingPostItemEntry entry) {
			var provider = entry.buySellButtonTooltipProvider;
			if (provider == null) return null;
			return Details.OfText(() => {
				var rows = provider.toolTipRowKeyNames;
				if (rows == null || rows.Count == 0) return null;
				string first = rows[0];
				return first == GameText.Get("UITradingPostWindow_Price") ? OfferedPrice() : TextUtil.StripRichText(first);
			}, () => {
				var rows = provider.toolTipRowKeyNames;
				if (rows == null || rows.Count < 2) return null;
				var rest = new List<string>();
				for (int i = 1; i < rows.Count; i++) rest.Add(rows[i]);
				return string.Join("\n", rest);
			});
		}

		// A count the game shows, with its tooltip on Space.
		private static NodeVtable Count(TMP_Text text, GenericTooltipDataProvider tooltip) {
			var node = GraphNodes.Text(() => UiText.Of(text));
			if (tooltip != null) node.OnDetails = Details.OfControl(tooltip);
			return node;
		}

		// "Buy 12, Sell 8" for the game's "12/8": what the player pays, then what the player gets. A
		// side the merchant has no price for ("--") is left out; one number alone is what they pay.
		private static string Price(UITradingPostItemEntry entry) {
			string shown = UiText.Of(entry.itemPriceText);
			if (string.IsNullOrEmpty(shown)) return null;
			var sides = shown.Split('/');
			if (sides.Length != 2) return TextUtil.NoValue(shown) ? null : shown;
			string Side(string term, string value) => TextUtil.NoValue(value) ? null : GameText.Get(term) + " " + value.Trim();
			return Spoken.Join(Side("UITradingPostWindow_TradeSliderBuy", sides[0]), Side("UITradingPostWindow_TradeSliderSell", sides[1]));
		}

		// ---- the building ----

		private void Building(GraphBuilder b, UIBuildingInfoWindowTradingPost view) {
			var title = view.transform.Find("SizePivot/TitlePanel");
			if (title == null) return;
			b.BeginStop("building").PushList(TextUtil.WithoutColon(GameText.Get("BuildingInfo_BuildingInfoLabel")));
			Alerts.Declare(b, view.tradingPost != null ? view.tradingPost.gameObject : null);
			var reader = PanelSections.Reader(b);
			// The window's own title, which the screen says.
			var name = title.Find("HeaderImageArea/TitlePanelText");
			if (name != null) reader.Skip(name);
			// The places for workers: the game's minus and plus have no names.
			var slots = title.Find("HeaderImageArea/Residents and Upgrade Layout/ResidentGrid/SlotControls");
			var minus = slots?.Find("Buttons/DecreaseSlots")?.GetComponent<Button>();
			var plus = slots?.Find("Buttons/IncreaseSlots")?.GetComponent<Button>();
			var post = view.tradingPost;
			if (minus != null && plus != null && post != null)
				reader.At(slots, () => b.Stepper(() => GameText.Get("UITradingPostWindow_WorkerPositions"),
					() => PanelSections.Places(post), minus, plus));
			PanelSections.Upgrades(b, reader, title);
			var trader = title.Find("Trader Name BG");
			if (trader != null) reader.Skip(trader.gameObject);
			reader.Skip(CloseControl(view));
			if (view.helpToggle != null) reader.Use(view.helpToggle, ControlNodes.Toggle(view.helpToggle, () => GameText.Get("Label_Hints")));
			if (view.relocateButton != null)
				reader.Use(view.relocateButton, ControlNodes.Button(view.relocateButton, () => Loc.T("panels.relocate")));
			if (view.salvageButton != null)
				reader.Use(view.salvageButton, ControlNodes.Button(view.salvageButton, () => GameText.Get("ResourceInfo_Button_Salvage")));
			// Its workers, its upgrade, then the title bar's buttons.
			var layout = title.Find("HeaderImageArea/Residents and Upgrade Layout");
			if (layout != null) {
				reader.Read(layout.Find("ResidentGrid"));
				var upgrade = view.buildingProgression?.upgradeButton;
				if (upgrade != null) reader.Read(upgrade.transform);
				reader.Read(layout.Find("UpgradeInfo"));
				reader.Skip(layout);
			}
			reader.Read(title);
			Hints(b, view);
			b.PopContext();
		}

		// What the game writes over the goods and the merchants' tabs while Hints is on: a group after
		// the building's buttons. It draws them beside an example row of goods, which is left out.
		private static void Hints(GraphBuilder b, UIBuildingInfoWindowTradingPost view) {
			var panel = view.transform.Find("SizePivot/TraderPanel");
			if (panel == null) return;
			b.PushSection(GameText.Get("Label_Hints"));
			foreach (string place in new[] { "Tabs", "Scroll View/HelpContent" }) {
				var part = panel.Find(place);
				if (part == null || !part.gameObject.activeInHierarchy) continue;
				foreach (var text in part.GetComponentsInChildren<TMP_Text>(false))
					if (text.transform.parent.name.StartsWith("HelpMessage")) b.Text(text);
			}
			b.PopContext();
		}
	}
}
