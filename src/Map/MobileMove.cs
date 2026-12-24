using System;
using FarthestSight.Game;
using FarthestSight.UI.Controls;

namespace FarthestSight.Map {
	/// <summary>
	/// The map while the game moves a building that drives (<c>Input_MoveMobileBuilding</c>): a
	/// storage cart's Move Building. The game sends the cart to where the mouse is; the mod aims
	/// the game's mouse at the cursor's cell and clicks for the player.
	///
	/// Space or Enter sends it there, and the game's mode ends, as a click does. Escape stops.
	/// </summary>
	internal sealed class MobileMoveMode: FollowingMode {
		private readonly Input_MoveMobileBuilding _state;

		internal MobileMoveMode(Input_MoveMobileBuilding state) {
			_state = state ?? throw new ArgumentNullException(nameof(state));
		}

		internal override bool Follows(StackState state) => ReferenceEquals(state, _state);

		private static GameManager Game => FfState.Manager;

		private string Name => GameNames.Of(_state.buildingToMove) ?? _state.buildingToMove?.displayName;

		public override void OnEnter() {
			Aim();
			Tts.Speak(Spoken.Join(Loc.T("map.move.title", new { name = Name }), SettlementMap.Cursor.Describe()), interrupt: false);
		}

		public override void OnLeave(MapModeEnd end) => GamePointer.Release();

		public override bool OnKey(string actionKey) {
			if (actionKey != Placement.Actions.Place && actionKey != Placement.Actions.Finish) return false;
			Aim();
			var machine = Game.inputManager.inputStateMachine;
			GamePointer.Clicking(() => {
				machine.PushGlobalSignal(new Mouse0PressedSignal());
				machine.PushGlobalSignal(new Mouse0ReleasedSignal());
			});
			Audio.InterfaceSounds.IssueOrder();
			Tts.Speak(Loc.T("map.move.sent", new { name = Name }), interrupt: true);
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
			if (FfState.FindInputState<Input_MoveMobileBuilding>() != _state)
				Tts.Speak(Loc.T("map.place.cancelled", new { name }), interrupt: true);
			return true;
		}

		internal override void Tick() => Aim();

		private static void Aim() => GamePointer.Aim(MapGrid.Center(SettlementMap.Cursor.Position));
	}
}
