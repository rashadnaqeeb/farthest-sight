using UnityEngine;
using UnityEngine.InputSystem;

namespace FarthestSight.Map.Scanner {
	/// <summary>
	/// Places the player marks to come back to: ten on the settlement map, numbered 0 to 9.
	/// Ctrl+Shift with a digit sets one on the cursor, Ctrl with the digit jumps there, Alt with the
	/// digit says the way from the cursor.
	///
	/// They are the game's own camera bookmarks, which its save file keeps: digits 1 to 9 are the
	/// game's slots 1 to 9 (its keys for saving and returning to a camera position), and 0 its
	/// tenth slot, which it saves but gives no key. A mark is the cell the slot's camera looks at,
	/// so the marks a sighted player sets with the game's keys are the same marks. A new settlement
	/// starts with none, as in the game.
	///
	/// Alt+H jumps to the town centre, the zero of the coordinates.
	///
	/// A jump goes through the scanner, so the scanner's Backspace comes back from it.
	/// </summary>
	internal static class Bookmarks {
		private const int Slots = 10;

		public static void RegisterInput() {
			for (int i = 0; i < Slots; i++) {
				int digit = i;
				var key = i == 0 ? Key.Digit0 : Key.Digit1 + (i - 1);
				SettlementMap.Keys.Register("map.bookmark" + i + ".set", "map.bind.bookmark.set", () => Set(digit))
					.HelpAs("map.bind.bookmark.set").Fixed().AddBinding(key, ctrl: true, shift: true);
				SettlementMap.Keys.Register("map.bookmark" + i + ".jump", "map.bind.bookmark.jump", () => {
					if (Have(digit, out var position)) MapScanner.Instance.JumpCursor(position);
				}).HelpAs("map.bind.bookmark.jump").Fixed().AddBinding(key, ctrl: true);
				SettlementMap.Keys.Register("map.bookmark" + i + ".way", "map.bind.bookmark.way", () => {
					if (Have(digit, out var position)) MapScanner.Instance.SayWay(position);
				}).HelpAs("map.bind.bookmark.way").Fixed().AddBinding(key, alt: true);
			}
			// Home: the town centre, the zero of the spoken coordinates. Not the game's Z, which selects
			// the town centre and opens its panel; H is the game's harvest tool.
			SettlementMap.Keys.Register("map.home", "map.bind.home", () => MapScanner.Instance.JumpCursor(Home()))
				.Fixed().AddBinding(Key.H, alt: true);
		}

		private static ScanPos Home() {
			var home = MapGrid.Home();
			return new ScanPos(home.x, home.y);
		}

		// The game's slot for a digit: its keys 1 to 9 are slots 0 to 8; 0 is the last slot.
		private static int Slot(int digit) => digit == 0 ? Slots - 1 : digit - 1;

		private static CameraManager.SavedCamera[] Saved() {
			if (!SettlementMap.Loaded) return null;
			var saved = Game.FfState.Manager?.debugManager?.savedCameras;
			return saved != null && saved.Length >= Slots ? saved : null;
		}

		private static void Set(int digit) {
			var saved = Saved();
			var cursor = MapScanner.Instance.Cursor;
			var camera = Game.FfState.Manager?.cameraManager;
			if (saved == null || cursor == null || camera == null) return;
			var cell = new Vector2Int(cursor.Value.X, cursor.Value.Y);
			Vector3 centre = MapGrid.Center(cell);
			// Written as the game's save key writes it (Input_Default.OnSaveCameraPosition: the
			// camera's snapshot into the slot), not by raising that key's signal: the game's input
			// states swallow it while the start is being chosen, and its snapshot holds the camera's
			// target clamped to the playable area, which near the map's edge is not the cursor's
			// cell. The camera is brought to the cell at once, then the snapshot is taken with the
			// cell's middle as its target.
			camera.SetTargetPosition(centre, immediateMove: true);
			var snapshot = camera.SaveCamera();
			snapshot.targetPosition = centre;
			saved[Slot(digit)] = snapshot;
			Tts.Speak(Loc.T("map.bookmark.set", new { slot = digit }), interrupt: true);
		}

		private static bool Have(int digit, out ScanPos position) {
			position = default(ScanPos);
			var saved = Saved();
			if (saved == null) return false;
			var mark = saved[Slot(digit)];
			var cell = mark.saved ? MapGrid.CellOf(mark.targetPosition) : null;
			if (cell == null) {
				Tts.Speak(Loc.T("map.bookmark.none", new { slot = digit }), interrupt: true);
				return false;
			}
			position = new ScanPos(cell.Value.x, cell.Value.y);
			return true;
		}
	}
}
