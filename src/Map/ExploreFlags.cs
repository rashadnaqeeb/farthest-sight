using System;
using FarthestSight.Audio;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The map while the game sets a flag where the mouse is (<c>Input_ExploreMode</c>, its
	/// "command mode"). With an <c>ExploreCommand</c>, exploration points: from the bottom bar's Set
	/// Exploration Point (the game's V), or a flag's own Move; villagers go out to explore there.
	/// With a <c>CombatMoveCommand</c>, a combat flag: a barracks' Flag Combat Area or the flag's
	/// Move Flag, where the company's soldiers gather; or the game's rally key, a flag for the
	/// selected soldiers. The mod aims the game's mouse at the cursor's cell and clicks for the player.
	///
	/// Space sets a flag and goes on, as the game's mode does; Enter sets one and stops. A flag
	/// moved from its panel, and every combat flag, stops after one, as the game does. Escape stops.
	/// The game says nothing when it refuses a spot (no way there from the town), so the mod says it.
	/// </summary>
	internal sealed class ExploreMode: FollowingMode {
		private readonly Input_ExploreMode _state;
		private bool _set; // a flag was set since the mode started

		internal ExploreMode(Input_ExploreMode state) {
			_state = state ?? throw new ArgumentNullException(nameof(state));
		}

		internal override string Closed => Ended(Name, _set);

		internal override bool Follows(StackState state) => ReferenceEquals(state, _state);

		private bool Combat => _state.command is CombatMoveCommand;

		private static GameManager Game => FarthestSight.Game.FfState.Manager;

		// The game's name for it: the bottom bar's tooltip ("Set Exploration Point"); for a combat
		// flag the barracks' button, the flag's Move Flag, or the rally key.
		private string Name {
			get {
				if (_state.command is CombatMoveCommand combat) {
					if (combat.commandGiver != null) return FarthestSight.Game.GameText.Get("BuildingInfo_ButtonFlagCombat");
					return FarthestSight.Game.GameText.Get(combat.flagToReplace != null ? "ResourceInfo_Button_MoveFlag" : "Hotkey_RallyStance");
				}
				var bar = FarthestSight.Hud.BottomBars.Right;
				var toggles = bar != null ? bar.commandToggles : null;
				string name = toggles != null && toggles.Count > 0 && toggles[0] != null ? ControlLabels.TooltipName(toggles[0]) : null;
				return name ?? FarthestSight.Game.GameText.Get("Hotkey_ToggleExploreFlag");
			}
		}

		public override void OnEnter() {
			Aim();
			Tts.Speak(Spoken.Join(Name, SettlementMap.Cursor.Describe()), interrupt: false);
		}

		public override void OnLeave(MapModeEnd end) => GamePointer.Release();

		public override bool OnKey(string actionKey) {
			if (actionKey != Placement.Actions.Place && actionKey != Placement.Actions.Finish) return false;
			Set(finish: actionKey == Placement.Actions.Finish);
			return true;
		}

		public override bool OnCursorSpeech(Func<string> speech) {
			Aim();
			Tts.Speak(speech(), interrupt: true);
			return true;
		}

		public override bool OnCancel() {
			string name = Name;
			Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
			if (FarthestSight.Game.FfState.FindInputState<Input_ExploreMode>() != _state)
				Tts.Speak(Loc.T(_set ? "map.place.finished" : "map.place.cancelled", new { name }), interrupt: true);
			return true;
		}

		internal override void Tick() => Aim();

		private static void Aim() => GamePointer.Aim(MapGrid.Center(SettlementMap.Cursor.Position));

		// The click. The game handles it at once: a new flag says it took the spot.
		private void Set(bool finish) {
			Aim();
			int before = Flags();
			var machine = Game.inputManager.inputStateMachine;
			GamePointer.Clicking(() => {
				machine.PushGlobalSignal(new Mouse0PressedSignal());
				machine.PushGlobalSignal(new Mouse0ReleasedSignal());
			});
			// A moved flag is replaced: the old one goes at the end of the frame, so a new one
			// shows as one more.
			if (Flags() <= before) {
				InterfaceSounds.ActionRefused();
				Tts.Speak(Loc.T("map.explore.unreachable"), interrupt: true);
				return;
			}
			_set = true;
			InterfaceSounds.PlaceFlag();
			Tts.Speak(Combat ? FarthestSight.Game.GameText.Get("ResourceInfo_Title_CombatFlag") : Loc.T("map.explore.set"), interrupt: true);
			if (finish && ReferenceEquals(FarthestSight.Game.FfState.InputState, _state))
				machine.PushGlobalSignal(new EscapeSignal());
		}

		// The flags in the scene, by the tag each takes when made (ExploreFlagResource.Awake,
		// CombatFlagResource.Awake): the town's list of flags takes a new one only on its first frame.
		private int Flags() => GameObject.FindGameObjectsWithTag(Combat ? "CombatFlag" : "ExploreFlag").Length;
	}
}
