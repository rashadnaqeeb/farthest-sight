using System;
using System.Globalization;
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
	/// Space sets the first corner on the cursor's cell (the game's grid tick), then selects from it
	/// to the cursor (the game's click, then what the box caught), whatever the cursor's size.
	/// Shift+Space does the same, but takes things out, as the game's Shift does. Escape with a
	/// corner set clears it; otherwise it is the game's, which turns the tool off.
	///
	/// Enter takes the box to the cursor, or the cursor's own cell with no corner set, does the
	/// tool's work on it and turns the tool off. For harvest the marking is the work; for clear
	/// Enter presses the game's Clear button too. Managing has several things to do, so there Enter
	/// goes to the game's panel to choose one, and the tool goes off once that is done.
	///
	/// With the big cursor and no corner set, Enter takes the cursor's whole square and the tool
	/// stays on, so a forest is swept square by square. Shift+Enter takes the same box back out, and
	/// never closes the tool; with the clear tool it lifts the marks for clearing too.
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
		internal static bool IsTool(StackState state) => state is Input_HarvestArea || state is Input_ClearArea || state is Input_ManageMode;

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

		// Enter's box: once its report is said, managing goes to its panel, and the tool goes off
		// unless it stays on for the next square. For managing it goes off once the player has done
		// something with the selection, which empties it.
		private bool _finishing;
		private bool _staying;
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
			if (_state is Input_ManageMode && Selected > 0) {
				_acting = !_staying;
				UI.Navigation.FocusStop(SelectionStop);
			} else if (!_staying) TurnOff();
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
					if (panel != null && panel.gameObject.activeInHierarchy) new ViewReader(b).Read(panel);
				b.PopContext();
			});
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
				FarthestSight.Game.GameSounds.Grid();
				Tts.Speak(Loc.T("map.area.corner"), interrupt: true);
				return;
			}
			Select(_corner.Value, here, remove, act: false, stay: true);
		}

		// Enter: the box to the cursor, or the cursor's square, and the tool's work on it.
		private void Take(bool remove) {
			// Sweeping, the next square may come before the last one is reported: they are reported together.
			if (_finishing && !_staying) return;
			bool square = _corner == null && SettlementMap.Cursor.Radius > 0;
			var (from, to) = Box(SettlementMap.Cursor.Position);
			Select(from, to, remove, act: true, stay: square || remove);
		}

		private void Select(Vector2Int from, Vector2Int to, bool remove, bool act, bool stay) {
			_acting = false;
			_corner = null;
			var area = Ground(from, to);
			var size = Size(from, to);
			bool finish = act && !remove;
			bool harvest = _state is Input_HarvestArea;
			int before = harvest ? MarkedIn(area) : 0;
			// The signal the game's drag ends with: the tool selects at once.
			var machine = Game.inputManager.inputStateMachine;
			GamePointer.Selecting(area, remove, () => machine.PushGlobalSignal(new AreaSelectedSignal(Vector2.zero, Vector2.one)));
			// The game's drag ends silently; its click marks the box taken.
			FarthestSight.Game.GameSounds.Click();
			_reportSince = Time.frameCount;
			_reportReady = !harvest || remove;
			_finishing = finish;
			_staying = stay;
			int lifted = act && remove && _state is Input_ClearArea ? BoxPreview.LiftClearing(area) : 0;
			if (!_reportReady) {
				// Harvest marks in a coroutine that ends with the tool's callback.
				var terrain = Game.terrainManager;
				var callback = terrain.selectionCallback;
				terrain.selectionCallback = rect => {
					callback?.Invoke(rect);
					_reportReady = true;
				};
			}
			var args = new { width = size.x, depth = size.y };
			_report = () => {
				if (harvest) {
					int after = MarkedIn(area);
					if (after == 0 && !remove) return Nothing("map.box.marked", args.width, args.depth);
					return remove
						? Localization.Plurals.Text("map.box.unmarked", Mathf.Max(0, before - after), new { args.width, args.depth, count = Mathf.Max(0, before - after) })
						: Localization.Plurals.Text("map.box.marked", after, new { args.width, args.depth, count = after });
				}
				if (finish && _state is Input_ClearArea) {
					int cleared = Clear();
					if (cleared == 0) return Nothing("map.box.cleared", args.width, args.depth);
					return Localization.Plurals.Text("map.box.cleared", cleared, new { args.width, args.depth, count = cleared });
				}
				if (lifted > 0) return Localization.Plurals.Text("map.box.unmarked", lifted, new { args.width, args.depth, count = lifted });
				int selected = Selected;
				if (selected == 0 && !remove) return Nothing("map.box.selected", args.width, args.depth);
				return Localization.Plurals.Text(remove ? "map.box.removed" : "map.box.selected", selected, new { args.width, args.depth, count = selected });
			};
		}

		// A box that took nothing says which kinds the tool takes, unless it takes them all: managing
		// starts with walls alone, and a shelter in the box is passed over.
		private string Nothing(string key, int width, int depth) {
			string report = Localization.Plurals.Text(key, 0, new { width, depth, count = 0 });
			var on = new System.Collections.Generic.List<string>();
			bool all = true;
			var window = Window;
			if (window != null)
				foreach (var toggle in window.GetComponentsInChildren<UnityEngine.UI.Toggle>(false))
					if (toggle.isOn) on.Add(ControlLabels.Of(toggle));
					else all = false;
			if (all) return report;
			return Spoken.Join(report, Loc.T("map.bind.box.filters") + ": " + (on.Count > 0 ? Spoken.Join(on) : Loc.T("common.value.off")));
		}

		// Press the game's Clear button for the whole selection. Returns how many things it takes: the
		// town centre and a road's decorations it leaves alone.
		private static int Clear() {
			var selection = Game?.uiManager?.objectSelection;
			if (selection == null || selection.clearSelectionParent == null) return 0;
			int taken = 0;
			foreach (var thing in selection.selectedObjs)
				if (thing != null && BoxPreview.Clearable(thing)) taken++;
			if (taken == 0) return 0;
			foreach (var button in selection.clearSelectionParent.GetComponentsInChildren<UnityEngine.UI.Button>(false))
				if (button.name == "Clear Selection Button") {
					ControlNodes.Click(button);
					// While its tool is on, the game keeps what it has cleared selected (only to go on
					// lighting it up), and the next square would be counted on top of it.
					selection.ResetState();
					return taken;
				}
			Main.Log?.Error("[map] the clear tool's button was not found");
			return 0;
		}

		// The things in the rectangle marked for harvest, each once: trees (an object of their own
		// once marked), stone, forage. A pit counts if its footprint reaches in.
		private static int MarkedIn(Rect area) {
			var terrain = Game?.terrainManager;
			if (terrain == null) return 0;
			var seen = new System.Collections.Generic.HashSet<int>();
			foreach (var obj in terrain.GetObjectsInRect(area)) {
				if (obj == null) continue;
				var resource = obj.GetComponent<Resource>();
				if (resource == null || resource is Building || resource.setToBeCleared || !resource.IsSetToBeHarvested()) continue;
				if (!Cell.Covers(resource, area)) continue;
				seen.Add(resource.GetInstanceID());
			}
			return seen.Count;
		}
	}
}
