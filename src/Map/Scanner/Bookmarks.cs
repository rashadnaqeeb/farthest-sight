using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine.InputSystem;

namespace FarthestSight.Map.Scanner {
	/// <summary>
	/// Places the player marks to come back to: ten on the settlement map, numbered 0 to 9.
	/// Ctrl+Shift with a digit sets one on the cursor, Ctrl with the digit jumps there, Alt with the
	/// digit says the way from the cursor.
	///
	/// They are kept in <c>bookmarks.json</c> beside the settings (not in them: resetting the
	/// settings must not take the player's marks). A new settlement clears the marks of the last
	/// one; a loaded one finds its own again by its map seed.
	///
	/// A jump goes through the scanner, so the scanner's Backspace comes back from it.
	/// </summary>
	internal static class Bookmarks {
		private const int Slots = 10;

		private sealed class Saved {
			public string settlement;
			public Dictionary<int, int[]> marks = new Dictionary<int, int[]>(); // by slot: the cell's x and y
		}

		private static int _settlement; // the instance id of the GameManager last looked at
		private static Saved _saved;
		private static string _path;

		internal static void Initialize(string settingsDir) => _path = Path.Combine(settingsDir, "bookmarks.json");

		public static void RegisterInput() {
			Reset();
			for (int i = 0; i < Slots; i++) {
				int slot = i;
				var digit = i == 0 ? Key.Digit0 : Key.Digit1 + (i - 1);
				SettlementMap.Keys.Register("map.bookmark" + i + ".set", "map.bind.bookmark.set", () => Set(slot))
					.HelpAs("map.bind.bookmark.set").Fixed().AddBinding(digit, ctrl: true, shift: true);
				SettlementMap.Keys.Register("map.bookmark" + i + ".jump", "map.bind.bookmark.jump", () => {
					if (Have(slot, out var position)) MapScanner.Instance.JumpCursor(position);
				}).HelpAs("map.bind.bookmark.jump").Fixed().AddBinding(digit, ctrl: true);
				SettlementMap.Keys.Register("map.bookmark" + i + ".way", "map.bind.bookmark.way", () => {
					if (Have(slot, out var position)) MapScanner.Instance.SayWay(position);
				}).HelpAs("map.bind.bookmark.way").Fixed().AddBinding(digit, alt: true);
			}
		}

		public static void Reset() {
			_settlement = 0;
			_saved = null;
		}

		/// <summary>Every frame: a settlement that has just loaded gets its own marks, and a new one
		/// clears the last one's. Not left to the first bookmark key.</summary>
		public static void Tick() => Marks();

		// The loaded settlement's marks, or null outside one.
		private static Dictionary<int, int[]> Marks() {
			if (!SettlementMap.Loaded) return null;
			var game = Game.FfState.Manager;
			if (_saved == null) _saved = Load();
			int settlement = game.GetInstanceID();
			if (settlement == _settlement) return _saved.marks;
			_settlement = settlement;
			string id = SettingsManager.activeMapSeed ?? "";
			// isGameFinishedLoading is set only when the settlement came from a save.
			if (game.isGameFinishedLoading && _saved.settlement == id && _saved.marks != null) return _saved.marks;
			bool had = _saved.marks != null && _saved.marks.Count > 0;
			_saved.settlement = id;
			_saved.marks = new Dictionary<int, int[]>();
			if (had) Save();
			return _saved.marks;
		}

		private static Saved Load() {
			try {
				if (_path != null && File.Exists(_path))
					return JsonConvert.DeserializeObject<Saved>(File.ReadAllText(_path)) ?? new Saved();
			} catch (Exception e) {
				Main.Log?.Error("[bookmarks] could not be read (starting empty): " + e.Message);
			}
			return new Saved();
		}

		private static void Save() {
			if (_path == null) return;
			try {
				Directory.CreateDirectory(Path.GetDirectoryName(_path));
				File.WriteAllText(_path, JsonConvert.SerializeObject(_saved));
			} catch (Exception e) {
				Main.Log?.Error("[bookmarks] could not be saved: " + e.Message);
			}
		}

		private static void Set(int slot) {
			var marks = Marks();
			var cursor = MapScanner.Instance.Cursor;
			if (marks == null || cursor == null) return;
			marks[slot] = new[] { cursor.Value.X, cursor.Value.Y };
			Save();
			Tts.Speak(Loc.T("map.bookmark.set", new { slot }), interrupt: true);
		}

		private static bool Have(int slot, out ScanPos position) {
			position = default(ScanPos);
			var marks = Marks();
			if (marks == null) return false;
			if (!marks.TryGetValue(slot, out int[] mark) || mark == null || mark.Length != 2) {
				Tts.Speak(Loc.T("map.bookmark.none", new { slot }), interrupt: true);
				return false;
			}
			position = new ScanPos(mark[0], mark[1]);
			return true;
		}
	}
}
