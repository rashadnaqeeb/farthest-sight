using System;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The map while the game sets exploration points (<c>Input_ExploreMode</c> with an
	/// <c>ExploreCommand</c>): from the bottom bar's Set Exploration Point (the game's V), or a
	/// flag's own Move. The game puts a flag where the mouse is, and villagers go out to explore
	/// there. The mod aims the game's mouse at the cursor's cell and clicks for the player.
	///
	/// Space sets a flag and goes on, as the game's mode does; Enter sets one and stops. A flag
	/// moved from its panel stops after one, as the game does. Escape stops. The game says nothing
	/// when it refuses a spot (no way there from the town), so the mod says it.
	/// </summary>
	internal sealed class ExploreMode: FollowingMode {
		private readonly Input_ExploreMode _state;
		private bool _set; // a flag was set since the mode started

		internal ExploreMode(Input_ExploreMode state) {
			_state = state ?? throw new ArgumentNullException(nameof(state));
		}

		/// <summary>Whether the state sets exploration points; its other commands are combat's.</summary>
		internal static bool Explores(Input_ExploreMode state) => state != null && state.command is ExploreCommand;

		internal override string Closed => Ended(Name, _set);

		internal override bool Follows(StackState state) => ReferenceEquals(state, _state) && Explores(_state);

		private static GameManager Game => FarthestSight.Game.FfState.Manager;

		// The game's name for it: the bottom bar's tooltip ("Set Exploration Point").
		private static string Name {
			get {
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
				Tts.Speak(Loc.T("map.explore.unreachable"), interrupt: true);
				return;
			}
			_set = true;
			Tts.Speak(Loc.T("map.explore.set"), interrupt: true);
			if (finish && ReferenceEquals(FarthestSight.Game.FfState.InputState, _state))
				machine.PushGlobalSignal(new EscapeSignal());
		}

		// The flags in the scene, by the tag each takes when made (ExploreFlagResource.Awake): the
		// town's list of flags takes a new one only on its first frame.
		private static int Flags() => GameObject.FindGameObjectsWithTag("ExploreFlag").Length;
	}
}
