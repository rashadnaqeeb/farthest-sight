using System;
using System.Collections.Generic;
using FarthestSight.Audio;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The map while the game places a rectangle it sizes: a crop field, a graveyard, or more
	/// field added to a crop field (<c>Input_PlaceResizeable</c>).
	///
	/// Two presses of Space: the first sets one corner on the cursor's cell ("corner set"), the
	/// second the opposite corner, and the game places the rectangle between them, both corners
	/// included. While a corner is set, the readout leads with the size and the game's refusal,
	/// then the values its placement panel shows (fertility for a field). The game then waits for
	/// the next rectangle. Enter places and stops; with no corner set, it places the cursor's one
	/// cell where the game allows that (flattening), and is otherwise the first corner. Escape with
	/// a corner set clears it; otherwise it stops.
	/// </summary>
	internal sealed class AreaMode: FollowingMode {
		private const int SettleFrames = 2;

		private readonly Input_PlaceResizeable _state;
		private Func<string> _pending;
		private bool _pendingInterrupts;
		private int _pendingSince;
		private bool _placed;
		private Vector2Int _aimed = new Vector2Int(int.MinValue, int.MinValue);

		internal AreaMode(Input_PlaceResizeable state) {
			_state = state ?? throw new ArgumentNullException(nameof(state));
		}

		internal override string Closed => Ended(Name, _placed);

		internal override bool Follows(StackState state) => ReferenceEquals(state, _state);

		private static GameManager Game => FarthestSight.Game.FfState.Manager;

		private ResizeablePlaceable Ghost => _state.placeableInstance as ResizeablePlaceable;

		private string Name {
			get {
				var data = _state.buildingData;
				return data != null ? FarthestSight.Game.GameText.Get("BuildersData_DisplayName_" + data.identifier) : null;
			}
		}

		public override void OnEnter() {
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
				case Placement.Actions.Flatten when _state is Input_FlattenArea:
					// The tool's own key again: the game turns it off, whatever is set.
					string name = Name;
					Game.inputManager.ToggleFlattenMode();
					Tts.Speak(Loc.T(_placed ? "map.place.finished" : "map.place.cancelled", new { name }), interrupt: true);
					return true;
			}
			return false; // the game keeps a rectangle square to the grid: R does nothing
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
			if (FarthestSight.Game.FfState.FindInputState<Input_PlaceResizeable>() != _state)
				Tts.Speak(Loc.T(_placed ? "map.place.finished" : "map.place.cancelled", new { name }), interrupt: true);
			else if (started) {
				InterfaceSounds.ButtonPress();
				Tts.Speak(Loc.T("map.area.cleared"), interrupt: true);
			}
			return true;
		}

		internal override void Tick() {
			Aim();
			if (_single && Time.frameCount - _singleSince >= SettleFrames) {
				PlaceSingle();
				return;
			}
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
				_pendingSince = Time.frameCount;
			}
			GamePointer.Aim(MapGrid.Center(cell));
		}

		// Enter with no corner set, on a tool that takes one cell: the corner is down, and the cell is
		// placed once the game has checked it.
		private bool _single;
		private int _singleSince;

		private void PlaceSingle() {
			_single = false;
			var ghost = Ghost;
			if (ghost == null || !_state.isPlacing) return;
			bool valid = ghost.IsPlacementValid();
			Place(finish: true);
			// Refused: no corner of the player's own is left behind.
			if (!valid && _state.isPlacing) Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
		}

		private void Place(bool finish) {
			var ghost = Ghost;
			if (ghost == null || _single) return;
			Aim();
			bool started = _state.isPlacing;
			bool valid = ghost.IsPlacementValid();
			string refusal = valid ? null : Refusal(ghost);
			string name = Name;
			bool flatten = _state is Input_FlattenArea;
			if (started && valid && flatten) GameActions.MutePlacing();
			var machine = Game.inputManager.inputStateMachine;
			GamePointer.Clicking(() => {
				machine.PushGlobalSignal(new Mouse0PressedSignal());
				machine.PushGlobalSignal(new Mouse0ReleasedSignal());
			});
			// The first corner goes down wherever the game takes it: a one-cell rectangle is always
			// under the minimum, and that is no refusal.
			if (!started) {
				if (finish && _state.isPlacing && ghost.minDimensions.x <= 1f && ghost.minDimensions.y <= 1f) {
					_single = true;
					_singleSince = Time.frameCount;
					return;
				}
				if (_state.isPlacing) InterfaceSounds.SetCorner();
				else InterfaceSounds.ActionRefused();
				Tts.Speak(_state.isPlacing ? Loc.T("map.area.corner") : refusal, interrupt: true);
				return;
			}
			if (!valid) {
				InterfaceSounds.ActionRefused();
				Tts.Speak(refusal, interrupt: true);
				return;
			}
			_placed = true;
			if (flatten) InterfaceSounds.WorkSoil();
			else InterfaceSounds.Placed(plant: false);
			Tts.Speak(Loc.T("map.place.placed", new { name }), interrupt: true);
			if (finish && ReferenceEquals(FarthestSight.Game.FfState.InputState, _state) && !_state.isPlacing)
				machine.PushGlobalSignal(new EscapeSignal());
		}

		/// <summary>First in the cursor's readout: with a corner set, the rectangle's size; the
		/// game's refusal; then its placement panel's values.</summary>
		internal string Facts() {
			var ghost = Ghost;
			if (ghost == null) return null;
			var parts = new List<string>();
			if (_state.isPlacing) {
				var start = MapGrid.CellOf(ghost.startPosition);
				if (start != null) {
					var cursor = SettlementMap.Cursor.Position;
					int w = Mathf.Abs(cursor.x - start.Value.x) + 1, d = Mathf.Abs(cursor.y - start.Value.y) + 1;
					parts.Add(Loc.T("map.place.size", new { width = w, depth = d }));
				}
			}
			// Before the first corner the ghost is one cell, under any minimum: not worth saying.
			if (_state.isPlacing && !ghost.IsPlacementValid()) parts.Add(Refusal(ghost));
			parts.Add(PlacementMode.PanelValues(ghost));
			return Spoken.Join(parts);
		}

		// The game's reason, and for a size out of bounds the bound, which the game does not say.
		private static string Refusal(ResizeablePlaceable ghost) {
			string reason = PlacementMode.Refusal(ghost);
			var grid = ghost.terrainGridInstance;
			if (grid == null) return reason;
			Vector2 min = ghost.minDimensions, max = ghost.maxDimensions;
			string bound = null;
			if (grid.gridWidth < min.x || grid.gridHeight < min.y)
				bound = Loc.T("map.area.min", new { width = Mathf.RoundToInt(min.x), depth = Mathf.RoundToInt(min.y) });
			else if (max.x > 0 && max.y > 0 && (grid.gridWidth > max.x || grid.gridHeight > max.y))
				bound = Loc.T("map.area.max", new { width = Mathf.RoundToInt(max.x), depth = Mathf.RoundToInt(max.y) });
			return Spoken.Join(reason, bound);
		}
	}

	/// <summary>
	/// The map while the game sets a livestock building's grazing area (<c>Input_PlaceGrazingArea</c>,
	/// from the building's Set Grazing Area): a square of fixed size, held by its south-west corner
	/// on the cursor like a building. The readout leads with the game's refusal and its fodder.
	/// Space or Enter sets it, and the game stops. Escape stops.
	/// </summary>
	internal sealed class GrazingMode: FollowingMode {
		private const int SettleFrames = 2;

		private readonly Input_PlaceGrazingArea _state;
		private Func<string> _pending;
		private bool _pendingInterrupts;
		private int _pendingSince;
		private Vector2Int _aimed = new Vector2Int(int.MinValue, int.MinValue);

		internal GrazingMode(Input_PlaceGrazingArea state) {
			_state = state ?? throw new ArgumentNullException(nameof(state));
		}

		internal override bool Follows(StackState state) => ReferenceEquals(state, _state);

		private static GameManager Game => FarthestSight.Game.FfState.Manager;

		private Placeable Ghost => _state.placeableInstance;

		private Vector2Int Size() {
			var herd = _state.livestockBuilding != null ? _state.livestockBuilding.herd : null;
			Vector2 size = herd != null && herd.herdSetupData != null ? (Vector2)herd.herdSetupData.grazingAreaGridSize : new Vector2(8, 8);
			return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(size.x)), Mathf.Max(1, Mathf.RoundToInt(size.y)));
		}

		public override void OnEnter() {
			Aim();
			Defer(() => {
				var size = Size();
				return Spoken.Join(FarthestSight.Game.GameText.Get("UIWidget_LivestockControls_SetGrazing"),
					Loc.T("map.place.size", new { width = size.x, depth = size.y }), SettlementMap.Cursor.Describe());
			}, interrupt: false);
		}

		public override void OnLeave(MapModeEnd end) {
			GamePointer.Release();
			_pending = null;
		}

		public override bool OnKey(string actionKey) {
			if (actionKey != Placement.Actions.Place && actionKey != Placement.Actions.Finish) return false;
			Place();
			return true;
		}

		public override bool OnCursorSpeech(Func<string> speech) {
			Aim();
			Defer(speech, interrupt: true);
			return true;
		}

		public override bool OnCancel() {
			Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
			if (FarthestSight.Game.FfState.FindInputState<Input_PlaceGrazingArea>() != _state)
				Tts.Speak(Loc.T("map.place.cancelled", new { name = FarthestSight.Game.GameText.Get("UIWidget_LivestockControls_SetGrazing") }), interrupt: true);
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

		// As a building: the game centres the square on the cell under the mouse, half a cell to
		// the north-east for an even side.
		private void Aim() {
			var size = Size();
			var held = SettlementMap.Cursor.Position + new Vector2Int((size.x - 1) / 2, (size.y - 1) / 2);
			if (held != _aimed) {
				_aimed = held;
				_pendingSince = Time.frameCount;
			}
			GamePointer.Aim(MapGrid.Center(held));
		}

		private void Place() {
			var ghost = Ghost;
			if (ghost == null) return;
			Aim();
			bool valid = ghost.IsPlacementValid();
			var machine = Game.inputManager.inputStateMachine;
			GamePointer.Clicking(() => {
				machine.PushGlobalSignal(new Mouse0PressedSignal());
				machine.PushGlobalSignal(new Mouse0ReleasedSignal());
			});
			if (valid) InterfaceSounds.Placed(plant: false);
			else InterfaceSounds.ActionRefused();
			Tts.Speak(valid ? Loc.T("map.area.grazing.set") : PlacementMode.Refusal(ghost), interrupt: true);
		}

		internal string Facts() {
			var ghost = Ghost;
			if (ghost == null) return null;
			return Spoken.Join(ghost.IsPlacementValid() ? null : PlacementMode.Refusal(ghost), PlacementMode.PanelValues(ghost));
		}
	}
}
