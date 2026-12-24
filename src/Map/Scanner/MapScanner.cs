using System;
using System.Collections.Generic;
using FarthestSight.Input;
using UnityEngine;
using Key = UnityEngine.InputSystem.Key;

namespace FarthestSight.Map.Scanner {
	/// <summary>
	/// The settlement's scanner: the navigator (<see cref="ScanNav"/>, the Against the Storm mod's
	/// pure core) with this game's categories and backends (<see cref="SettlementScan"/>), the map's
	/// cursor and the keys.
	///
	/// The navigator is made on first use on a loaded settlement, so the categories can take their
	/// names from the game's data; another settlement makes a new one.
	/// </summary>
	public sealed class MapScanner: IScanHost {
		public static readonly MapScanner Instance = new MapScanner();

		private readonly List<string> _reported = new List<string>();
		private ScanNav _nav;
		private int _navSettlement;

		private MapScanner() { }

		private static bool Loaded => SettlementMap.Loaded;

		private static int Settlement {
			get {
				var game = Game.FfState.Manager;
				return game != null ? game.GetInstanceID() : 0;
			}
		}

		private void Ensure() {
			int settlement = Settlement;
			if (_nav != null && settlement == _navSettlement) return;
			var taxonomy = new ScanTaxonomy();
			SettlementScan.BuildTaxonomy(taxonomy);
			var text = ScanText.Instance;
			var words = new ScanDirectionWords(text, () => MapSettings.LongDirections);
			var geometry = new SquareGeometry(words, position => MapGrid.Coordinates(new Vector2Int(position.X, position.Y)));
			var nav = new ScanNav(taxonomy, geometry, this, text);
			foreach (var backend in SettlementScan.CreateBackends()) nav.AddBackend(new Timed(backend));
			_nav = nav;
			_navSettlement = settlement;
		}

		// A backend whose scan is timed, so a slow one is named in the log (see Hitches). Its
		// entries are still the inner backend's own.
		private sealed class Timed: IScanBackend {
			private readonly IScanBackend _inner;
			private readonly List<ScanEntry> _found = new List<ScanEntry>();

			public Timed(IScanBackend inner) { _inner = inner; }

			public string Name => _inner.Name;

			public IEnumerable<ScanEntry> Scan() {
				long started = Hitches.Start();
				_found.Clear();
				try {
					var found = _inner.Scan();
					if (found != null) _found.AddRange(found);
				} finally {
					Hitches.End("scan", _inner.Name, started);
				}
				return _found;
			}

			public bool Validate(ScanEntry entry, ScanPos? cursor) => _inner.Validate(entry, cursor);
			public string FormatName(ScanEntry entry) => _inner.FormatName(entry);
		}

		/// <summary>The navigator for the loaded settlement.</summary>
		public ScanNav Nav {
			get { Ensure(); return _nav; }
		}

		/// <summary>Forget the navigator: the module is loading or unloading.</summary>
		internal void Reset() {
			_nav = null;
			_navSettlement = 0;
			_reported.Clear();
		}

		// ---- IScanHost ----

		public ScanPos? Cursor {
			get {
				if (!Loaded) return null;
				var position = SettlementMap.Cursor.Position;
				return new ScanPos(position.x, position.y);
			}
		}

		public string JumpTo(ScanPos position) {
			MoveTo(position);
			return SettlementMap.Cursor.Describe();
		}

		public void MoveTo(ScanPos position) => SettlementMap.Cursor.JumpTo(new Vector2Int(position.X, position.Y), announce: false);

		public bool AutoMove => ScannerSettings.AutoMove;
		public bool CompassDirection => ScannerSettings.CompassDirection;
		public bool Coordinates => ScannerSettings.Coordinates;

		// A settlement is some 320 cells across, but what matters is close: full pan at 30 cells to
		// the side, a semitone every 3 cells up.
		public void Beep(ScanPos origin, ScanPos target) {
			if (!ScannerSettings.Beep || origin == target || _nav == null) return;
			var geometry = _nav.Geometry;
			geometry.Displacement(origin, target, out double right, out double up);
			ScanBeepMath.Compute(right, up, geometry.Distance(origin, target), 30, 3, 12,
				ScannerSettings.BeepRange, out float pan, out float pitch, out float volume);
			ScanBeep.Play(pan, pitch, volume);
		}

		/// <summary>The scanner's beep toward a place seen from the cursor, whatever the scanner's
		/// own beep setting, and heard however far: a raid told of (asked by the owner). Nearer is
		/// louder, but never quieter than half.</summary>
		public void Cue(ScanPos target) {
			if (Cursor == null || Cursor.Value == target) return;
			var geometry = Nav.Geometry;
			geometry.Displacement(Cursor.Value, target, out double right, out double up);
			ScanBeepMath.Compute(right, up, geometry.Distance(Cursor.Value, target), 30, 3, 12, 400,
				out float pan, out float pitch, out float volume);
			ScanBeep.Play(pan, pitch, Mathf.Max(0.5f, volume));
		}

		// No categories of the player's own here (yet).
		public IReadOnlyList<ScanCustomDef> CustomCategories() => Array.Empty<ScanCustomDef>();

		// A backend that throws on every key press is logged once.
		public void Error(string message) {
			string first = message.Length > 120 ? message.Substring(0, 120) : message;
			if (_reported.Contains(first)) return;
			_reported.Add(first);
			Main.Log?.Error("[scanner] " + message);
		}

		// ---- keys ----

		// Run one navigator call and speak its answer. Every scanner line answers a key press, so
		// it interrupts. noMatch: the answer that means it found nothing.
		private void Run(Func<ScanNav, string> action, string noMatch = null) {
			if (!Loaded) return;
			string line;
			Nav.Wrapped = false;
			try {
				line = action(Nav);
			} catch (Exception e) {
				Main.Log?.Error("[scanner] " + e);
				return;
			}
			// Gone round from one end to the other: the menus' wrap sound.
			if (Nav.Wrapped) UI.Controls.FocusShow.Wrapped();
			else if (line == Loc.T("scanner.empty") || noMatch != null && line == noMatch) Audio.InterfaceSounds.NothingChanged();
			else if (line == Loc.T("scanner.gone")) Audio.InterfaceSounds.ActionRefused();
			if (!string.IsNullOrEmpty(line)) Tts.Speak(line, interrupt: true);
		}

		/// <summary>Jump the cursor to a place the player can come back from with the scanner's
		/// Backspace. For other tools that jump (bookmarks).</summary>
		public void JumpCursor(ScanPos position) => Run(nav => nav.JumpCursorTo(position));

		/// <summary>Say the way from the cursor to a place.</summary>
		public void SayWay(ScanPos position) => Run(nav => Cursor == null ? null
			: Cursor.Value == position ? Loc.T("scanner.here") : nav.Geometry.DirectionString(Cursor.Value, position));

		private void Search() {
			if (!Loaded) return;
			ScanPromptScreen.Open(Loc.T("scanner.search.prompt"), "", query => {
				if (string.IsNullOrWhiteSpace(query)) Tts.Speak(Loc.T("scanner.prompt.cancelled"), interrupt: true);
				else Run(nav => nav.ApplySearch(query), Loc.T("scanner.search.no_match", new { query }));
			});
		}

		private InputAction Bind(string name, string labelKey, Action handler) => SettlementMap.Keys.Register("map.scanner." + name, labelKey, handler);

		internal void RegisterInput() {
			Reset();
			// The four levels, outermost first: Ctrl category, Shift subcategory, plain item, Alt instance.
			Bind("category.next", "scanner.bind.category", () => Run(n => n.CycleCategory(1))).Fixed().AddBinding(Key.PageDown, ctrl: true).Repeating();
			Bind("category.prev", "scanner.bind.category", () => Run(n => n.CycleCategory(-1))).Fixed().AddBinding(Key.PageUp, ctrl: true).Repeating();
			Bind("subcategory.next", "scanner.bind.subcategory", () => Run(n => n.CycleSubcategory(1))).Fixed().AddBinding(Key.PageDown, shift: true).Repeating();
			Bind("subcategory.prev", "scanner.bind.subcategory", () => Run(n => n.CycleSubcategory(-1))).Fixed().AddBinding(Key.PageUp, shift: true).Repeating();
			Bind("item.next", "scanner.bind.item", () => Run(n => n.CycleItem(1))).Fixed().AddBinding(Key.PageDown).Repeating();
			Bind("item.prev", "scanner.bind.item", () => Run(n => n.CycleItem(-1))).Fixed().AddBinding(Key.PageUp).Repeating();
			Bind("instance.next", "scanner.bind.instance", () => Run(n => n.CycleInstance(1))).Fixed().AddBinding(Key.PageDown, alt: true).Repeating();
			Bind("instance.prev", "scanner.bind.instance", () => Run(n => n.CycleInstance(-1))).Fixed().AddBinding(Key.PageUp, alt: true).Repeating();

			Bind("jump", "scanner.bind.jump", () => Run(n => n.JumpToEntry())).AddBinding(Key.Home);
			Bind("distance", "scanner.bind.distance", () => Run(n => n.DistanceFromCursor())).AddBinding(Key.End);
			Bind("return", "scanner.bind.return", () => Run(n => n.ReturnToPreJump())).AddBinding(Key.Backspace);
			Bind("search", "scanner.bind.search", Search).AddBinding(Key.F, ctrl: true);
		}
	}

	/// <summary>The pure core's words, from the string tables.</summary>
	internal sealed class ScanText: IScanText {
		public static readonly ScanText Instance = new ScanText();
		public string Text(string textKey) => Loc.T(textKey);
		public string Text(string textKey, object args) => Loc.T(textKey, args);
	}
}
