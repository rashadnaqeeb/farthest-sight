using System;
using System.Collections.Generic;
using System.Globalization;
using FarthestSight.Audio;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The map while one of the game's box tools is on: harvest (mark resources for gathering),
	/// clear (mark things to be cleared away) and manage (walls, roads, decorations and the rest).
	/// The game selects with a box dragged on the screen; here the box is two corners on the grid,
	/// set with Space as a field is, and the game is handed that rectangle on the ground
	/// (<see cref="GamePointer.Selecting"/>) through its own "area selected" signal, so its
	/// selection, sounds and panels follow as for a drag.
	///
	/// Space sets the first corner on the cursor's cell, then selects from it to the cursor and says
	/// what the box caught, whatever the cursor's size.
	/// Shift+Space does the same, but takes things out, as the game's Shift does. Escape with a
	/// corner set clears it; otherwise it is the game's, which turns the tool off.
	///
	/// Enter takes the box to the cursor, or with no corner set the cursor's own cell or the big
	/// cursor's whole square, does the tool's work on it and turns the tool off. For harvest the marking is the work; for clear
	/// Enter presses the game's Clear button too. Managing has several things to do, so there Enter
	/// goes to the game's panel to choose one, and the tool goes off once that is done.
	///
	/// Shift+Enter takes the same box back out and turns the tool off too, unless something is
	/// still selected, which turning it off would drop. With the clear tool it lifts the marks for
	/// clearing as well.
	///
	/// The readout leads with what Enter would take (<see cref="Facts"/>).
	///
	/// F opens the tool's filters: which kinds of thing it selects.
	/// </summary>
	internal sealed class BoxMode: FollowingMode {
		public const string Remove = "map.box.remove";
		public const string RemoveBox = "map.box.removeBox";
		public const string Filters = "map.box.filters";

		private readonly StackState _state;
		private Vector2Int? _corner;

		internal BoxMode(StackState state) {
			_state = state ?? throw new ArgumentNullException(nameof(state));
		}

		/// <summary>Whether <paramref name="state"/> is one of the game's box tools.</summary>
		internal static bool Is(StackState state) => state is Input_HarvestArea || state is Input_ClearArea || state is Input_ManageMode;

		internal override string Closed => Ended(Name, true);

		internal override bool Follows(StackState state) => ReferenceEquals(state, _state);

		private static GameManager Game => FarthestSight.Game.FfState.Manager;

		// The tool's name, as the title of its window ("HARVEST" there).
		private string Name {
			get {
				string term = _state is Input_HarvestArea ? "HarvestArea" : _state is Input_ClearArea ? "ClearArea" : "ManageBuildings";
				string name = FarthestSight.Game.GameText.Get(term);
				return name != null ? CultureInfo.CurrentCulture.TextInfo.ToTitleCase(name.ToLower(CultureInfo.CurrentCulture)) : null;
			}
		}

		public override void OnEnter() {
			// The big cursor's readout already leads with the tool's name.
			Tts.Speak(Spoken.Join(SettlementMap.Cursor.Radius > 0 ? null : Name, SettlementMap.Cursor.Describe()), interrupt: false);
		}

		public override bool Takes(string modeKey) => base.Takes(modeKey) || modeKey == Remove || modeKey == RemoveBox || modeKey == Filters;

		public override bool OnKey(string actionKey) {
			switch (actionKey) {
				case Placement.Actions.Place:
					Corner(remove: false);
					return true;
				case Placement.Actions.Finish:
					Take(remove: false);
					return true;
				case Remove:
					Corner(remove: true);
					return true;
				case RemoveBox:
					Take(remove: true);
					return true;
				case Filters:
					OpenFilters();
					return true;
			}
			return false;
		}

		public override bool OnCancel() {
			if (_corner != null) {
				_corner = null;
				InterfaceSounds.ButtonPress();
				Tts.Speak(Loc.T("map.area.cleared"), interrupt: true);
				return true;
			}
			string name = Name;
			Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
			Tts.Speak(Loc.T("map.place.finished", new { name }), interrupt: true);
			return true;
		}

		// The count after a box, said once the game has finished selecting: harvest marks trees
		// over a few frames and calls back (without trees, or unmarking, it is done at once, and
		// the callback has gone before it can be wrapped: the frame limit ends the wait). Clear and
		// manage may take a frame for trees.
		private Func<string> _report;
		private bool _reportReady;
		private int _reportSince;
		private const int ReportMinFrames = 2, ReportMaxFrames = 10;

		// Enter's box: the tool goes off once its report is said. For managing, once the player has
		// done something with the selection, which empties it. A box taken out leaves the tool on
		// while something is still selected.
		private bool _finishing;
		private bool _takingOut;
		private bool _acting;

		private int Selected => Game?.uiManager?.objectSelection?.selectedObjs?.Count ?? 0;

		private void TurnOff() {
			_finishing = _acting = false;
			Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
		}

		internal override void Tick() {
			// Not while the game asks about the salvage: its question is on top of the tool then.
			if (_acting && Selected == 0 && ReferenceEquals(FarthestSight.Game.FfState.InputState, _state)) {
				TurnOff();
				return;
			}
			if (_report == null) return;
			int frames = Time.frameCount - _reportSince;
			if (frames < ReportMinFrames || (!_reportReady && frames < ReportMaxFrames)) return;
			var report = _report;
			_report = null;
			Tts.Speak(report(), interrupt: true);
			if (!_finishing) return;
			_finishing = false;
			if (_takingOut && Selected > 0) return;
			if (_state is Input_ManageMode && Selected > 0) {
				_acting = true;
				UI.Navigation.FocusStop(SelectionStop);
			} else TurnOff();
		}

		public override void OnLeave(MapModeEnd end) {
			_report = null;
		}

		// The tool's window: the game's checkbox for each kind of thing it selects.
		private UISelectModeToggleWindow Window {
			get {
				var windows = Game?.uiManager?.windowManager;
				if (windows == null) return null;
				return _state is Input_HarvestArea ? windows.harvestToggleWindow
					: _state is Input_ClearArea ? windows.clearToggleWindow : windows.manageModeToggleWindow;
			}
		}

		private void OpenFilters() {
			var window = Window;
			FarthestSight.Input.TypedText.SpendKey(); // its own letter would start a search in the list
			Screens.PartScreen.Open(Loc.T("map.bind.box.filters"),
				() => window != null && window.gameObject.activeInHierarchy && ReferenceEquals(SettlementMap.Modes.Current, this),
				b => {
					// Its title is the tool's name, already said. Its body and control strip tell how to
					// drag with the mouse: not the mod's keys.
					var reader = new ViewReader(b).Skip(window.titleText, window.bodyText);
					if (window.ControlDisplay != null) reader.Skip(window.ControlDisplay);
					reader.Read(window.transform);
				});
		}

		private const string SelectionStop = "box.tool";

		/// <summary>The map's first HUD stop while something is selected for clearing or managing:
		/// the game's panel for it (Clear and Cancel; or prioritise, salvage, upgrade and rebuild with
		/// their costs), named for the tool.</summary>
		internal static void RegisterHud() {
			SettlementMap.Hud.Add(SelectionStop, 0, b => {
				if (!(SettlementMap.Modes.Current is BoxMode mode)) return;
				var selection = Game?.uiManager?.objectSelection;
				if (selection == null) return;
				b.PushList(mode.Name);
				foreach (var panel in new[] { selection.clearSelectionParent, selection.manageWallsParent })
					if (panel != null && panel.gameObject.activeInHierarchy) {
						var reader = new ViewReader(b);
						Cost(b, reader, selection.wallUpgradeCostHeaderText, selection.wallUpgradeCostItemsParent);
						Cost(b, reader, selection.wallRebuildCostHeaderText, selection.wallRebuildCostItemsParent);
						reader.Read(panel);
					}
				b.PopContext();
			});
		}

		// What upgrading or rebuilding the selection costs: icons with a number, under a heading.
		private static void Cost(GraphBuilder b, ViewReader reader, TMPro.TMP_Text heading, RectTransform items) {
			if (heading == null || items == null) return;
			reader.Skip(heading);
			reader.At(items, () => b.Line(items, () => {
				var goods = new List<string>();
				foreach (var entry in items.GetComponentsInChildren<UIConstructionItemCountEntry>(false))
					if (entry.item != null) goods.Add(FarthestSight.Game.Costs.Material(entry.item, Mathf.RoundToInt(entry.neededCount)));
				return goods.Count == 0 ? null : TextUtil.WithoutColon(UiText.Of(heading)) + ": " + Spoken.Join(goods);
			}));
		}

		/// <summary>The readout's lead: what Enter would take now. With a corner set, the size of the
		/// box from it to the cursor and what is in it; with the big cursor, what is in its square.
		/// Null for the one cell with no corner set, which reads itself.</summary>
		internal string Facts() {
			var here = SettlementMap.Cursor.Position;
			if (_corner == null && SettlementMap.Cursor.Radius == 0) return null;
			var (from, to) = Box(here);
			string size = null;
			if (_corner != null) {
				var across = Size(from, to);
				size = Loc.T("map.place.size", new { width = across.x, depth = across.y });
			}
			return Spoken.Join(size, BoxPreview.Of(_state, Name, Ground(from, to)));
		}

		// The box Enter takes: from the corner to the cursor, or with none set the cursor's square.
		private (Vector2Int from, Vector2Int to) Box(Vector2Int here) {
			if (_corner != null) return (_corner.Value, here);
			int radius = SettlementMap.Cursor.Radius;
			var reach = new Vector2Int(radius, radius);
			return (here - reach, here + reach);
		}

		private static Vector2Int Size(Vector2Int a, Vector2Int b) =>
			new Vector2Int(Mathf.Abs(a.x - b.x) + 1, Mathf.Abs(a.y - b.y) + 1);

		// The ground of the box between two corners, both in it.
		private static Rect Ground(Vector2Int from, Vector2Int to) {
			var a = MapGrid.Rect(Vector2Int.Min(from, to));
			var b = MapGrid.Rect(Vector2Int.Max(from, to));
			return Rect.MinMaxRect(a.xMin, a.yMin, b.xMax, b.yMax);
		}

		// Space: the first corner, then the box to the cursor.
		private void Corner(bool remove) {
			if (_finishing) return; // Enter's box is still being taken
			var here = SettlementMap.Cursor.Position;
			if (_corner == null) {
				_acting = false;
				_corner = here;
				InterfaceSounds.SetCorner();
				Tts.Speak(Loc.T("map.area.corner"), interrupt: true);
				return;
			}
			Select(_corner.Value, here, remove, act: false);
		}

		// Enter: the box to the cursor, or the cursor's square, and the tool's work on it.
		private void Take(bool remove) {
			if (_finishing) return;
			var (from, to) = Box(SettlementMap.Cursor.Position);
			Select(from, to, remove, act: true);
		}

		private void Select(Vector2Int from, Vector2Int to, bool remove, bool act) {
			_acting = false;
			_corner = null;
			var area = Ground(from, to);
			var size = Size(from, to);
			bool harvest = _state is Input_HarvestArea;
			// What is marked or selected already: the report names what this box changes.
			var before = new HashSet<GameObject>(harvest ? MarkedIn(area) : Chosen);
			// The signal the game's drag ends with: the tool selects at once.
			var machine = Game.inputManager.inputStateMachine;
			GamePointer.Selecting(area, remove, () => machine.PushGlobalSignal(new AreaSelectedSignal(Vector2.zero, Vector2.one)));
			_reportSince = Time.frameCount;
			_reportReady = !harvest || remove;
			_finishing = act;
			_takingOut = remove;
			var lifted = act && remove && _state is Input_ClearArea ? BoxPreview.LiftClearing(area) : new List<GameObject>();
			if (!_reportReady) {
				// Harvest marks in a coroutine that ends with the tool's callback.
				var terrain = Game.terrainManager;
				var callback = terrain.selectionCallback;
				terrain.selectionCallback = rect => {
					callback?.Invoke(rect);
					_reportReady = true;
				};
			}
			string across = Loc.T("map.place.size", new { width = size.x, depth = size.y });
			_report = () => Spoken.Join(across, Report(harvest ? MarkedIn(area) : Chosen, before, lifted, remove, act));
		}

		private static List<GameObject> Chosen {
			get {
				var chosen = Game?.uiManager?.objectSelection?.selectedObjs;
				return chosen != null ? new List<GameObject>(chosen) : new List<GameObject>();
			}
		}

		// What a box did, by name: what it marked, selected, cleared or took out. After clear and
		// manage also all that is selected now, which the tool's panel will act on. Its sound is what
		// came of it: selecting alone is a button's.
		private string Report(List<GameObject> now, HashSet<GameObject> before, List<GameObject> lifted, bool remove, bool act) {
			bool harvest = _state is Input_HarvestArea;
			if (remove) {
				var gone = new HashSet<GameObject>(before);
				gone.ExceptWith(now);
				gone.UnionWith(lifted);
				if (gone.Count == 0) InterfaceSounds.NothingChanged();
				else if (harvest || lifted.Count > 0) InterfaceSounds.RemoveMarks();
				else InterfaceSounds.ButtonPress();
				string taken = Told(harvest || lifted.Count > 0 ? "map.box.unmarked" : "map.box.removed", gone) ?? Loc.T("map.box.nothing.remove");
				return harvest ? taken : Spoken.Join(taken, Told("map.box.selected", now));
			}
			if (act && _state is Input_ClearArea) {
				string cleared = Clear();
				if (cleared == null) InterfaceSounds.NothingChanged();
				else if (!ControlNodes.Refused) InterfaceSounds.Clear();
				return cleared ?? Nothing();
			}
			var added = now.FindAll(thing => !before.Contains(thing));
			if (added.Count == 0) InterfaceSounds.NothingChanged();
			else if (harvest) InterfaceSounds.MarkHarvest();
			else InterfaceSounds.ButtonPress();
			if (harvest) return Told("map.box.marked", added) ?? Nothing();
			return Spoken.Join(added.Count == 0 ? Nothing() : null, Told("map.box.selected", now));
		}

		private static string Told(string key, IEnumerable<GameObject> things) {
			string named = BoxPreview.Named(things);
			return string.IsNullOrEmpty(named) ? null : Loc.T(key, new { things = named });
		}

		// A box that took nothing says which kinds the tool takes, unless it takes them all: managing
		// starts with walls alone, and a shelter in the box is passed over.
		private string Nothing() {
			string report = BoxPreview.NothingFor(_state);
			var on = new List<string>();
			bool all = true;
			var window = Window;
			if (window != null)
				foreach (var toggle in window.GetComponentsInChildren<UnityEngine.UI.Toggle>(false))
					if (toggle.isOn) on.Add(ControlLabels.Of(toggle));
					else all = false;
			if (all) return report;
			return Spoken.Join(report, Loc.T("map.bind.box.filters") + ": " + (on.Count > 0 ? Spoken.Join(on) : Loc.T("common.value.off")));
		}

		// Press the game's Clear button for the whole selection. Returns what it takes, named, or null
		// for nothing: some things it leaves alone, and some are being cleared already.
		private static string Clear() {
			var selection = Game?.uiManager?.objectSelection;
			if (selection == null || selection.clearSelectionParent == null) return null;
			// Named before the press, which destroys ruins and build sites.
			string taken = Told("map.box.cleared", Chosen.FindAll(thing => thing != null && BoxPreview.Clearable(thing) && !BoxPreview.BeingCleared(thing)));
			if (taken == null) return null;
			foreach (var button in selection.clearSelectionParent.GetComponentsInChildren<UnityEngine.UI.Button>(false))
				if (button.name == "Clear Selection Button") {
					ControlNodes.Click(button);
					return taken;
				}
			Main.Log?.Error("[map] the clear tool's button was not found");
			return null;
		}

		// Everything the harvest tool can mark, whatever its filters.
		private static readonly string[] HarvestTags = { "TreeResource", "LogsResource", "StoneResource", "BerriesResource", "BushResource", "ClayResource" };

		// The things in the rectangle marked for harvest: trees (an object of their own once marked),
		// logs, stone, bushes, berries, clay. The game has animals and build sites set to be harvested
		// too, which are not the tool's.
		private static List<GameObject> MarkedIn(Rect area) {
			var marked = new List<GameObject>();
			var terrain = Game?.terrainManager;
			if (terrain == null) return marked;
			foreach (string tag in HarvestTags)
				foreach (var obj in terrain.GetObjectsInRect(tag, area)) {
					var resource = obj != null ? obj.GetComponent<Resource>() : null;
					if (resource != null && !resource.setToBeCleared && resource.IsSetToBeHarvested()) marked.Add(obj);
				}
			return marked;
		}
	}
}
