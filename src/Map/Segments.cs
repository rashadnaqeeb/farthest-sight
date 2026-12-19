using System;
using System.Collections.Generic;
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

		internal override bool Follows(Input_Placement state) => ReferenceEquals(state, _state);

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
			Defer(() => Spoken.Join(Name, SettlementMap.Cursor.Describe()), interrupt: false);
		}

		public override void OnLeave(MapModeEnd end) {
			GamePointer.Release();
			_pending = null;
		}

		public override bool OnKey(string actionKey) {
			switch (actionKey) {
				case Placement.Actions.Place:
					Place(finish: false);
					return true;
				case Placement.Actions.Finish:
					Place(finish: true);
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
			bool started = _state.isPlacing;
			string name = Name;
			Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
			// The game handles the signal at once.
			if (FarthestSight.Game.FfState.FindInputState<Input_PlaceSegments>() != _state)
				Tts.Speak(Loc.T(_placed ? "map.place.finished" : "map.place.cancelled", new { name }), interrupt: true);
			else if (started)
				Tts.Speak(Loc.T("map.segment.cleared"), interrupt: true);
			return true;
		}

		internal override void Tick() {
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
			GamePointer.Clicking(() => {
				machine.PushGlobalSignal(new Mouse0PressedSignal());
				machine.PushGlobalSignal(new Mouse0ReleasedSignal());
			});
			if (!started) {
				// Judged by what the game did: a start it took is set.
				Tts.Speak(Started || _state.isPlacing ? Loc.T("map.segment.start") : Refusal(), interrupt: true);
				return;
			}
			if (!valid) {
				Tts.Speak(Refusal(), interrupt: true);
				return;
			}
			_placed = true;
			Tts.Speak(Loc.T("map.place.placed", new { name }), interrupt: true);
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
			var parts = new List<string>();
			if (Started) {
				int cells = Length();
				if (cells > 0) parts.Add(Localization.Plurals.Text("map.segment.length", cells, new { count = cells }));
			}
			if (!Valid) parts.Add(Refusal());
			return Spoken.Join(parts);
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
