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
	/// tab's page is the second, read from the live window. A new tab starts the screen afresh, named
	/// by the window's title.
	///
	/// Escape presses the window's close button.
	/// </summary>
	public sealed class TownOverviewScreen: ViewScreen<UITownOverview> {
		private static readonly object[] Tabs = MakeTabs();

		private static object[] MakeTabs() {
			var tabs = new object[8];
			for (int i = 0; i < tabs.Length; i++) tabs[i] = new object();
			return tabs;
		}

		public override string Key => "overview.town";
		public override int Layer => Layers.Panel + 20;

		protected override UITownOverview Locate() {
			if (FfState.Scene != FfState.GameScene) return null;
			return FfState.Manager?.uiManager?.windowManager?.townOverviewWindow;
		}

		protected override bool IsShown(UITownOverview w) => w.isOpen && w.gameObject.activeInHierarchy;

		protected override object Subject(UITownOverview w) {
			int tab = (int)w.currentTab;
			return tab >= 0 && tab < Tabs.Length ? Tabs[tab] : null;
		}

		protected override string Title(UITownOverview w) => UiText.Of(w.title);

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

		protected override void Build(GraphBuilder b, UITownOverview w) {
			b.BeginStop("tabs");
			UITownOverviewTab open = null;
			foreach (var (toggle, tab, id) in Pages(w)) {
				if (toggle == null || !toggle.gameObject.activeInHierarchy) continue;
				var t = tab;
				b.Tab(toggle, () => toggle.isOn, () => TabName(t));
				if (w.currentTab == id) {
					open = tab;
					b.SetStart(ControlNodes.Id(toggle));
				}
			}
			var content = open != null ? open.content : null;
			if (content == null || !content.activeInHierarchy) return;
			b.BeginStop("page");
			OverviewPages.Reader(b, w.currentTab, content).Read(content.transform);
		}
	}
}
