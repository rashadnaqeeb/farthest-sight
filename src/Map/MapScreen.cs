using System.Collections.Generic;
using FarthestSight.Input;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Graph;
using HotkeyManager;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The settlement, whenever one is loaded: the base screen everything in a settlement sits on.
	/// The map has the keyboard by default; Tab enters the HUD, whose stops are registered at load
	/// (<see cref="MapHud"/>); Tab past the last stop, or Escape, returns to the map.
	///
	/// Who gets a key:
	/// - Covered by a mod screen (a popup, the mod menu): nobody here.
	/// - HUD focused: the menu keys only.
	/// - Map: the map's keys first, then the menu keys they do not use (Tab into the HUD).
	/// - Map with a mode active (placement): the mode keys first, then the same.
	///
	/// The game's own keys: while the map has the keyboard, the game keeps every key the mod does
	/// not use with the modifiers held, except those in <see cref="ReplacedHotkeys"/>. Escape on
	/// the bare map is the game's: it opens its menu.
	/// </summary>
	public sealed class MapScreen: Screens.Screen {
		private static readonly InputCategory[] Covered = { };
		private static readonly InputCategory[] HudKeys = { InputCategory.UI };
		private static readonly InputCategory[] MapKeys = { InputCategory.Settlement, InputCategory.UI };
		private static readonly InputCategory[] ModeKeys = { InputCategory.Placement, InputCategory.Settlement, InputCategory.UI };

		// The game's map keys the mod takes from it: the camera, its saved positions and the
		// overlays, whose work the cursor does; the window letters, which the function keys replace
		// (chosen with the owner); flattening, which is on F so that T can say the time; hiding the interface, which the mod reads; showing dropped items,
		// which only draws; free building, which the mod's placing switches off again.
		internal static readonly HotkeyCommand[] ReplacedHotkeys = {
			HotkeyCommand.MoveCameraForward, HotkeyCommand.MoveCameraBackward, HotkeyCommand.MoveCameraLeft, HotkeyCommand.MoveCameraRight,
			HotkeyCommand.ZoomCameraIn, HotkeyCommand.ZoomCameraOut, HotkeyCommand.RotateCameraLeft, HotkeyCommand.RotateCameraRight,
			HotkeyCommand.TopDownCamera, HotkeyCommand.SelectTownCenter,
			HotkeyCommand.SaveCameraPosition1, HotkeyCommand.RestoreCameraPosition1, HotkeyCommand.SaveCameraPosition2, HotkeyCommand.RestoreCameraPosition2,
			HotkeyCommand.SaveCameraPosition3, HotkeyCommand.RestoreCameraPosition3, HotkeyCommand.SaveCameraPosition4, HotkeyCommand.RestoreCameraPosition4,
			HotkeyCommand.SaveCameraPosition5, HotkeyCommand.RestoreCameraPosition5, HotkeyCommand.SaveCameraPosition6, HotkeyCommand.RestoreCameraPosition6,
			HotkeyCommand.SaveCameraPosition7, HotkeyCommand.RestoreCameraPosition7, HotkeyCommand.SaveCameraPosition8, HotkeyCommand.RestoreCameraPosition8,
			HotkeyCommand.SaveCameraPosition9, HotkeyCommand.RestoreCameraPosition9,
			HotkeyCommand.ToggleFertility, HotkeyCommand.ToggleWater, HotkeyCommand.ToggleDesirability,
			HotkeyCommand.ToggleResourcesMenu, HotkeyCommand.ToggleProfessionMenu, HotkeyCommand.ToggleCropSummaryMenu,
			HotkeyCommand.ToggleAchievementsMenu, HotkeyCommand.TogglePolicyMenu, HotkeyCommand.ToggleTechTree,
			HotkeyCommand.ToggleSoldierManagementMenu,
			HotkeyCommand.ToggleFlattenMode,
			HotkeyCommand.ToggleUI, HotkeyCommand.ShowDroppedResourceWidgets, HotkeyCommand.ToggleFreeBuild,
		};

		private int _settlement;         // the instance id of the GameManager this screen last stood on
		private bool _arriving;          // the next focus is the first on a newly loaded settlement
		private bool _returning;         // focus just came back from a covering screen: "Map" may be owed
		private float _mapOwedAt = -1;   // when "Map" is due; -1 for none
		private int _mapOwedSince;
		private float _cellOwedUntil = -1; // the arrival's cell waits for the fog until then; -1 for none
		private int _cellOwedSince;
		// The fog of a settlement lifts a few seconds after it is ready to play. Longer than any seen.
		// Counted in frames too: the first of them take seconds each.
		private const float FogAfterArrival = 6f;
		private const int FogFrames = 300;

		// "Map" on coming back from a screen that covered it waits a moment, and is dropped if
		// anything covers the map meanwhile or the player presses a map key.
		private const float MapOwedAfterReturn = 0.25f;

		// An Escape that did something here, or was still down when focus came back, is spent: the
		// game does not get that press, in that frame or while the key stays down.
		private bool _escapeSpent;
		private int _escapeFrame = -1;

		// The keys the game is denied this frame.
		private readonly HashSet<KeyCode> _blocked = new HashSet<KeyCode>();
		private int _blockedFrame = -1;

		public override string Key => "settlement.map";
		public override int Layer => Layers.Base;
		public override bool StartUnfocused => true;
		public override bool AllowsTypeahead => false;

		/// <summary>Spoken on coming back to the map from the HUD or from a screen that covered it.</summary>
		public override string ScreenName => Loc.T("map.name");

		public override bool IsActive() => SettlementMap.Loaded;

		/// <summary>True once the screen has taken up the loaded settlement (its arrival ends the
		/// modes of the one before, so a mode starts only after it).</summary>
		internal bool Arrived {
			get {
				var game = Game.FfState.Manager;
				return game != null && _settlement == game.GetInstanceID();
			}
		}

		private bool IsCurrent => ReferenceEquals(ScreenManager.Current, this);

		/// <summary>True while a control of the HUD holds the focus. Asked of the navigator's seat,
		/// not <see cref="Navigation.HasFocus"/>: when the map is uncovered, the remembered HUD
		/// control is seated at once but only rendered some frames later.</summary>
		public bool HudFocused => IsCurrent && Navigation.Active is GraphNavigator navigator && navigator.CursorId != null;

		/// <summary>True while the map has the keyboard: this is the focused screen and nothing in
		/// its HUD is focused.</summary>
		public bool MapHasKeyboard => IsCurrent && !HudFocused;

		public override IReadOnlyList<InputCategory> InputCategories
			=> !IsCurrent ? Covered
			: HudFocused ? HudKeys
			: SettlementMap.Modes.Active ? ModeKeys
			: MapKeys;

		// Escape: out of the HUD back to the map, out of the active mode, or the units selected let
		// go. On the bare map with nothing selected the action is absent, and the key is the game's.
		public override IEnumerable<ElementAction> GetActions() {
			if (HudFocused)
				yield return new ElementAction(ActionIds.Back, ToMap);
			else if (SettlementMap.Modes.Active)
				yield return new ElementAction(ActionIds.Back, () => {
					SpendEscape();
					SettlementMap.Modes.HandleCancel();
				});
			else if (Combat.Units.Count > 0)
				yield return new ElementAction(ActionIds.Back, () => {
					SpendEscape();
					Combat.Units.Clear();
				});
		}

		private void SpendEscape() {
			_escapeSpent = true;
			_escapeFrame = Time.frameCount;
		}

		private bool EscapeSpent() {
			if (!_escapeSpent) return false;
			if (Time.frameCount == _escapeFrame || ModInput.Held("ui.back")) return true;
			_escapeSpent = false;
			return false;
		}

		private void ToMap() {
			SpendEscape();
			Navigation.Blur();
			Tts.Speak(ScreenName, interrupt: true);
		}

		public override bool AllowsGameKey(KeyCode key) {
			if (HudFocused) return false;
			if (key == KeyCode.Escape) return !SettlementMap.Modes.Active && Combat.Units.Count == 0 && !EscapeSpent();
			return !Blocked().Contains(key);
		}

		// The keys of every live mod action whose modifiers are held, and the game's keys for what
		// the map replaces. Worked out once a frame: the game asks for every key it polls.
		private HashSet<KeyCode> Blocked() {
			if (_blockedFrame == Time.frameCount) return _blocked;
			_blockedFrame = Time.frameCount;
			_blocked.Clear();
			foreach (var action in ModInput.Actions) {
				if (!ModInput.IsLive(action.Category)) continue;
				foreach (var binding in action.Bindings)
					// Only with its own modifiers held: the ruler's Ctrl+B leaves the game its B.
					if (binding is KeyboardBinding keyboard && keyboard.ModifiersHeld()) {
						var code = KeyCodes.Of(keyboard.Key);
						if (code != KeyCode.None) _blocked.Add(code);
					}
			}
			var hotkeys = HotkeyManager.HotkeyManager.Instance;
			if (hotkeys != null)
				foreach (var command in ReplacedHotkeys) {
					var combo = hotkeys.hotkeys.GetKeyCombo(command);
					if (combo.key != KeyCode.None) _blocked.Add(combo.key);
				}
			return _blocked;
		}

		public override void Build(GraphBuilder b) => SettlementMap.Hud.Build(b);

		// The screen can leave the stack and come back on the same settlement. Only a new
		// settlement is an arrival, and only a new one ends what belonged to the old.
		public override void OnPush() {
			var game = Game.FfState.Manager;
			int settlement = game != null ? game.GetInstanceID() : 0;
			if (settlement == _settlement) return;
			_settlement = settlement;
			_arriving = true;
			SettlementMap.Modes.Drop();
			SettlementMap.Cursor.Forget();
			Overlays.Clear();
			MapCamera.FaceNorth();
			MapCamera.GoTo(SettlementMap.Cursor.Position);
		}

		public override void OnFocus() {
			SpendEscape();
			// Arriving says "Map" and where the cursor is. Coming back from a screen that covered
			// the map says "Map", but only if the map gets the keyboard: when focus returns to a
			// HUD control, the navigator reads that control instead. Which of the two is known once
			// the navigator is attached, right after this hook: OnUpdate decides.
			if (_arriving) {
				Tts.Speak(ScreenName);
				// A mode the game started with the settlement (placing the town centre) reads the
				// cell itself, with what it adds, and so does the prompt to place it.
				var setup = Game.FfState.Manager?.initialSetupManager;
				if (!SettlementMap.Modes.Active && (setup == null || setup.tcPlaced)) {
					_cellOwedUntil = Time.unscaledTime + FogAfterArrival;
					_cellOwedSince = Time.frameCount;
				}
			} else _returning = true;
			_arriving = false;
		}

		public override void OnUnfocus() {
			_returning = false;
			_mapOwedAt = -1;
		}

		public override void OnUpdate() {
			if (_returning) {
				_returning = false;
				if (!HudFocused) {
					_mapOwedAt = Time.unscaledTime + MapOwedAfterReturn;
					_mapOwedSince = Time.frameCount;
				}
			}
			SayOwedMap();
			SayOwedCell();
			GameClock.Tick();
		}

		/// <summary>The stop the player was in has emptied, and the map has the keyboard again.</summary>
		public override void OnStopGone() {
			_mapOwedAt = Time.unscaledTime + MapOwedAfterReturn;
			_mapOwedSince = Time.frameCount;
		}

		// Where the cursor is on arrival, once the game has lifted the fog there: before that the
		// town centre is "unexplored". A key pressed in the meantime has said it.
		private void SayOwedCell() {
			if (_cellOwedUntil < 0) return;
			if (!MapHasKeyboard || SettlementMap.Modes.Active || SettlementMap.Keys.LastPressFrame >= _cellOwedSince) { _cellOwedUntil = -1; return; }
			// Both: a place comes into view a moment before it counts as explored.
			var at = MapGrid.Center(SettlementMap.Cursor.Position);
			if ((Time.unscaledTime < _cellOwedUntil || Time.frameCount < _cellOwedSince + FogFrames) && !(Fog.Seen(at) && Fog.Explored(at))) return;
			_cellOwedUntil = -1;
			Tts.Speak(SettlementMap.Cursor.Describe());
		}

		private void SayOwedMap() {
			if (_mapOwedAt < 0) return;
			// Covered again, or the player already pressed a map key, or the key that closed the
			// covering screen was answered (a search's results), or a mode has just started and
			// read the cell itself, or the town centre's prompt has (after the scouting popup): enough said.
			if (!MapHasKeyboard || SettlementMap.Keys.LastPressFrame >= _mapOwedSince
				|| Tts.LastAnswerFrame >= _mapOwedSince - 1
				|| SettlementMap.Modes.EnteredFrame >= _mapOwedSince - 1
				|| Placement.PromptedFrame >= _mapOwedSince - 1) { _mapOwedAt = -1; return; }
			if (Time.unscaledTime < _mapOwedAt) return;
			_mapOwedAt = -1;
			// Back into a mode (placing, after the game's question or menu): not "Map", which would
			// say the mode had ended, but the cursor's cell as the mode reads it.
			if (SettlementMap.Modes.Active) SettlementMap.Cursor.Announce();
			else Tts.Speak(ScreenName);
		}

		public override void OnPop() {
			if (SettlementMap.Loaded) return; // set aside, not gone
			// The settlement is gone: its mode goes with it.
			_settlement = 0;
			SettlementMap.Modes.Drop();
		}
	}
}
