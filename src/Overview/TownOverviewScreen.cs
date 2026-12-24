using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Overview {
	/// <summary>
	/// The game's town overview (<c>UITownOverview</c>), opened by the town centre and by the
	/// window keys: its tabs are the town, professions, resources, happiness, soldiers, crops,
	/// knowledge and policies. The tabs are the first stop, named by the game's titles; the open
	/// tab's page is the second, under the window's title, and is where the screen opens. A window
	/// key that turns to another page starts the screen afresh there; a tab pressed keeps the focus.
	///
	/// Escape presses the window's close button.
	/// </summary>
	public sealed class TownOverviewScreen: ViewScreen<UITownOverview> {
		// The page shown, as the screen's subject: a new object starts the screen afresh.
		private object _page = new object();
		private int _tab = -1;

		public override string Key => "overview.town";
		public override int Layer => Layers.Panel + 20;

		/// <summary>The overview and the knowledge tree, one of its pages: turning from one to the
		/// other is not opening a window.</summary>
		internal static readonly object Group = new object();
		internal override object WindowGroup => Group;
		internal override bool RestartTurnsPage => true;

		protected override UITownOverview Locate() {
			if (FfState.Scene != FfState.GameScene) return null;
			return FfState.Manager?.uiManager?.windowManager?.townOverviewWindow;
		}

		protected override bool IsShown(UITownOverview w) => w.isOpen && w.gameObject.activeInHierarchy;

		protected override object Subject(UITownOverview w) {
			int tab = (int)w.currentTab;
			if (tab != _tab) {
				_tab = tab;
				// A tab pressed here: the focus stays on it, and it says that it is selected.
				var pressed = (FarthestSight.UI.Navigation.Active as GraphNavigator)?.FocusedNodeId?.Reference as Toggle;
				if (pressed == null || pressed != ToggleOf(w, w.currentTab)) _page = new object();
			}
			return _page;
		}

		private static Toggle ToggleOf(UITownOverview w, UITownOverview.OverviewTab tab) {
			foreach (var (toggle, _, id) in Pages(w))
				if (id == tab) return toggle;
			return null;
		}

		// The page's heading says the window's name, on opening too.
		protected override string Title(UITownOverview w) => null;

		public override object InitialFocusStop => _tab;

		// What the panel under this window is of, to notice a line here that selects something (a worker of a
		// profession, a company's barracks). The game leaves this window over the panel of the one it
		// selected: beside it on the screen, behind it for the keyboard. So the window closes.
		private int _selected;

		public override void OnUpdate() {
			base.OnUpdate();
			var view = View;
			if (view == null) return;
			var selected = Panels.SelectionScreen.Open()?.targetObject;
			int id = selected != null ? selected.GetInstanceID() : 0;
			bool changed = id != 0 && id != _selected && _seen;
			_selected = id;
			_seen = true;
			if (changed && selected.GetComponent<TownCenter>() == null) Close(view);
		}

		private bool _seen;

		public override void OnPop() {
			base.OnPop();
			_seen = false;
		}

		protected override Component CloseControl(UITownOverview w) {
			foreach (var button in w.GetComponentsInChildren<Button>(false))
				if (button.name.IndexOf("Close", System.StringComparison.OrdinalIgnoreCase) >= 0) return button;
			return null;
		}

		// The tab buttons in the game's order, each with the tab that names it.
		private static IEnumerable<(Toggle toggle, UITownOverviewTab tab, UITownOverview.OverviewTab id)> Pages(UITownOverview w) {
			yield return (w.townButtonToggle, w.townCenterOverview, UITownOverview.OverviewTab.TOWN);
			yield return (w.professionButtonToggle, w.professionsOverview, UITownOverview.OverviewTab.PROFESSIONS);
			yield return (w.resourceButtonToggle, w.resourcesOverview, UITownOverview.OverviewTab.RESOURCES);
			yield return (w.happinessButtonToggle, w.happinessOverview, UITownOverview.OverviewTab.HAPPINESS);
			yield return (w.soldierButtonToggle, w.soldierOverview, UITownOverview.OverviewTab.SOLDIER);
			yield return (w.cropButtonToggle, w.cropOverview, UITownOverview.OverviewTab.CROPS);
			yield return (w.techButtonToggle, w.techTreeOverview, UITownOverview.OverviewTab.TECH);
			yield return (w.policyButtonToggle, w.policyOverview, UITownOverview.OverviewTab.POLICY);
		}

		private static string TabName(UITownOverviewTab tab) {
			if (tab == null) return null;
			if (tab.isTownCenterTab) return SaveManager.activeSettlementName;
			return string.IsNullOrEmpty(tab.titleLocalizationTag) ? null : GameText.Get(tab.titleLocalizationTag);
		}

		/// <summary>The tabs as the technology window reads them, which covers this one: Enter leaves
		/// it for a page here.</summary>
		internal static void TabsFromKnowledge(GraphBuilder b) {
			var w = FfState.Manager?.uiManager?.windowManager?.townOverviewWindow;
			if (w == null) return;
			b.BeginStop("tabs").PushContext(Loc.T("overview.tabs"));
			foreach (var (toggle, tab, id) in Pages(w)) {
				if (toggle == null || !toggle.gameObject.activeSelf) continue;
				var t = tab;
				var page = id;
				var node = GraphNodes.Tab(() => TabName(t), () => page == UITownOverview.OverviewTab.TECH, () => KnowledgeScreen.Leave(page));
				node.PressOnFocus = null;
				var key = ControlId.Structural("tab:" + page);
				b.AddItem(key, node);
				if (page == UITownOverview.OverviewTab.TECH) b.SetStart(key);
			}
			b.PopContext();
		}

		protected override void Build(GraphBuilder b, UITownOverview w) {
			b.BeginStop("tabs").PushContext(Loc.T("overview.tabs"));
			UITownOverviewTab open = null;
			foreach (var (toggle, tab, id) in Pages(w)) {
				if (toggle == null || !toggle.gameObject.activeInHierarchy) continue;
				var t = tab;
				var node = b.Tab(toggle, () => toggle.isOn, () => TabName(t));
				// Technology is a window of its own, over this one: only Enter opens it, or passing over
				// it to the next tab would leave the tabs.
				if (id == UITownOverview.OverviewTab.TECH) node.PressOnFocus = null;
				if (w.currentTab == id) {
					open = tab;
					b.SetStart(ControlNodes.Id(toggle));
				}
			}
			b.PopContext();
			var content = open != null ? open.content : null;
			if (content == null || !content.activeInHierarchy) return;
			b.BeginStop((int)w.currentTab).PushList(UiText.Of(w.title));
			OverviewPages.Read(b, w, content);
			b.PopContext();
		}
	}
}
