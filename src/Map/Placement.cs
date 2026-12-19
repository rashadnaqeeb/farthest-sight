using System;
using System.Collections.Generic;
using FarthestSight.Input;
using FarthestSight.UI.Controls;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarthestSight.Map {
	/// <summary>
	/// Placing a building follows the game's own placement state (<c>Input_PlaceBuilding</c>, the
	/// first town centre included): while the game is placing, a <see cref="PlacementMode"/> is
	/// active on the map, and it ends when the game stops placing, whoever stopped it.
	///
	/// The mode keys, shared by every placement: Space places (and goes on placing, where the game
	/// does), Enter places and stops, R turns the building a quarter.
	/// </summary>
	internal static class Placement {
		public static class Actions {
			public const string Place = "map.place.place";
			public const string Finish = "map.place.finish";
			public const string Rotate = "map.place.rotate";
		}

		// A placement state whose mode failed to start: not tried again every frame.
		private static State _failed;

		internal static void RegisterInput() {
			SettlementMap.Keys.RegisterModeKey(Actions.Place, "map.bind.place.place").AddBinding(Key.Space);
			SettlementMap.Keys.RegisterModeKey(Actions.Finish, "map.bind.place.finish").AddBinding(Key.Enter);
			SettlementMap.Keys.RegisterModeKey(Actions.Rotate, "map.bind.place.rotate").AddBinding(Key.R);
		}

		/// <summary>Start or end the mode with the game's placement state, and keep it aimed.</summary>
		internal static void Tick() {
			// The map screen ends every mode when the map goes, and when it arrives on a settlement.
			if (!SettlementMap.Loaded || SettlementMap.Screen == null || !SettlementMap.Screen.Arrived) return;
			var modes = SettlementMap.Modes;
			var state = Game.FfState.FindInputState<Input_PlaceBuilding>();
			if (modes.Current is PlacementMode current) {
				if (current.Follows(state)) {
					current.Tick();
					return;
				}
				modes.Leave(current);
			}
			if (state == null || ReferenceEquals(state, _failed)) return;
			try {
				modes.Enter(new PlacementMode(state));
			} catch (Exception e) {
				_failed = state;
				Main.Log?.Error("[map] placement mode failed to start: " + e);
			}
		}

		internal static void Reset() => _failed = null;

		internal static void RegisterScreens() {
			// First in the cursor's readout while placing, under fog too: a refused spot, and the
			// values the building cares about.
			CellReadout.Add("placement", CellReadout.Order.Prefix + 10, cell =>
				SettlementMap.Modes.Current is PlacementMode mode && cell.Position == SettlementMap.Cursor.Position ? mode.Facts() : null,
				PieceVisibility.Both, transient: true);
		}
	}

	/// <summary>
	/// The map while the game places a building. The building is held by its south-west corner on
	/// the cursor's cell and extends east and north: the mod aims the game's mouse
	/// (<see cref="GamePointer"/>) at the cell the game snaps that footprint from, and the game
	/// moves its ghost, checks the spot and places it there, as it does for the mouse.
	///
	/// A move is read once the game has checked the new spot: why the spot is refused, if it is,
	/// then the values the building cares about, then the cell. Space or Enter clicks for the
	/// player; a refused spot says why. Escape is the game's: it ends placing, or for the first town
	/// centre opens the game's menu.
	///
	/// Everything is read from the game's live placement state; the state is held only to tell
	/// when the game has moved on to another.
	/// </summary>
	internal sealed class PlacementMode: MapMode {
		// How long a move's readout waits for the game to move its ghost, at most.
		private const int SettleFrames = 10;

		private readonly Input_PlaceBuilding _state;

		private Func<string> _pending;    // a readout waiting for the game to check the spot
		private bool _pendingInterrupts;
		private int _pendingSince;

		internal PlacementMode(Input_PlaceBuilding state) {
			_state = state ?? throw new ArgumentNullException(nameof(state));
		}

		internal bool Follows(Input_PlaceBuilding state) => ReferenceEquals(state, _state);

		private static GameManager Game => FarthestSight.Game.FfState.Manager;

		private Placeable Ghost => _state.placeableInstance;

		private BuildingData Data => _state.buildingData;

		private bool IsTownCentre => _state is Input_PlaceInitialTownCenter;

		/// <summary>The building's name, as the game's placement panel shows it.</summary>
		private string Name {
			get {
				var data = Data;
				return data != null ? FarthestSight.Game.GameText.Get("BuildersData_DisplayName_" + data.identifier) : null;
			}
		}

		public override void OnEnter() {
			// The mod places on the grid. Free building is the game's own toggle: switched off
			// through it, as the player would (it then also squares the rotation).
			var build = Game.buildManager;
			if (build != null && build.IsFreeBuildEnabled())
				Game.inputManager.inputStateMachine.PushGlobalSignal(new ToggleFreeBuildSignal());
			Aim();
			// The game started placing: what, then the spot, once checked. Queued behind whatever
			// led here.
			Defer(() => Spoken.Join(Name, Size(), SettlementMap.Cursor.Describe()), interrupt: false);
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
				case Placement.Actions.Rotate:
					Rotate();
					return true;
			}
			return false; // the cursor's own keys move it; its speech comes to OnCursorSpeech
		}

		public override bool OnCursorSpeech(Func<string> speech) {
			Aim();
			Defer(speech, interrupt: true);
			return true;
		}

		// Escape goes to the game, as its own Escape would: it stops placing (the mode then ends
		// with the state), or for the first town centre opens the game's menu over it.
		public override bool OnCancel() {
			Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
			return true;
		}

		internal void Tick() {
			Aim();
			if (_pending == null) return;
			if (!Settled() && Time.frameCount - _pendingSince < SettleFrames) return;
			var pending = _pending;
			_pending = null;
			Tts.Speak(pending(), _pendingInterrupts);
		}

		// Speak, once the game has checked the spot. The text is composed then, so the readout's
		// placement piece (<see cref="Facts"/>) is about the spot as the game sees it.
		private void Defer(Func<string> speech, bool interrupt) {
			_pending = speech;
			_pendingInterrupts = interrupt;
			_pendingSince = Time.frameCount;
		}

		// The click. A refused spot is not clicked on silently: the game only beeps, so its reason
		// is said. Enter stops placing after a building the game would have gone on with.
		private void Place(bool finish) {
			var ghost = Ghost;
			if (ghost == null) return;
			Aim();
			if (!Settled()) {
				// The game's ghost is not on this spot (it cannot go there, or has not caught up):
				// a click now would place it somewhere else.
				Tts.Speak(FarthestSight.Game.GameText.Get("InvalidPlacement_Generic"), interrupt: true);
				return;
			}
			bool valid = ghost.IsPlacementValid();
			var machine = Game.inputManager.inputStateMachine;
			GamePointer.Clicking(() => {
				machine.PushGlobalSignal(new Mouse0PressedSignal());
				machine.PushGlobalSignal(new Mouse0ReleasedSignal());
			});
			if (!valid) {
				Tts.Speak(Refusal(ghost), interrupt: true);
				return;
			}
			if (finish && ReferenceEquals(FarthestSight.Game.FfState.InputState, _state))
				machine.PushGlobalSignal(new EscapeSignal());
		}

		// R, as the game's own key does it on the grid: a quarter turn. The corner stays on the
		// cursor, so the footprint is aimed again before the readout.
		private void Rotate() {
			if (Ghost == null) return;
			Game.inputManager.inputStateMachine.PushGlobalSignal(new RotateSignal(-90f));
			Aim();
			Defer(() => Spoken.Join(Size(), Facts()), interrupt: true);
		}

		// The footprint in cells, east to west and south to north, as it is turned now.
		private Vector2Int Footprint() {
			var ghost = Ghost;
			Vector2 size = ghost != null ? ghost.gridSize : (Data != null ? Data.gridSize : Vector2.one);
			int w = Mathf.Max(1, Mathf.CeilToInt(size.x)), d = Mathf.Max(1, Mathf.CeilToInt(size.y));
			if (ghost != null) {
				float y = MiscUtilities.SnapAngleToClosest(ghost.transform.eulerAngles.y, 90f);
				if (Mathf.Approximately(y, 90f) || Mathf.Approximately(y, 270f)) (w, d) = (d, w);
			}
			return new Vector2Int(w, d);
		}

		private string Size() {
			var size = Footprint();
			return size.x == 1 && size.y == 1 ? null : Loc.T("map.place.size", new { width = size.x, depth = size.y });
		}

		// The game centres a footprint on the cell under the mouse, half a cell to the north-east
		// for an even side. The cell to aim at puts the footprint's south-west corner on the cursor.
		private Vector2Int Held() {
			var size = Footprint();
			return SettlementMap.Cursor.Position + new Vector2Int((size.x - 1) / 2, (size.y - 1) / 2);
		}

		private void Aim() => GamePointer.Aim(MapGrid.Center(Held()));

		// Whether the game's ghost stands where the aim puts it, so its checks are for this spot.
		private bool Settled() {
			var ghost = Ghost;
			if (ghost == null) return false;
			var size = Footprint();
			float half = Game.buildManager.cellSize / 2f;
			var at = MapGrid.Center(Held());
			float x = at.x + (size.x % 2 == 0 ? half : 0f), z = at.z + (size.y % 2 == 0 ? half : 0f);
			var pos = ghost.transform.position;
			return Mathf.Abs(pos.x - x) < 0.1f && Mathf.Abs(pos.z - z) < 0.1f;
		}

		/// <summary>What the cursor's readout says first while placing: why the spot is refused, a
		/// raider camp warning, then the values the building cares about at the cursor.</summary>
		internal string Facts() {
			var parts = new List<string>();
			var ghost = Ghost;
			if (ghost != null && !ghost.IsPlacementValid()) parts.Add(Refusal(ghost));
			var hud = ghost != null ? ghost.placeableHUDUI : null;
			if (hud != null && hud.raiderCampWarningText != null && hud.raiderCampWarningText.gameObject.activeSelf)
				parts.Add(UiText.Of(hud.raiderCampWarningText));
			var cell = SettlementMap.Cursor.Cell;
			if (cell != null && IsTownCentre) {
				parts.Add(CellValues.FertilityText(cell));
				parts.Add(CellValues.GroundwaterText(cell));
				parts.Add(CellValues.DesirabilityText(cell));
				parts.Add(CellValues.HeightText(cell));
			}
			return Spoken.Join(parts);
		}

		// Why the spot is refused, in the game's words from its placement panel, one reason after
		// another.
		private static string Refusal(Placeable ghost) {
			var hud = ghost.placeableHUDUI;
			string text = hud != null && hud.errorText != null && hud.errorText.gameObject.activeSelf ? UiText.Of(hud.errorText) : null;
			if (string.IsNullOrWhiteSpace(text)) text = FarthestSight.Game.GameText.Get("InvalidPlacement_Generic");
			var reasons = new List<string>();
			foreach (var line in text.Split('\n')) {
				string reason = line.Trim();
				if (reason.Length > 0) reasons.Add(reason);
			}
			return Spoken.Join(reasons);
		}
	}
}
