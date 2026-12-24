using System;
using System.Collections.Generic;
using System.Text;
using FarthestSight.Game;
using FarthestSight.Localization;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Overview {
	/// <summary>
	/// The knowledge tree (<c>UITechTreeOverview</c>), after the Civilization V mod's tech tree.
	///
	/// The tree is laid out as the game draws it: tiers in bands, tier 1 at the bottom, and the
	/// categories side by side. In grid mode (the default) the arrows move as the eye does: Left
	/// and Right along a row, Up and Down to the nearest technology in the next row, keeping to the
	/// column the player was last in across Left and Right. Space switches to tree mode: Up to what
	/// a technology unlocks, Down to what it needs, Left and Right among the technologies reached
	/// that way. Crossing into another tier or category says so first.
	///
	/// A technology reads its name, its state, its rank when it has several, and the game's
	/// description. Enter clicks it, as the game does; the game then holds the points spent until
	/// they are confirmed, by the Confirm button in the second stop or the dialog on closing.
	///
	/// The game draws the tree over the town overview and its tabs. The tabs are a stop here all the
	/// same: Enter on one closes the tree, as Escape does, and opens that page.
	///
	/// Escape is the game's: the window reads it itself, and asks about unconfirmed points.
	/// </summary>
	public sealed class KnowledgeScreen: ViewScreen<UITechTreeOverview> {
		private const string Prefix = "tech.";

		private bool _tree;

		// The technology focused at the last render, and what the moves since then leave behind:
		// the column grid mode keeps to, and the list Left and Right walk in tree mode.
		private int _last = -1;
		private float _column = float.NaN;
		private List<int> _siblings;

		public override string Key => "overview.knowledge";
		public override int Layer => Layers.Panel + 40;
		internal override object WindowGroup => TownOverviewScreen.Group;
		public override object InitialFocusStop => "tree";

		protected override UITechTreeOverview Locate() {
			if (FfState.Scene != FfState.GameScene) return null;
			return FfState.Manager?.techTreeManager?.uiTechTreeOverview;
		}

		protected override bool IsShown(UITechTreeOverview view) {
			if (view.isOpen && view.gameObject.activeInHierarchy) return true;
			if (_next != null && !view.isOpen) Follow();
			return false;
		}

		// The overview's page to open once the tree is closed.
		private static UITownOverview.OverviewTab? _next;

		/// <summary>From the tree, while it is open, to a page of the town overview. The game asks
		/// first about points that are not confirmed. False when the tree is not open.</summary>
		internal static bool Leave(UITownOverview.OverviewTab tab) {
			var view = Manager?.uiTechTreeOverview;
			if (view == null || !view.isOpen) return false;
			_next = tab;
			view.Close();
			return true;
		}

		// The tree is closed, and the overview with it: open the page asked for, before the map under
		// them is read.
		private static void Follow() {
			var tab = _next.Value;
			_next = null;
			var windows = FfState.Manager?.uiManager?.windowManager;
			if (windows == null) return;
			windows.OpenTownOverviewWindow();
			windows.townOverviewWindow.OpenTab(tab);
			ScreenManager.NoteArrival();
		}

		public override void OnUpdate() {
			base.OnUpdate();
			// The question about unconfirmed points was answered with Cancel: the player stays.
			if (_next != null && View != null && View.isOpen && !View.unsavedChangesModalRT.gameObject.activeInHierarchy) _next = null;
		}

		protected override string Title(UITechTreeOverview view) {
			string tag = FfState.Manager?.uiManager?.windowManager?.townOverviewWindow?.techTreeOverview?.titleLocalizationTag;
			return GameText.Get(string.IsNullOrEmpty(tag) ? "TechTree_KnowledgePoints" : tag);
		}

		// Escape is left to the game, which reads it in the window itself.
		public override IEnumerable<ElementAction> GetActions() { yield break; }
		public override bool AllowsGameKey(KeyCode key) => key == KeyCode.Escape;

		private static TechTreeManager Manager => FfState.Manager?.techTreeManager;

		// ---- the layout ----

		private sealed class Tech {
			public int Id;
			public float X;
			public int Row;
			public int Tier;
			public string Category;
			public int[] Prereqs;
			public TechTreeNode Node;
		}

		// The technologies as the game draws them, read fresh: rows from the top, each left to right.
		private static List<List<Tech>> Rows(UITechTreeOverview view, Dictionary<int, Tech> byId) {
			var tm = Manager;
			var all = new List<(Tech tech, float y)>();
			foreach (var node in view.GetComponentsInChildren<TechTreeNode>(true)) {
				int id = node.GetId();
				if (!tm.GetTechTreeNodeData(id, out var icon, out int tier, out _, out _, out _, out int[] prereqs, out _)) continue;
				var at = view.transform.InverseTransformPoint(node.transform.position);
				var tech = new Tech { Id = id, X = at.x, Tier = tier, Category = Category(icon), Prereqs = prereqs ?? new int[0], Node = node };
				all.Add((tech, Mathf.Round(at.y)));
				byId[id] = tech;
			}
			all.Sort((a, b) => a.y != b.y ? b.y.CompareTo(a.y) : a.tech.X.CompareTo(b.tech.X));
			var rows = new List<List<Tech>>();
			float rowY = float.NaN;
			foreach (var (tech, y) in all) {
				if (y != rowY) {
					rows.Add(new List<Tech>());
					rowY = y;
				}
				tech.Row = rows.Count - 1;
				rows[rows.Count - 1].Add(tech);
			}
			return rows;
		}

		// The category a technology's icon is tinted for (UITechTreeNode.SetCategoryTint).
		private static string Category(Sprite icon) {
			string name = icon != null ? icon.name : "";
			if (name.StartsWith("ICN_AG")) return "agriculture";
			if (name.StartsWith("ICN_ECO")) return "economy";
			if (name.StartsWith("ICN_CIV")) return "civic";
			if (name.StartsWith("ICN_MIL")) return "military";
			if (name.StartsWith("ICN_IND")) return "industry";
			return null;
		}

		// ---- the build ----

		protected override void Build(GraphBuilder b, UITechTreeOverview view) {
			if (view.unsavedChangesModalRT != null && view.unsavedChangesModalRT.gameObject.activeInHierarchy) {
				b.BeginStop("unsaved");
				new ViewReader(b).Read(view.unsavedChangesModalRT);
				return;
			}
			var byId = new Dictionary<int, Tech>();
			var rows = Rows(view, byId);
			if (byId.Count == 0) return;
			int focused = Focused();
			if (focused != _last && byId.TryGetValue(focused, out var to)) {
				Moved(_last >= 0 && byId.TryGetValue(_last, out var from) ? from : null, to, byId);
				_last = focused;
			}

			TownOverviewScreen.TabsFromKnowledge(b);
			b.BeginStop("tree");
			// A level of no name: the tree is no list to announce.
			b.PushContext(null, positions: false);
			Tech start = null;
			// Declared from tier 1 up, so searching and Home start where the game starts.
			for (int r = rows.Count - 1; r >= 0; r--)
				foreach (var tech in rows[r]) {
					var id = Id(tech.Id);
					b.AddNode(id, Node(tech));
					if (start == null && Available(tech.Id)) start = tech;
				}
			b.SetStart(Id((start ?? rows[rows.Count - 1][0]).Id));
			foreach (var row in rows)
				foreach (var tech in row)
					if (_tree) TreeEdges(b, tech, byId, focused);
					else GridEdges(b, tech, rows, focused);
			b.PopContext();

			b.BeginStop("points").PushContext(GameText.Get("TechTree_KnowledgePoints"));
			b.AddItem(ControlId.Structural("points.available"), GraphNodes.Text(() => UiText.Of(view.knowledgePointsField)));
			b.AddItem(ControlId.Structural("points.used"), GraphNodes.Text(() => UiText.Of(view.knowledgePointsUsedField)));
			if (view.kpsUsedButtonConfirm != null) b.AddItem(ControlNodes.Id(view.kpsUsedButtonConfirm), ControlNodes.Button(view.kpsUsedButtonConfirm));
			if (view.kpsUsedButtonUndo != null) b.AddItem(ControlNodes.Id(view.kpsUsedButtonUndo), ControlNodes.Button(view.kpsUsedButtonUndo));
			b.PopContext();
		}

		private static ControlId Id(int tech) => ControlId.Structural(Prefix + tech);

		private static int Focused() {
			var key = (Navigation.Active as GraphNavigator)?.FocusedNodeId?.StructuralKey as string;
			return key != null && key.StartsWith(Prefix) && int.TryParse(key.Substring(Prefix.Length), out int id) ? id : -1;
		}

		// What a move from one technology to another leaves for the next: a move along a row sets
		// the column, a move up or down keeps it; a move to what a technology unlocks or needs makes
		// those the list Left and Right walk.
		private void Moved(Tech from, Tech to, Dictionary<int, Tech> byId) {
			if (from == null || from.Row == to.Row) _column = to.X;
			if (from == null) _siblings = null;
			else if (Array.IndexOf(to.Prereqs, from.Id) >= 0) _siblings = Children(from.Id, byId);
			else if (Array.IndexOf(from.Prereqs, to.Id) >= 0) _siblings = Parents(from, byId);
			else if (_siblings == null || !_siblings.Contains(to.Id)) _siblings = null;
		}

		private static List<int> Children(int id, Dictionary<int, Tech> byId) {
			var list = new List<Tech>();
			foreach (var tech in byId.Values)
				if (Array.IndexOf(tech.Prereqs, id) >= 0) list.Add(tech);
			return ByColumn(list);
		}

		private static List<int> Parents(Tech tech, Dictionary<int, Tech> byId) {
			var list = new List<Tech>();
			foreach (int id in tech.Prereqs)
				if (byId.TryGetValue(id, out var parent)) list.Add(parent);
			return ByColumn(list);
		}

		private static List<int> ByColumn(List<Tech> list) {
			list.Sort((a, b) => a.X.CompareTo(b.X));
			return list.ConvertAll(t => t.Id);
		}

		private void GridEdges(GraphBuilder b, Tech tech, List<List<Tech>> rows, int focused) {
			var row = rows[tech.Row];
			int at = row.IndexOf(tech);
			if (at > 0) Edge(b, tech, GraphDir.Left, row[at - 1]);
			if (at < row.Count - 1) Edge(b, tech, GraphDir.Right, row[at + 1]);
			float column = tech.Id == focused && !float.IsNaN(_column) ? _column : tech.X;
			if (tech.Row > 0) Edge(b, tech, GraphDir.Up, Nearest(rows[tech.Row - 1], column));
			if (tech.Row < rows.Count - 1) Edge(b, tech, GraphDir.Down, Nearest(rows[tech.Row + 1], column));
		}

		private void TreeEdges(GraphBuilder b, Tech tech, Dictionary<int, Tech> byId, int focused) {
			var up = Children(tech.Id, byId);
			var down = Parents(tech, byId);
			if (up.Count > 0) Edge(b, tech, GraphDir.Up, Nearest(up, byId, tech.X));
			if (down.Count > 0) Edge(b, tech, GraphDir.Down, Nearest(down, byId, tech.X));
			// Left and Right walk the list the player came by; else the others unlocked by the
			// technology's first need.
			var siblings = tech.Id == focused && _siblings != null && _siblings.Contains(tech.Id) ? _siblings
				: down.Count > 0 ? Children(down[0], byId) : null;
			if (siblings == null) return;
			int at = siblings.IndexOf(tech.Id);
			if (at > 0) Edge(b, tech, GraphDir.Left, byId[siblings[at - 1]]);
			if (at >= 0 && at < siblings.Count - 1) Edge(b, tech, GraphDir.Right, byId[siblings[at + 1]]);
		}

		private static Tech Nearest(List<Tech> row, float x) {
			Tech best = null;
			foreach (var tech in row)
				if (best == null || Math.Abs(tech.X - x) < Math.Abs(best.X - x)) best = tech;
			return best;
		}

		private static Tech Nearest(List<int> ids, Dictionary<int, Tech> byId, float x) =>
			Nearest(ids.ConvertAll(id => byId[id]), x);

		// An edge, with the tier and the category it crosses into said first.
		private static void Edge(GraphBuilder b, Tech from, GraphDir dir, Tech to) {
			string tier = to.Tier != from.Tier ? Loc.T("knowledge.tier", new { tier = to.Tier }) : null;
			string category = to.Category != from.Category && to.Category != null ? Loc.T("knowledge.category." + to.Category) : null;
			b.Connect(Id(from.Id), dir, Id(to.Id), Spoken.Join(tier, category));
		}

		// ---- a technology ----

		private NodeVtable Node(Tech tech) {
			int id = tech.Id;
			var node = tech.Node;
			return new NodeVtable {
				Announcements = new[] {
					GraphNodes.LabelPart(() => Name(id)),
					new NodeAnnouncement(() => Spoken.Join(Rank(id), Status(id)), kind: AnnouncementKinds.Value),
					GraphNodes.TooltipPart(() => Description(id)),
				},
				OnActivate = () => ControlNodes.Click(node),
				StateText = ControlNodes.Unrefused(() => Spoken.Join(Rank(id), Status(id), Loc.T("knowledge.points", new { count = Manager?.knowledgePoints ?? 0 }))),
				OnDetails = ToggleMode,
				Shows = () => node,
				// Sideways only: a step past the end of a row goes round it, and Up and Down stop.
				Column = 0,
			}.WithDeadClick(() => Refusal(id));
		}

		private void ToggleMode() {
			_tree = !_tree;
			Audio.InterfaceSounds.ButtonPress();
			Tts.Speak(Loc.T(_tree ? "knowledge.mode.tree" : "knowledge.mode.grid"), interrupt: true);
		}

		private static string Name(int id) => GameText.Get("TechTree_Tech" + id.ToString().PadLeft(3, '0'));

		private static bool Data(int id, out int tier, out TechTreeNodeData.State state, out int ranks, out int rank, out int[] prereqs) {
			var tm = Manager;
			tier = 0; state = TechTreeNodeData.State.Unknown; ranks = 1; rank = 0; prereqs = null;
			return tm != null && tm.GetTechTreeNodeData(id, out _, out tier, out state, out ranks, out rank, out prereqs, out _);
		}

		private static bool Researched(TechTreeNodeData.State state, int ranks, int rank) =>
			state == TechTreeNodeData.State.Active || rank >= ranks;

		private static bool Available(int id) =>
			Data(id, out _, out var state, out int ranks, out int rank, out _) && state == TechTreeNodeData.State.PrereqsMet && rank < ranks;

		// Researched, available, or locked and what it needs: the technologies not yet researched,
		// and the town centre's tier or the knowledge invested, as the game's tooltip lists them.
		private static string Status(int id) {
			if (!Data(id, out int tier, out var state, out int ranks, out int rank, out int[] prereqs)) return null;
			if (Researched(state, ranks, rank)) return Loc.T("knowledge.status.researched");
			if (state == TechTreeNodeData.State.PrereqsMet) return Loc.T("knowledge.status.available");
			var needs = new List<string>();
			if (prereqs != null)
				foreach (int need in prereqs)
					if (Data(need, out _, out var s, out int r, out int n, out _) && !Researched(s, r, n)) needs.Add(Name(need));
			var tm = Manager;
			if (tier > tm.tcTier) {
				string building = GameText.Get("BuildersData_DisplayName_TownCenter");
				needs.Add(tm.tcTier == 0 && tier == 1
					? Loc.T("knowledge.needs.building", new { tier, building })
					: Loc.T("knowledge.needs.either", new { tier, building, points = tm.GetKnowledgePointsToUnlockTier(tier) }));
			}
			string locked = Loc.T("knowledge.status.locked");
			return needs.Count == 0 ? locked : Spoken.Join(locked, Loc.T("knowledge.needs", new { what = Spoken.Join(needs) }));
		}

		private static string Rank(int id) {
			if (!Data(id, out _, out _, out int ranks, out int rank, out _) || ranks <= 1) return null;
			return Loc.T("knowledge.rank", new { rank, ranks });
		}

		// Why Enter would do nothing: what the game's tooltip says then.
		private static string Refusal(int id) {
			if (!Data(id, out _, out var state, out int ranks, out int rank, out _)) return null;
			if (Researched(state, ranks, rank)) return Loc.T("knowledge.status.researched");
			if (state != TechTreeNodeData.State.PrereqsMet) return Status(id);
			if (Manager.knowledgePoints <= 0) return GameText.Get("TechTree_KnowledgeNeeded");
			return null;
		}

		// The game's description, its lines read as one: the effects, and the next rank's.
		private static string Description(int id) {
			string text = Manager?.GetTechTreeNodeDescription(id);
			if (string.IsNullOrEmpty(text)) return null;
			var said = new StringBuilder();
			foreach (string paragraph in TextUtil.Paragraphs(text)) {
				string line = TextUtil.StripRichText(paragraph);
				if (said.Length > 0) said.Append(said[said.Length - 1] == ':' ? " " : ", ");
				said.Append(line);
			}
			return said.ToString();
		}
	}
}
