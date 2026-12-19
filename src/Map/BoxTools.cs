using System;
using System.Globalization;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using HarmonyLib;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The map while one of the game's box tools is on: harvest (mark resources for gathering),
	/// clear (mark things to be cleared away) and manage (walls, roads, decorations and the rest).
	/// The game selects with a box dragged on the screen; here the box is two corners on the grid,
	/// set with Space as a field is, and the game is handed that rectangle on the ground
	/// (<see cref="GamePointer.Selecting"/>) through its own "area selected" signal, so its
	/// selection, sounds and panels follow as for a drag.
	///
	/// Space sets the first corner (the game's grid tick), then selects from it to the cursor (the
	/// game's click, then what the box caught). Shift+Space does the same,
	/// but takes things out, as the game's Shift does. Escape with a corner set clears it;
	/// otherwise it is the game's, which turns the tool off.
	/// </summary>
	internal sealed class BoxMode: FollowingMode {
		public const string Remove = "map.box.remove";

		private readonly StackState _state;
		private Vector2Int? _corner;

		internal BoxMode(StackState state) {
			_state = state ?? throw new ArgumentNullException(nameof(state));
		}

		/// <summary>Whether <paramref name="state"/> is one of the game's box tools.</summary>
		internal static bool IsTool(StackState state) => state is Input_HarvestArea || state is Input_ClearArea || state is Input_ManageMode;

		internal override bool Follows(StackState state) => ReferenceEquals(state, _state);

		private static GameManager Game => FarthestSight.Game.FfState.Manager;

		// The tool's name, as the title of its window ("HARVEST" there).
		private string Name {
			get {
				string term = _state is Input_HarvestArea ? "HarvestArea" : _state is Input_ClearArea ? "ClearArea" : "ManageBuildings";
				string name = FarthestSight.Game.GameText.Get(term);
				return name != null ? CultureInfo.CurrentCulture.TextInfo.ToTitleCase(name.ToLower(CultureInfo.CurrentCulture)) : null;
			}
		}

		public override void OnEnter() {
			Tts.Speak(Spoken.Join(Name, SettlementMap.Cursor.Describe()), interrupt: false);
		}

		public override bool OnKey(string actionKey) {
			switch (actionKey) {
				case Placement.Actions.Place:
				case Placement.Actions.Finish:
					Press(remove: false);
					return true;
				case Remove:
					Press(remove: true);
					return true;
			}
			return false;
		}

		public override bool OnCancel() {
			if (_corner != null) {
				_corner = null;
				Tts.Speak(Loc.T("map.area.cleared"), interrupt: true);
				return true;
			}
			string name = Name;
			Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
			Tts.Speak(Loc.T("map.place.finished", new { name }), interrupt: true);
			return true;
		}

		// The count after a box, said once the game has finished selecting: harvest marks trees
		// over a few frames and calls back (without trees, or unmarking, it is done at once, and
		// the callback has gone before it can be wrapped: the frame limit ends the wait). Clear and
		// manage may take a frame for trees.
		private Func<string> _report;
		private bool _reportReady;
		private int _reportSince;
		private const int ReportMinFrames = 2, ReportMaxFrames = 10;

		internal override void Tick() {
			if (_report == null) return;
			int frames = Time.frameCount - _reportSince;
			if (frames < ReportMinFrames || (!_reportReady && frames < ReportMaxFrames)) return;
			var report = _report;
			_report = null;
			Tts.Speak(report(), interrupt: true);
		}

		public override void OnLeave(MapModeEnd end) {
			_report = null;
		}

		/// <summary>The tool's own windows as the map's first HUD stop, while a box tool is on:
		/// what kinds of thing it selects (the game's checkboxes), then, once something is
		/// selected for clearing or managing, the game's panel for it (Clear and Cancel; or
		/// prioritise, salvage, upgrade and rebuild with their costs). Tab reaches it from the
		/// map.</summary>
		internal static void RegisterHud() {
			SettlementMap.Hud.Add("box.tool", 0, b => {
				if (!(SettlementMap.Modes.Current is BoxMode mode)) return;
				var windows = Game?.uiManager?.windowManager;
				if (windows == null) return;
				UISelectModeToggleWindow window = mode._state is Input_HarvestArea ? windows.harvestToggleWindow
					: mode._state is Input_ClearArea ? windows.clearToggleWindow : windows.manageModeToggleWindow;
				if (window != null && window.gameObject.activeInHierarchy) {
					// Its body and control strip tell how to drag with the mouse: not the mod's keys.
					var body = Traverse.Create(window).Field("bodyText").GetValue<TMPro.TextMeshProUGUI>();
					var controls = Traverse.Create(window).Field("ControlDisplay").GetValue<GameObject>();
					var reader = new ViewReader(b);
					if (body != null) reader.Skip(body);
					if (controls != null) reader.Skip(controls);
					reader.Read(window.transform);
				}
				var selection = Game.uiManager.objectSelection;
				if (selection == null) return;
				foreach (var field in new[] { "clearSelectionParent", "manageWallsParent" }) {
					var panel = Traverse.Create(selection).Field(field).GetValue<RectTransform>();
					if (panel != null && panel.gameObject.activeInHierarchy) new ViewReader(b).Read(panel);
				}
			});
		}

		/// <summary>The readout's lead while a corner is set: the box's size.</summary>
		internal string Facts() {
			if (_corner == null) return null;
			var size = Size(_corner.Value, SettlementMap.Cursor.Position);
			return Loc.T("map.place.size", new { width = size.x, depth = size.y });
		}

		private static Vector2Int Size(Vector2Int a, Vector2Int b) =>
			new Vector2Int(Mathf.Abs(a.x - b.x) + 1, Mathf.Abs(a.y - b.y) + 1);

		private void Press(bool remove) {
			var here = SettlementMap.Cursor.Position;
			int radius = SettlementMap.Cursor.Radius;
			if (radius > 0) {
				// The big cursor's square is the box: one press selects it.
				_corner = here - new Vector2Int(radius, radius);
				here += new Vector2Int(radius, radius);
			}
			if (_corner == null) {
				_corner = here;
				FarthestSight.Game.GameSounds.Grid();
				Tts.Speak(Loc.T("map.area.corner"), interrupt: true);
				return;
			}
			var from = _corner.Value;
			_corner = null;
			var a = MapGrid.Rect(new Vector2Int(Mathf.Min(from.x, here.x), Mathf.Min(from.y, here.y)));
			var b = MapGrid.Rect(new Vector2Int(Mathf.Max(from.x, here.x), Mathf.Max(from.y, here.y)));
			var area = Rect.MinMaxRect(a.xMin, a.yMin, b.xMax, b.yMax);
			var size = Size(from, here);
			bool harvest = _state is Input_HarvestArea;
			int before = harvest ? MarkedIn(area) : 0;
			// The signal the game's drag ends with: the tool selects at once.
			var machine = Game.inputManager.inputStateMachine;
			GamePointer.Selecting(area, remove, () => machine.PushGlobalSignal(new AreaSelectedSignal(Vector2.zero, Vector2.one)));
			// The game's drag ends silently; its click marks the box taken.
			FarthestSight.Game.GameSounds.Click();
			_reportSince = Time.frameCount;
			_reportReady = !harvest || remove;
			if (!_reportReady) {
				// Harvest marks in a coroutine that ends with the tool's callback.
				var terrain = Game.terrainManager;
				var callback = terrain.selectionCallback;
				terrain.selectionCallback = rect => {
					callback?.Invoke(rect);
					_reportReady = true;
				};
			}
			var args = new { width = size.x, depth = size.y };
			_report = () => {
				if (harvest) {
					int after = MarkedIn(area);
					return remove
						? Localization.Plurals.Text("map.box.unmarked", Mathf.Max(0, before - after), new { args.width, args.depth, count = Mathf.Max(0, before - after) })
						: Localization.Plurals.Text("map.box.marked", after, new { args.width, args.depth, count = after });
				}
				int selected = Game?.uiManager?.objectSelection?.selectedObjs?.Count ?? 0;
				return Localization.Plurals.Text(remove ? "map.box.removed" : "map.box.selected", selected, new { args.width, args.depth, count = selected });
			};
		}

		// The things in the rectangle marked for harvest, each once: trees (an object of their own
		// once marked), stone, forage. A pit counts if its footprint reaches in.
		private static int MarkedIn(Rect area) {
			var terrain = Game?.terrainManager;
			if (terrain == null) return 0;
			var seen = new System.Collections.Generic.HashSet<int>();
			foreach (var obj in terrain.GetObjectsInRect(area)) {
				if (obj == null) continue;
				var resource = obj.GetComponent<Resource>();
				if (resource == null || resource is Building || resource.setToBeCleared || !resource.IsSetToBeHarvested()) continue;
				if (!Cell.Covers(resource, area)) continue;
				seen.Add(resource.GetInstanceID());
			}
			return seen.Count;
		}
	}
}
