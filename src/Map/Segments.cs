using System;
using System.Collections.Generic;
using FarthestSight.Audio;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The map while the game lays roads, walls or bridges (<c>Input_PlaceSegments</c>): a run from
	/// one cell to another, by two presses of Space.
	///
	/// The first press sets the start on the cursor's cell. Moving then reads how long the run would
	/// be and, if the game refuses it, why. The second press lays it. A road goes on from where it
	/// ended, as the game's does: the next press lays the next stretch. A wall or a bridge starts
	/// afresh. The road's curve is the game's own, bending to meet the roads it joins; a straight
	/// stretch is made by choosing points that line up.
	///
	/// Enter lays the run and stops. Escape is the game's: with a start set, it clears the start;
	/// otherwise it stops.
	///
	/// Walls can also be laid as a hollow rectangle, as VisionNotIncluded's build tool does:
	/// Ctrl+G switches between a line and a rectangle. In a rectangle, Space sets a corner (the
	/// mod's alone: the game has no rectangle), the readout leads with the rectangle's size, and
	/// the second press lays its four sides as four of the game's runs, one after another. The
	/// game refuses a run that starts on a wall, so the sides do not share their corners: the
	/// south side is whole, and the others start a cell along.
	/// </summary>
	internal sealed class SegmentMode: FollowingMode {
		// The game's builders follow the mouse in their own update: a readout waits this long for a
		// move to reach them.
		private const int SettleFrames = 2;

		private enum Kind { Road, Wall, Bridge, Other }

		private readonly Input_PlaceSegments _state;
		private readonly Kind _kind;

		private bool _placed; // something was laid since placing started
		private Func<string> _pending;
		private bool _pendingInterrupts;
		private int _pendingSince;
		private Vector2Int _aimed = new Vector2Int(int.MinValue, int.MinValue);

		public const string Shape = "map.segment.shape";

		// Walls as a hollow rectangle, not a line. Kept for the session, as the player chose it.
		private static bool _rectangle;
		private Vector2Int? _corner;   // a rectangle's first corner
		private RectangleRun _run;     // a rectangle being laid

		internal SegmentMode(Input_PlaceSegments state) {
			_state = state ?? throw new ArgumentNullException(nameof(state));
			var data = state.buildingData;
			if (data == null) _kind = Kind.Other;
			else switch (data.buildGroup) {
				case BuildingData.BuildGroup.ROAD: _kind = Kind.Road; break;
				case BuildingData.BuildGroup.WALL: _kind = Kind.Wall; break;
				case BuildingData.BuildGroup.BRIDGE: _kind = Kind.Bridge; break;
				default: _kind = Kind.Other; break;
			}
		}

		internal override string Closed => Ended(Name, _placed);

		internal override bool Follows(StackState state) => ReferenceEquals(state, _state);

		private static GameManager Game => FarthestSight.Game.FfState.Manager;

		private string Name {
			get {
				var data = _state.buildingData;
				return data != null ? FarthestSight.Game.GameText.Get("BuildersData_DisplayName_" + data.identifier) : null;
			}
		}

		private PlaceableSplineRoad Road => Game.buildManager.splineRoadBuilder.placeableSplineRoadInstance;
		private PlaceableBridge Bridge => Game.buildManager.bridgeBuilder.placeableBridgeInstance;
		private SegmentBuilder Walls => Game.buildManager.wallBuilder;

		/// <summary>Whether a start is set: the next press lays the run.</summary>
		private bool Started {
			get {
				switch (_kind) {
					case Kind.Road: return Road != null && Road.state == PlaceableSplineRoad.State.Placing;
					case Kind.Bridge: return Bridge != null && Bridge.state == PlaceableBridge.State.Placing;
					default: return _state.isPlacing;
				}
			}
		}

		// The placeable the game checks, whose panel says why it is refused.
		private Placeable Checked {
			get {
				switch (_kind) {
					case Kind.Road: return Road;
					case Kind.Bridge: return Bridge;
					default: return Walls.placeableInstance;
				}
			}
		}

		private bool Valid {
			get {
				switch (_kind) {
					case Kind.Road: return Road != null && Road.IsPlacementValid();
					case Kind.Bridge: return Bridge != null && Bridge.IsPlacementValid();
					default: return Walls.ValidateSegments();
				}
			}
		}

		public override void OnEnter() {
			// The mod lays runs on the grid. Free building is the game's own toggle, switched off
			// through it as the player would.
			var build = Game.buildManager;
			if (build != null && build.IsFreeBuildEnabled())
				Game.inputManager.inputStateMachine.PushGlobalSignal(new ToggleFreeBuildSignal());
			Aim();
			Defer(() => Spoken.Join(Name, Rectangular ? Loc.T("map.segment.shape.rectangle") : null, SettlementMap.Cursor.Describe()), interrupt: false);
		}

		public override void OnLeave(MapModeEnd end) {
			GamePointer.Release();
			_pending = null;
			_run = null;
		}

		private bool Rectangular => _rectangle && _kind == Kind.Wall;

		public override bool Takes(string modeKey) => base.Takes(modeKey) || modeKey == Shape;

		public override bool OnKey(string actionKey) {
			if (_run != null) return true; // a rectangle is being laid: a moment
			switch (actionKey) {
				case Placement.Actions.Place:
					if (Rectangular) Corner(finish: false);
					else Place(finish: false);
					return true;
				case Placement.Actions.Finish:
					if (Rectangular) Corner(finish: true);
					else Place(finish: true);
					return true;
				case Shape:
					ToggleShape();
					return true;
			}
			return false; // R does nothing here: the game does not turn a run
		}

		public override bool OnCursorSpeech(Func<string> speech) {
			Aim();
			Defer(speech, interrupt: true);
			return true;
		}

		public override bool OnCancel() {
			if (_run != null) return true;
			if (_corner != null) {
				_corner = null;
				InterfaceSounds.ButtonPress();
				Tts.Speak(Loc.T("map.area.cleared"), interrupt: true);
				return true;
			}
			bool started = _state.isPlacing;
			string name = Name;
			Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
			// The game handles the signal at once.
			if (FarthestSight.Game.FfState.FindInputState<Input_PlaceSegments>() != _state)
				Tts.Speak(Loc.T(_placed ? "map.place.finished" : "map.place.cancelled", new { name }), interrupt: true);
			else if (started) {
				InterfaceSounds.ButtonPress();
				Tts.Speak(Loc.T("map.segment.cleared"), interrupt: true);
			}
			return true;
		}

		internal override void Tick() {
			if (_run != null) {
				string done = _run.Step();
				if (done == null) return;
				_run = null;
				Aim();
				Tts.Speak(done, interrupt: true);
				return;
			}
			Aim();
			if (_pending == null || Time.frameCount - _pendingSince < SettleFrames) return;
			var pending = _pending;
			_pending = null;
			Tts.Speak(pending(), _pendingInterrupts);
		}

		private void Defer(Func<string> speech, bool interrupt) {
			_pending = speech;
			_pendingInterrupts = interrupt;
			_pendingSince = Time.frameCount;
		}

		private void Aim() {
			if (_run != null) return; // the rectangle aims the pointer itself
			var cell = SettlementMap.Cursor.Position;
			if (cell != _aimed) {
				_aimed = cell;
				_pendingSince = Time.frameCount; // a readout waits for the game to see the move
			}
			GamePointer.Aim(MapGrid.Center(cell));
		}

		// Space: set the start, or lay the run. A refused one says why; the game is still clicked,
		// so its own refusal comes along.
		private void Place(bool finish) {
			Aim();
			bool started = Started;
			bool valid = Valid;
			string name = Name;
			var machine = Game.inputManager.inputStateMachine;
			// The game has gone on from the end of the last run, and the cursor is still there: there is
			// nothing to lay. Enter is done; Space only says where the next run starts.
			if (started && _placed && Length() == 0) {
				if (!finish) {
					Tts.Speak(Loc.T("map.segment.start"), interrupt: true);
					return;
				}
				machine.PushGlobalSignal(new EscapeSignal()); // lets go of the start
				if (ReferenceEquals(FarthestSight.Game.FfState.InputState, _state)) machine.PushGlobalSignal(new EscapeSignal());
				Tts.Speak(Loc.T("map.place.finished", new { name }), interrupt: true);
				return;
			}
			GamePointer.Clicking(() => {
				machine.PushGlobalSignal(new Mouse0PressedSignal());
				machine.PushGlobalSignal(new Mouse0ReleasedSignal());
			});
			if (!started) {
				// Judged by what the game did: a start it took is set.
				bool set = Started || _state.isPlacing;
				if (set) InterfaceSounds.SetCorner();
				else InterfaceSounds.ActionRefused();
				Tts.Speak(set ? Loc.T("map.segment.start") : Refusal(), interrupt: true);
				return;
			}
			if (!valid) {
				InterfaceSounds.ActionRefused();
				Tts.Speak(Refusal(), interrupt: true);
				return;
			}
			_placed = true;
			InterfaceSounds.Placed(plant: false);
			// The game may go on from the run's end: the next one's start is set already.
			Tts.Speak(Spoken.Join(Loc.T("map.place.placed", new { name }), !finish && Started ? Loc.T("map.segment.start") : null), interrupt: true);
			// Enter stops once the run is laid. A road the game carries on from its end is stopped
			// too: with no start of the player's own set, the game's Escape ends placing.
			if (finish && ReferenceEquals(FarthestSight.Game.FfState.InputState, _state) && !_state.isPlacing)
				machine.PushGlobalSignal(new EscapeSignal());
		}

		private string Refusal() {
			var placeable = Checked;
			return placeable != null ? PlacementMode.Refusal(placeable) : FarthestSight.Game.GameText.Get("InvalidPlacement_Generic");
		}

		/// <summary>First in the cursor's readout while laying a run: with a start set, how long the
		/// run to here would be; and why the game refuses it, if it does.</summary>
		internal string Facts() {
			if (Rectangular) {
				// The game checks only the corner under the cursor until the sides are laid.
				string corner = Valid ? null : Refusal();
				if (_corner == null) return corner;
				var size = RectSize(_corner.Value, SettlementMap.Cursor.Position);
				int cells = Perimeter(size);
				return Spoken.Join(Localization.Plurals.Text("map.segment.rectangle", cells, new { width = size.x, depth = size.y, count = cells }), corner);
			}
			var parts = new List<string>();
			if (Started) {
				int cells = Length();
				if (cells > 0) parts.Add(Localization.Plurals.Text("map.segment.length", cells, new { count = cells }));
			}
			if (!Valid) parts.Add(Refusal());
			return Spoken.Join(parts);
		}

		// Ctrl+G: walls only; roads and bridges follow their own curves.
		private void ToggleShape() {
			if (_kind != Kind.Wall) return;
			_rectangle = !_rectangle;
			_corner = null;
			if (_rectangle) InterfaceSounds.SwitchOn();
			else InterfaceSounds.SwitchOff();
			if (_state.isPlacing) Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
			Tts.Speak(Loc.T(_rectangle ? "map.segment.shape.rectangle" : "map.segment.shape.line"), interrupt: true);
		}

		private static Vector2Int RectSize(Vector2Int a, Vector2Int b) =>
			new Vector2Int(Mathf.Abs(a.x - b.x) + 1, Mathf.Abs(a.y - b.y) + 1);

		private static int Perimeter(Vector2Int size) =>
			size.x == 1 || size.y == 1 ? size.x * size.y : 2 * (size.x + size.y) - 4;

		// Space in a rectangle: the first corner, then the four sides.
		private void Corner(bool finish) {
			var here = SettlementMap.Cursor.Position;
			if (_corner == null) {
				_corner = here;
				InterfaceSounds.SetCorner();
				Tts.Speak(Loc.T("map.area.corner"), interrupt: true);
				return;
			}
			var from = _corner.Value;
			_corner = null;
			_run = new RectangleRun(this, Sides(from, here), finish);
		}

		/// <summary>The runs that lay the rectangle's outline, each cell once: the south side whole,
		/// then east, north and west, each starting a cell along from the last side's end.</summary>
		internal static List<KeyValuePair<Vector2Int, Vector2Int>> Sides(Vector2Int a, Vector2Int b) {
			int x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x), y0 = Mathf.Min(a.y, b.y), y1 = Mathf.Max(a.y, b.y);
			var runs = new List<KeyValuePair<Vector2Int, Vector2Int>>();
			void Add(int ax, int ay, int bx, int by) => runs.Add(new KeyValuePair<Vector2Int, Vector2Int>(new Vector2Int(ax, ay), new Vector2Int(bx, by)));
			Add(x0, y0, x1, y0);
			if (y1 == y0) return runs;
			Add(x1, y0 + 1, x1, y1);
			if (x1 == x0) return runs;
			Add(x1 - 1, y1, x0, y1);
			if (y1 - 1 >= y0 + 1) Add(x0, y1 - 1, x0, y0 + 1);
			return runs;
		}

		/// <summary>Lays a rectangle's sides with the game's own clicks, a few frames apart so its
		/// wall builder follows the pointer to each end. Stops at the first side refused.</summary>
		private sealed class RectangleRun {
			// Frames for the game's builder to see the pointer at a new point.
			private const int Wait = SettleFrames + 1;

			private readonly SegmentMode _mode;
			private readonly List<KeyValuePair<Vector2Int, Vector2Int>> _sides;
			private readonly bool _finish;
			private int _side, _phase, _since, _cells;

			internal RectangleRun(SegmentMode mode, List<KeyValuePair<Vector2Int, Vector2Int>> sides, bool finish) {
				_mode = mode;
				_sides = sides;
				_finish = finish;
				Point(sides[0].Key);
			}

			private void Point(Vector2Int cell) {
				GamePointer.Aim(MapGrid.Center(cell));
				_since = Time.frameCount;
			}

			/// <summary>One frame of laying. Null while it goes on; then what to say.</summary>
			internal string Step() {
				if (Time.frameCount - _since < Wait) return null;
				var side = _sides[_side];
				string refusal;
				if (_phase == 0) {
					// The side's start: the game takes it or says why not.
					refusal = _mode.Valid ? null : _mode.Refusal();
					_mode.Click();
					if (!_mode._state.isPlacing) return Stopped(refusal ?? _mode.Refusal());
					_phase = 1;
					Point(side.Value);
					return null;
				}
				if (!_mode.Valid) {
					refusal = _mode.Refusal();
					// Clear the start the game holds, as its Escape does.
					Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
					return Stopped(refusal);
				}
				int pieces = _mode.Length();
				_mode.Click();
				_cells += Mathf.Max(1, pieces);
				_mode._placed = true;
				_side++;
				_phase = 0;
				if (_side < _sides.Count) {
					Point(_sides[_side].Key);
					return null;
				}
				string name = _mode.Name;
				InterfaceSounds.Placed(plant: false);
				if (_finish && ReferenceEquals(FarthestSight.Game.FfState.InputState, _mode._state))
					Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
				return Loc.T("map.place.placed", new { name });
			}

			private string Stopped(string refusal) {
				if (_side == 0) {
					InterfaceSounds.ActionRefused();
					return refusal;
				}
				InterfaceSounds.PartialResult();
				return Spoken.Join(Loc.T("map.segment.sides", new { done = _side, total = _sides.Count }), refusal);
			}
		}

		private void Click() {
			var machine = Game.inputManager.inputStateMachine;
			GamePointer.Clicking(() => {
				machine.PushGlobalSignal(new Mouse0PressedSignal());
				machine.PushGlobalSignal(new Mouse0ReleasedSignal());
			});
		}

		// The run's length in cells: a road or bridge by its length along the curve, a wall by its
		// pieces.
		private int Length() {
			float cell = Game.buildManager.cellSize;
			switch (_kind) {
				case Kind.Road: return Road != null ? Mathf.RoundToInt(Road.GetLength() / cell) : 0;
				case Kind.Bridge: return Bridge != null ? Mathf.RoundToInt(Bridge.GetLength() / cell) : 0;
				default: return Walls.numPendingSegments;
			}
		}
	}
}
