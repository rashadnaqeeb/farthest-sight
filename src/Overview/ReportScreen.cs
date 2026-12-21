using System;
using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using FarthestSight.UI.Tooltips;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Overview {
	/// <summary>
	/// The annual report (<c>UIReportWindow</c>). Two stops: the three pages as tabs, which show
	/// only icons, and the page, where the window opens.
	///
	/// Food and goods are tables of categories. Each category is a group, closed until Right opens
	/// it, with its items inside: the game opens one with a click, and scrolls. A line is the first
	/// cell, then each other after its column's name, zeros and dashes left out ("Protein, Consumed: 638").
	///
	/// The graph beside the table shows the years before for what the mouse rests on. It is on
	/// Space, a line a year.
	/// </summary>
	public sealed class ReportScreen: ViewScreen<UIReportWindow> {
		private string _page;

		public override string Key => "window.report";
		public override int Layer => Layers.Panel + 30;
		public override object InitialFocusStop => _page;

		protected override UIReportWindow Locate() =>
			FfState.Scene != FfState.GameScene ? null : FfState.Manager?.uiManager?.windowManager?.reportWindow;

		protected override bool IsShown(UIReportWindow view) => view.isOpen && view.gameObject.activeInHierarchy;

		// The window's own title: "Report For Last 12 Months".
		protected override string Title(UIReportWindow view) =>
			UiText.Of(view.transform.Find("GenericWindow/GenericTopBar/TitleArea")?.GetComponent<TMP_Text>())
			?? GameText.Get("UIAlertButtonAnnualReport_ButtonText");

		protected override Component CloseControl(UIReportWindow view) {
			foreach (var button in view.GetComponentsInChildren<Button>(false))
				if (button.name.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0) return button;
			return null;
		}

		protected override void Build(GraphBuilder b, UIReportWindow view) {
			b.BeginStop("tabs").PushContext(Loc.T("overview.tabs"));
			string open = null;
			foreach (var toggle in view.GetComponentsInChildren<Toggle>(false)) {
				string term = Page(toggle.transform.parent != null ? toggle.transform.parent.name : "");
				if (term == null) continue;
				var tab = toggle;
				b.Tab(tab, () => tab.isOn, () => GameText.Get(term));
				if (!tab.isOn) continue;
				open = term;
				b.SetStart(ControlNodes.Id(tab));
			}
			b.PopContext();
			var content = view.transform.Find("GenericWindow/WindowContent");
			if (open == null || content == null) return;
			_page = open;
			b.BeginStop(open).PushList(GameText.Get(open));
			var reader = new ViewReader(b).On<UIReportItem>(item => b.Line(item, () => Spoken.Join(UiText.Of(item.title), UiText.Of(item.amount))).WithDetails(Years(item)));
			foreach (var part in content.GetComponentsInChildren<Transform>(false))
				// The page's name, its tabs, and the graph.
				if (part.name == "SubTitle" || part.name == "Navigation Area" || part.name.StartsWith("Graph", StringComparison.Ordinal)) reader.Skip(part);
			foreach (var panel in content.GetComponentsInChildren<UIReportPanel>(false)) {
				var shown = panel;
				var list = shown.reportItemParent;
				if (list == null) continue;
				var heads = Heads(shown);
				reader.Skip(heads);
				reader.At(list, () => Categories(b, shown, Cells(heads)));
			}
			reader.Read(content);
			b.PopContext();
		}

		private static string Page(string place) =>
			place.Contains("Food") ? "ReportWindow_FoodProduction"
			: place.Contains("Item") ? "ReportWindow_GoodsAndMaterialsProduction"
			: place.Contains("Villager") ? "ReportWindow_VillagerInfo" : null;

		private static Transform Heads(UIReportPanel panel) {
			foreach (var part in panel.GetComponentsInChildren<Transform>(true))
				if (part.name == "Column Headers") return part;
			return null;
		}

		private static void Categories(GraphBuilder b, UIReportPanel panel, List<TMP_Text> heads) {
			foreach (var pair in panel.categoryToSortedItems) {
				var category = pair.Key;
				if (category == null || panel.invisibleCategories.Contains(category)) continue;
				if (pair.Value.Count == 0) {
					b.Line(category, () => Line(heads, category)).WithDetails(Years(category));
					continue;
				}
				var id = ControlId.Referenced(category, "report.category:" + category.GetInstanceID());
				b.BeginGroup(id, GraphNodes.Group(() => Line(heads, category), searchInside: true).WithDetails(Years(category)));
				if (b.IsExpanded(id))
					foreach (var item in pair.Value) {
						var shown = item;
						// Not Line on the object: the game hides the items of a category it has closed.
						if (shown != null) b.AddItem(ControlNodes.Id(shown), GraphNodes.Text(() => Line(heads, shown)).WithDetails(Years(shown)));
					}
				b.EndGroup();
			}
			foreach (var item in panel.staticBottomItems)
				if (item != null && item.gameObject.activeInHierarchy)
					b.Line(item, () => Spoken.Join(UiText.Of(item.title), UiText.Of(item.amount))).WithDetails(Years(item));
		}

		private static string Line(List<TMP_Text> heads, UIReportItem item) {
			var cells = Row(item, heads.Count);
			if (cells == null) return UiText.Of(item.title);
			var parts = new List<string> { UiText.Of(cells[0]) };
			for (int i = 1; i < cells.Count; i++) {
				string value = UiText.Of(cells[i])?.Trim();
				if (string.IsNullOrEmpty(value) || value == "0" || value == "--") continue;
				string name = TextUtil.WithoutColon(TextUtil.StripRichText(UiText.Of(heads[i])));
				parts.Add(string.IsNullOrWhiteSpace(name) ? value : name + ": " + value);
			}
			if (parts.Count == 1) parts.Add("0");
			return Spoken.Join(parts);
		}

		// The part of an item that holds as many texts as there are columns.
		private static List<TMP_Text> Row(UIReportItem item, int columns) {
			foreach (var part in item.GetComponentsInChildren<Transform>(true)) {
				var cells = Cells(part);
				if (cells.Count == columns) return cells;
			}
			return null;
		}

		// The texts directly under a row, in order.
		private static List<TMP_Text> Cells(Transform row) {
			var cells = new List<TMP_Text>();
			if (row == null) return cells;
			for (int i = 0; i < row.childCount; i++) {
				var text = row.GetChild(i).GetComponent<TMP_Text>();
				if (text != null) cells.Add(text);
			}
			return cells;
		}

		// ---- the years before ----

		// What the graph would show with the mouse on the item: a line a year, the latest first,
		// each line of the graph after its name in the legend ("Year 2: Produced 40, Consumed 90").
		private static Action Years(UIReportItem item) => Details.OfText(() => {
			var plots = ReportGraph.Of(item != null ? item.hoverCommand : null);
			if (plots == null) return null;
			var years = new SortedDictionary<int, List<string>>();
			for (int i = plots.Count - 1; i >= 0; i--) {
				string name = TextUtil.WithoutColon(TextUtil.StripRichText(plots[i].legendTitle));
				foreach (var point in plots[i].points) {
					// The year under way is drawn part of the way along.
					int year = Mathf.CeilToInt(point.x - 0.001f);
					if (!years.TryGetValue(year, out var said)) years[year] = said = new List<string>();
					int value = Mathf.RoundToInt(point.y);
					if (value != 0) said.Add(name + " " + value);
				}
			}
			var lines = new List<string>();
			foreach (var pair in years)
				lines.Insert(0, Loc.T("report.year", new { year = pair.Key, what = pair.Value.Count > 0 ? string.Join(", ", pair.Value) : "0" }));
			return lines.Count > 0 ? string.Join("\n", lines) : null;
		});
	}

	/// <summary>
	/// The figures behind the annual report's graph. The game works them out as it draws, when the
	/// mouse comes to an item: the mod makes the same call and takes what would be drawn, so
	/// nothing is drawn and the graph on the screen stays as it was.
	/// </summary>
	internal static class ReportGraph {
		private const string HarmonyId = "farthestsight.overview.report";
		private static HarmonyLib.Harmony _harmony;
		private static bool _taking;
		private static List<UILineGraph.LinePlot> _taken;

		internal static void Install() {
			if (_harmony != null) return;
			_harmony = new HarmonyLib.Harmony(HarmonyId);
			try {
				_harmony.Patch(AccessTools.Method(typeof(UILineGraph), nameof(UILineGraph.DrawGraph)), prefix: new HarmonyMethod(typeof(ReportGraph), nameof(Take)));
			} catch (Exception e) {
				Main.Log?.Error("[overview] report patch failed: " + e);
				Dispose();
			}
		}

		internal static void Dispose() {
			_harmony?.UnpatchSelf();
			_harmony = null;
			_taken = null;
		}

		internal static List<UILineGraph.LinePlot> Of(UIReportItemHoverCommand command) {
			if (command == null || _harmony == null) return null;
			_taken = null;
			_taking = true;
			try {
				command.Execute();
			} finally {
				_taking = false;
			}
			// As the mouse leaving does.
			command.Cleanup();
			command.detailsArea.RestoreDetailsDefault();
			var plots = _taken;
			_taken = null;
			return plots;
		}

		private static bool Take(List<UILineGraph.LinePlot> linePlots) {
			if (!_taking) return true;
			_taken = linePlots;
			return false;
		}
	}
}
