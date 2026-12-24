using System;
using System.Collections.Generic;
using FarthestSight.Input;
using FarthestSight.Audio;
using FarthestSight.UI.Controls;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarthestSight.Map {
	/// <summary>
	/// Placing a building follows the game's own placement state (<c>Input_PlaceBuilding</c>, the
	/// first town centre included, and <c>Input_RelocateObject</c>, moving a building, a graveyard or
	/// a planted bush from its panel's Relocate): while the game is placing, a <see cref="PlacementMode"/> is
	/// active on the map, and it ends when the game stops placing, whoever stopped it.
	///
	/// The mode keys, shared by every placement: Space places (and goes on placing, where the game
	/// does), Enter places and stops, R turns the building a quarter clockwise, Shift+R back.
	///
	/// The first town centre is the exception: the game holds it from the start of a settlement and
	/// never lets go, but the player has yet to see the map. The map stays bare, for scouting, until
	/// Enter takes the building up (<see cref="TakeTownCentre"/>), and Escape puts it down again. The
	/// game's own state is left alone throughout.
	/// </summary>
	internal static class Placement {
		public static class Actions {
			public const string Place = "map.place.place";
			public const string Finish = "map.place.finish";
			public const string Rotate = "map.place.rotate";
			public const string RotateBack = "map.place.rotateBack";
			public const string Flatten = "map.flatten";
		}

		// A placement state whose mode failed to start: not tried again every frame.
		private static State _failed;

		// The first town centre's placing state: the one the player has taken the building up in,
		// and the one whose prompt has been said.
		private static State _taken;
		private static State _prompted;

		/// <summary>The frame the prompt for the first town centre was said, with the cursor's cell.</summary>
		internal static int PromptedFrame { get; private set; } = -1;

		/// <summary>Whether the first town centre is still to be placed, taken up or not.</summary>
		internal static bool TownCentreToPlace => Game.FfState.FindInputState<Input_PlaceInitialTownCenter>() != null;

		/// <summary>The cell to stand on to put the first town centre's middle on a cell: its
		/// south-west corner, which the cursor holds it by.</summary>
		internal static Vector2Int TownCentreCorner(Vector2Int middle) {
			var data = Game.FfState.FindInputState<Input_PlaceInitialTownCenter>()?.buildingData;
			return data == null ? middle : middle - ToMiddle(new Vector2Int(Mathf.RoundToInt(data.gridSize.x), Mathf.RoundToInt(data.gridSize.y)));
		}

		/// <summary>The ground the first town centre would stand on with its middle on a cell.</summary>
		internal static Rect TownCentreGround(Vector2Int middle) {
			var data = Game.FfState.FindInputState<Input_PlaceInitialTownCenter>()?.buildingData;
			var corner = MapGrid.Rect(TownCentreCorner(middle));
			return data == null ? corner : new Rect(corner.position, new Vector2(data.gridSize.x * corner.width, data.gridSize.y * corner.height));
		}

		// The game centres a footprint on the cell under the mouse, half a cell to the north-east
		// for an even side: how far that cell is from the footprint's south-west corner.
		internal static Vector2Int ToMiddle(Vector2Int size) => new Vector2Int((size.x - 1) / 2, (size.y - 1) / 2);

		// The game's state while the first town centre waits to be taken up, or null.
		private static Input_PlaceInitialTownCenter Waiting() {
			var state = Game.FfState.FindInputState<Input_PlaceInitialTownCenter>();
			return state != null && !ReferenceEquals(state, _taken) ? state : null;
		}

		/// <summary>Enter on the bare map: take up the first town centre at the cursor, if it waits
		/// to be placed. False when it does not.</summary>
		internal static bool TakeTownCentre() {
			var state = Waiting();
			if (state == null || SettlementMap.Modes.Active) return false;
			_taken = state;
			Tick();
			return true;
		}

		/// <summary>Escape while placing the first town centre: back to the bare map.</summary>
		internal static void PutDownTownCentre() => _taken = null;

		internal static void RegisterInput() {
			Screens.Mod.KeyHelp.Unused = action => action.Category == InputCategory.Placement && SettlementMap.Modes.Current is MapMode mode && !mode.Takes(action.Key);
			SettlementMap.Keys.RegisterModeKey(Actions.Place, "map.bind.place.place").AddBinding(Key.Space);
			SettlementMap.Keys.RegisterModeKey(Actions.Finish, "map.bind.place.finish").AddBinding(Key.Enter);
			SettlementMap.Keys.RegisterModeKey(Actions.Rotate, "map.bind.place.rotate").AddBinding(Key.R);
			SettlementMap.Keys.RegisterModeKey(Actions.RotateBack, "map.bind.place.rotateBack").AddBinding(Key.R, shift: true);
			SettlementMap.Keys.RegisterModeKey(SegmentMode.Shape, "map.bind.segment.shape").AddBinding(Key.G, ctrl: true);
			SettlementMap.Keys.RegisterModeKey(BoxMode.Remove, "map.bind.box.remove").AddBinding(Key.Space, shift: true);
			SettlementMap.Keys.RegisterModeKey(BoxMode.RemoveBox, "map.bind.box.removeBox").AddBinding(Key.Enter, shift: true);
			SettlementMap.Keys.RegisterModeKey(BoxMode.Filters, "map.bind.box.filters").AddBinding(Key.F);
			// The game's own is T, which says the time here. The same signal: on, or off again.
			SettlementMap.Keys.Register(Actions.Flatten, "map.bind.flatten", () =>
				Game.FfState.Manager?.inputManager?.ToggleFlattenMode()).AddBinding(Key.F);
		}

		/// <summary>Start or end the mode with the game's placement state, and keep it aimed.</summary>
		internal static void Tick() {
			// The map screen ends every mode when the map goes, and when it arrives on a settlement.
			if (!SettlementMap.Loaded || SettlementMap.Screen == null || !SettlementMap.Screen.Arrived) return;
			var modes = SettlementMap.Modes;
			StackState state = Game.FfState.FindInputState<Input_Placement>();
			if (state == null) state = Game.FfState.FindInputState<Input_MoveWorkArea>();
			if (state == null) state = BoxTool();
			if (state == null) state = Game.FfState.FindInputState<Input_MoveMobileBuilding>();
			if (state == null) state = Game.FfState.FindInputState<Input_ExploreMode>();
			if (modes.Current is FollowingMode current) {
				if (current.Follows(state)) {
					current.Tick();
					return;
				}
				_closed = current.Closed;
				_closedFrame = Time.frameCount;
				modes.Leave(current);
			}
			SayClosed();
			if (state == null || ReferenceEquals(state, _failed)) return;
			if (state is Input_PlaceInitialTownCenter && !ReferenceEquals(state, _taken)) {
				// Said once, and not over a menu or the scouting popup.
				if (ReferenceEquals(state, _prompted) || !SettlementMap.Screen.MapHasKeyboard) return;
				_prompted = state;
				PromptedFrame = Time.frameCount;
				Tts.Speak(Spoken.Join(Loc.T("map.place.town_center", new { key = ModInput.KeyOf("panels.open") }), SettlementMap.Cursor.Describe()));
				return;
			}
			FollowingMode mode = null;
			try {
				mode = For(state);
				if (mode != null) {
					// Started from the HUD (a tool pressed there): the work is on the map.
					if (SettlementMap.Screen.HudFocused) UI.Navigation.Blur();
					modes.Enter(mode);
				} else _failed = state; // a kind of placing the map does not follow yet
			} catch (Exception e) {
				_failed = state;
				Main.Log?.Error("[map] placement mode failed to start: " + e);
			}
		}

		// The words for a tool gone off, held a few frames: Escape and Enter say how it ended
		// themselves, just before or after, and another tool may take its place.
		private static string _closed;
		private static int _closedFrame;
		private const int ClosedBefore = 3, ClosedAfter = 3;

		private static void SayClosed() {
			if (_closed == null || Time.frameCount < _closedFrame + ClosedAfter) return;
			string words = _closed;
			_closed = null;
			if (!SettlementMap.Modes.Active && Tts.LastAnswerFrame < _closedFrame - ClosedBefore) Tts.Speak(words, interrupt: true);
		}

		// The mode for each kind of placing the game does.
		private static FollowingMode For(StackState state) {
			switch (state) {
				case Input_MoveWorkArea area: return new WorkAreaMode(area);
				case StackState tool when BoxMode.Is(tool): return new BoxMode(tool);
				case Input_PlaceBuilding building: return new PlacementMode(building);
				case Input_RelocateObject relocation: return new PlacementMode(relocation);
				case Input_PlaceSegments segments: return new SegmentMode(segments);
				case Input_PlaceResizeable area: return new AreaMode(area);
				case Input_PlaceGrazingArea grazing: return new GrazingMode(grazing);
				case Input_ExploreMode explore: return new ExploreMode(explore);
				case Input_MoveMobileBuilding move: return new MobileMoveMode(move);
				default: return null;
			}
		}

		// The box tool on, if any: harvest, clear or manage.
		private static StackState BoxTool() => Game.FfState.FindInputState<StackState>(IsBoxTool);

		private static readonly Func<StackState, bool> IsBoxTool = BoxMode.Is;

		internal static void Reset() {
			_failed = _taken = _prompted = null;
			_closed = null;
		}

		internal static void RegisterScreens() {
			BoxMode.RegisterHud();
			// First in the cursor's readout while placing, under fog too: a refused spot, and the
			// values the building cares about.
			CellReadout.Add("placement", CellReadout.Order.Prefix + 10, cell => {
				if (cell.Position != SettlementMap.Cursor.Position) return null;
				switch (SettlementMap.Modes.Current) {
					case PlacementMode building: return building.Facts();
					case SegmentMode run: return run.Facts();
					case AreaMode area: return area.Facts();
					case GrazingMode grazing: return grazing.Facts();
					case WorkAreaMode area: return area.Facts();
					case BoxMode box: return box.Facts();
					default: return null;
				}
			}, PieceVisibility.Both, transient: true);
		}
	}

	/// <summary>A map mode that lasts as long as one of the game's placement states.</summary>
	internal abstract class FollowingMode: MapMode {
		internal override bool IsTool => true;

		public override bool Takes(string modeKey) => modeKey == Placement.Actions.Place || modeKey == Placement.Actions.Finish;

		/// <summary>Whether this is the mode for the game's placing state now in force: a
		/// placement, or a work area being moved.</summary>
		internal abstract bool Follows(StackState state);

		/// <summary>Every frame while the mode follows the state.</summary>
		internal abstract void Tick();

		/// <summary>What is said when the game has turned the tool off and nothing else said so: its
		/// own key pressed again, its button on the HUD.</summary>
		internal virtual string Closed => null;

		/// <summary>"Dirt Road finished", or cancelled when nothing came of it.</summary>
		protected static string Ended(string name, bool done) =>
			string.IsNullOrEmpty(name) ? null : Loc.T(done ? "map.place.finished" : "map.place.cancelled", new { name });
	}

	/// <summary>
	/// The map while the game places a building. The building is held by its south-west corner on
	/// the cursor's cell and extends east and north: the mod aims the game's mouse
	/// (<see cref="GamePointer"/>) at the cell the game snaps that footprint from, and the game
	/// moves its ghost, checks the spot and places it there, as it does for the mouse.
	///
	/// A move is read once the game has checked the new spot: why the spot is refused, if it is,
	/// then the values the building cares about, then the cell. Space or Enter clicks for the
	/// player; a refused spot says why. Escape is the game's: it ends placing. The first town centre
	/// it only puts down, and the game goes on waiting for it.
	///
	/// Everything is read from the game's live placement state; the state is held only to tell
	/// when the game has moved on to another.
	/// </summary>
	internal sealed class PlacementMode: FollowingMode {
		// How long a move's readout waits for the game to move its ghost, at most.
		private const int SettleFrames = 10;

		private readonly Input_ConstructionPlacement _state; // placing a building, or moving one

		private bool _placed;             // something was placed since placing started
		private Func<string> _pending;    // a readout waiting for the game to check the spot
		private bool _pendingInterrupts;
		private int _pendingSince;

		internal PlacementMode(Input_ConstructionPlacement state) {
			_state = state ?? throw new ArgumentNullException(nameof(state));
		}

		internal override string Closed => _placed ? Done(Name) : Ended(Name, false);

		// Not "finished", which would say the building is. The first town centre is one place, and
		// the game's question stood where the others say "placed".
		private string Done(string name) => Loc.T(IsTownCentre ? "map.place.placed" : "map.place.done", new { name });

		internal override bool Follows(StackState state) => ReferenceEquals(state, _state);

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
			// led here, except for the first town centre, which the player's Enter took up.
			Defer(() => Spoken.Join(Name, Size(), Front(), WorkAreaSurvey.Radius(Prefab), SettlementMap.Cursor.Describe()), interrupt: IsTownCentre);
		}

		public override void OnLeave(MapModeEnd end) {
			GamePointer.Release();
			_pending = null;
		}

		public override bool Takes(string modeKey) => base.Takes(modeKey) || modeKey == Placement.Actions.Rotate || modeKey == Placement.Actions.RotateBack;

		public override bool OnKey(string actionKey) {
			switch (actionKey) {
				case Placement.Actions.Place:
					Place(finish: false);
					return true;
				case Placement.Actions.Finish:
					Place(finish: true);
					return true;
				case Placement.Actions.Rotate:
					Rotate(clockwise: true);
					return true;
				case Placement.Actions.RotateBack:
					Rotate(clockwise: false);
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
		// with the state). The game never lets go of the first town centre, and its Escape there is
		// for its menu: only the mode ends, and the next Escape, on the bare map, is the game's.
		public override bool OnCancel() {
			string name = Name;
			if (IsTownCentre) {
				Placement.PutDownTownCentre();
				Tts.Speak(Loc.T("map.place.cancelled", new { name }), interrupt: true);
				return false;
			}
			Game.inputManager.inputStateMachine.PushGlobalSignal(new EscapeSignal());
			// The game handles the signal at once: if placing has stopped, say so.
			if (FarthestSight.Game.FfState.FindInputState<Input_ConstructionPlacement>() != _state)
				Tts.Speak(_placed ? Done(name) : Loc.T("map.place.cancelled", new { name }), interrupt: true);
			return true;
		}

		internal override void Tick() {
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
				InterfaceSounds.ActionRefused();
				Tts.Speak(FarthestSight.Game.GameText.Get("InvalidPlacement_Generic"), interrupt: true);
				return;
			}
			bool valid = ghost.IsPlacementValid(), plant = ghost is PlaceableDecorativeTree;
			var machine = Game.inputManager.inputStateMachine;
			GamePointer.Clicking(() => {
				machine.PushGlobalSignal(new Mouse0PressedSignal());
				machine.PushGlobalSignal(new Mouse0ReleasedSignal());
			});
			if (!valid) {
				InterfaceSounds.ActionRefused();
				Tts.Speak(Refusal(ghost), interrupt: true);
				return;
			}
			// The first town centre asks first: its question is what the player hears.
			_placed = true;
			if (!IsTownCentre) {
				InterfaceSounds.Placed(plant);
				string placed = Loc.T("map.place.placed", new { name = Name });
				// Going on to another: what there is too little of for it, which the game draws in red
				// beside it. It can be placed all the same, and waits.
				bool more = !finish && ReferenceEquals(FarthestSight.Game.FfState.InputState, _state) && Ghost?.constructionType == ConstructionType.CONSTRUCT;
				string missing = more ? FarthestSight.Game.Costs.Missing(Data) : null;
				Tts.Speak(missing != null ? placed + ". " + missing : placed, interrupt: true);
			}
			if (finish && ReferenceEquals(FarthestSight.Game.FfState.InputState, _state))
				machine.PushGlobalSignal(new EscapeSignal());
		}

		// R turns the building a quarter clockwise, seen from above, and Shift+R the other way: the
		// signals of the game's two keys, but its plain key goes counterclockwise. The corner stays on the cursor, so the footprint is
		// aimed again before the readout.
		private void Rotate(bool clockwise) {
			if (Ghost == null) return;
			var prefab = Prefab;
			// A building that turns by eighths goes an eighth counterclockwise whatever the signal
			// says: seven of those are one clockwise.
			int times = clockwise && prefab != null && prefab.allowRotation45 ? 7 : 1;
			for (int i = 0; i < times; i++)
				Game.inputManager.inputStateMachine.PushGlobalSignal(new RotateSignal(clockwise ? 90f : -90f));
			InterfaceSounds.Rotate();
			Aim();
			Defer(() => Spoken.Join(Front(), Size(), Facts()), interrupt: true);
		}

		// The footprint in cells, east to west and south to north, as it is turned now.
		private Vector2Int Footprint() {
			var ghost = Ghost;
			Vector2 size = ghost != null ? ghost.gridSize : (Data != null ? Data.gridSize : Vector2.one);
			// An orchard places a square of trees at once: the ghost is one tree, its grid that many.
			if (ghost != null && ghost.multiplacementCount > 1) size *= ghost.multiplacementCount;
			// A graveyard being moved is a resizeable ghost of one cell; the game sizes its grid
			// to the graveyard's and aims by that (Input_RelocateObject.OnUpdate).
			if (ghost is ResizeablePlaceable && ghost.terrainGridInstance != null)
				size = new Vector2(ghost.terrainGridInstance.gridWidth, ghost.terrainGridInstance.gridHeight);
			int w = Mathf.Max(1, Mathf.CeilToInt(size.x)), d = Mathf.Max(1, Mathf.CeilToInt(size.y));
			if (ghost != null) {
				float y = MiscUtilities.SnapAngleToClosest(ghost.transform.eulerAngles.y, 90f);
				if (Mathf.Approximately(y, 90f) || Mathf.Approximately(y, 270f)) (w, d) = (d, w);
			}
			return new Vector2Int(w, d);
		}

		// Which way the front faces as the building is turned now, then its doors. The game's models
		// have their front to the north unturned: every building with one front door has it there. A
		// single door on the front says it by itself.
		private string Front() {
			var ghost = Ghost;
			if (ghost == null) return null;
			string doors = Doors(out var sides);
			// A gate turns with its wall, a field or graveyard has no front, and the game does not turn
			// a planted tree on the grid.
			if (IsGate || ghost is ResizeablePlaceable || ghost is PlaceableDecorativeTree) return doors;
			string front = Points[Mathf.RoundToInt(Mathf.Repeat(ghost.transform.eulerAngles.y, 360f) / 45f) % Points.Length];
			if (sides.Count == 1 && sides.Contains(front)) return doors;
			return Spoken.Join(Loc.T("map.place.facing", new { side = Loc.T("map.dir.long." + front) }), doors);
		}

		// The compass points clockwise from north, as a model turns.
		private static readonly string[] Points = { "n", "ne", "e", "se", "s", "sw", "w", "nw" };

		// Where the doors are as the building is turned now: the side, and the cell in front of
		// each, which a road should reach. Read from the arrows the game puts on its ghost at each
		// door.
		private string Doors(out HashSet<string> sides) {
			sides = new HashSet<string>();
			var ghost = Ghost;
			var arrow = Game.assetMapManager != null && Game.assetMapManager.uiAssetMap != null ? Game.assetMapManager.uiAssetMap.doorArrowPrefab : null;
			if (ghost == null || arrow == null) return null;
			string arrowName = arrow.name + "(Clone)";
			var size = Footprint();
			var corner = SettlementMap.Cursor.Position;
			var centre = ghost.transform.position;
			var doors = new List<string>();
			foreach (Transform child in ghost.transform) {
				if (child.name != arrowName) continue;
				var at = MapGrid.CellOf(child.position);
				if (at == null) continue;
				Vector3 d = child.position - centre;
				int x = Mathf.Clamp(at.Value.x, corner.x, corner.x + size.x - 1);
				int y = Mathf.Clamp(at.Value.y, corner.y, corner.y + size.y - 1);
				string side;
				if (Mathf.Abs(d.x) / size.x > Mathf.Abs(d.z) / size.y) {
					side = d.x > 0 ? "e" : "w";
					x = d.x > 0 ? corner.x + size.x : corner.x - 1;
				} else {
					side = d.z > 0 ? "n" : "s";
					y = d.z > 0 ? corner.y + size.y : corner.y - 1;
				}
				sides.Add(side);
				string door = Loc.T("map.place.door", new { side = Loc.T("map.dir.long." + side), where = MapGrid.Coordinates(new Vector2Int(x, y)) });
				if (!doors.Contains(door)) doors.Add(door);
			}
			return Spoken.Join(doors);
		}

		private string Size() {
			var size = Footprint();
			return size.x == 1 && size.y == 1 ? null : Loc.T("map.place.size", new { width = size.x, depth = size.y });
		}

		// The cell to aim at puts the footprint's south-west corner on the cursor.
		private Vector2Int Held() => SettlementMap.Cursor.Position + Placement.ToMiddle(Footprint());

		private void Aim() {
			var held = Held();
			if (held != _aimed) {
				_aimed = held;
				_aimedFrame = Time.frameCount;
			}
			GamePointer.Aim(MapGrid.Center(held));
		}

		private Vector2Int _aimed = new Vector2Int(int.MinValue, int.MinValue);
		private int _aimedFrame;

		// A gate goes on the wall nearest the mouse, not where it is aimed.
		private bool IsGate => Data != null && Data.buildGroup == BuildingData.BuildGroup.GATE;

		// Whether the game's ghost stands where the aim puts it, so its checks are for this spot.
		private bool Settled() {
			var ghost = Ghost;
			if (ghost == null) return false;
			// The game moves a gate onto the nearest wall: it has caught up once it has had a frame
			// with the new aim.
			if (IsGate) return Time.frameCount - _aimedFrame >= 2;
			var size = Footprint();
			float half = Game.buildManager.cellSize / 2f;
			var at = MapGrid.Center(Held());
			float x = at.x + (size.x % 2 == 0 ? half : 0f), z = at.z + (size.y % 2 == 0 ? half : 0f);
			var pos = ghost.transform.position;
			return Mathf.Abs(pos.x - x) < 0.1f && Mathf.Abs(pos.z - z) < 0.1f;
		}

		/// <summary>What the cursor's readout says first while placing: why the spot is refused, a
		/// raider camp warning, then the values the building cares about, as the game's placement
		/// panel shows them. The map's overlays follow, for those that are on.</summary>
		internal string Facts() {
			var parts = new List<string>();
			var ghost = Ghost;
			if (ghost != null && !ghost.IsPlacementValid()) parts.Add(Refusal(ghost));
			var hud = ghost != null ? ghost.placeableHUDUI : null;
			if (hud != null && hud.raiderCampWarningText != null && hud.raiderCampWarningText.gameObject.activeSelf)
				parts.Add(UiText.Of(hud.raiderCampWarningText));
			if (ghost != null) {
				// The values the game's placement panel shows for this building and spot, then what
				// its work area would hold.
				parts.Add(PanelValues(ghost));
				var building = Prefab;
				parts.Add(Coverage.Placing(ghost, building));
				parts.Add(Coverage.Desirability(ghost, building));
				if (WorkAreaSurvey.HasWorkArea(building))
					parts.Add(WorkAreaSurvey.Describe(building, ghost.transform.position, building.circleRadius));
			}
			return Spoken.Join(parts);
		}

		// The building being placed, as its prefab: what its work area and panels are.
		private Building Prefab {
			get {
				var ghost = Ghost;
				return ghost != null && ghost.prefabToShow != null ? ghost.prefabToShow.GetComponent<Building>() : null;
			}
		}

		/// <summary>The ghost of the building the map is placing now, or null.</summary>
		internal static Placeable CurrentGhost => SettlementMap.Modes.Current is PlacementMode mode ? mode.Ghost : null;

		/// <summary>The values the game's placement panel shows over a ghost, each by its own
		/// title: desirability for a home, fertility for a field, groundwater for a well, fodder for
		/// a pasture, a fruit tree's lifespan.</summary>
		internal static string PanelValues(Placeable ghost) {
			var hud = ghost != null ? ghost.placeableHUDUI : null;
			if (hud == null) return null;
			var parts = new List<string>();
			foreach (var slider in new[] { hud.sliderStrategicPlanning, hud.sliderFertility, hud.sliderWater, hud.sliderFodder, hud.sliderFruitTreeLifespan, hud.sliderHoney }) {
				if (slider == null || slider.sliderComponent == null || !slider.sliderComponent.gameObject.activeInHierarchy) continue;
				string value = UiText.Of(slider.valueLabel);
				if (string.IsNullOrWhiteSpace(value)) continue;
				string title = UiText.Of(slider.titleLabel);
				title = TextUtil.WithoutColon(title?.Trim());
				parts.Add(string.IsNullOrEmpty(title) ? value : Loc.T("map.place.value", new { label = title, value }));
			}
			parts.Add(FertilityPanel(hud));
			return Spoken.Join(parts);
		}

		private static readonly HarmonyLib.AccessTools.FieldRef<PlaceableHUDUI, FertilityHUDUI> FertilityHud =
			HarmonyLib.AccessTools.FieldRefAccess<PlaceableHUDUI, FertilityHUDUI>("fertilityHUDUI");
		private static readonly HarmonyLib.AccessTools.FieldRef<HeatmapHUDUI, TMPro.TextMeshProUGUI> HeatTitle =
			HarmonyLib.AccessTools.FieldRefAccess<HeatmapHUDUI, TMPro.TextMeshProUGUI>("titleText1");
		private static readonly string[] FertilityLines = { "numWorkersText", "yieldText" };

		// Fields and orchards show fertility on a panel of its own, not on the sliders: its title
		// line ("Fertility: 45%"), then, for a field, the workers and the yield.
		private static string FertilityPanel(PlaceableHUDUI hud) {
			var panel = FertilityHud(hud);
			if (panel == null || !panel.gameObject.activeInHierarchy) return null;
			var parts = new List<string> { Colon(UiText.Of(HeatTitle(panel))) };
			foreach (var name in FertilityLines) {
				var text = HarmonyLib.Traverse.Create(panel).Field(name).GetValue<TMPro.TextMeshProUGUI>();
				if (text != null && text.gameObject.activeInHierarchy) parts.Add(Colon(UiText.Of(text)));
			}
			return Spoken.Join(parts);
		}

		// "Workers: 3" spoken as "Workers 3".
		private static string Colon(string text) {
			if (string.IsNullOrWhiteSpace(text)) return null;
			int at = TextUtil.ColonAt(text);
			if (at <= 0) return text.Trim();
			string label = text.Substring(0, at).Trim(), value = text.Substring(at + 1).Trim();
			if (TextUtil.NoValue(value)) return null; // the game's dash for no value, as a refused field's yield
			var range = System.Text.RegularExpressions.Regex.Match(value, @"^(\d+)\s*-\s*(\d+)$");
			if (range.Success) value = Loc.T("map.place.range", new { min = range.Groups[1].Value, max = range.Groups[2].Value });
			return value.Length == 0 ? label : Loc.T("map.place.value", new { label, value });
		}

		// Why the spot is refused, in the game's words from its placement panel, one reason after
		// another.
		internal static string Refusal(Placeable ghost) {
			var hud = ghost.placeableHUDUI;
			string text = hud != null && hud.errorText != null && hud.errorText.gameObject.activeSelf ? UiText.Of(hud.errorText) : null;
			string generic = FarthestSight.Game.GameText.Get("InvalidPlacement_Generic");
			if (string.IsNullOrWhiteSpace(text)) text = generic;
			// "Invalid Placeable (Right Click To Cancel)": Escape cancels here.
			string bad = FarthestSight.Game.GameText.Get("InvalidPlacement_BadInput");
			if (!string.IsNullOrEmpty(bad)) text = text.Replace(bad, TextUtil.WithoutLastBrackets(bad));
			// Two reasons the game checks and has no words for: it says "Invalid Placement" alone.
			if (text.Trim() == generic) {
				if ((ghost.failedInvalidationFlags & PlacementGridValidityCheckFlags.Overlap_ShallowWater) != 0)
					text = FarthestSight.Game.GameText.Get("InvalidPlacement_Water");
				else if ((ghost.failedInvalidationFlags & PlacementGridValidityCheckFlags.Overlap_CropFieldBorder) != 0)
					text = FarthestSight.Game.GameText.Get("InvalidPlacement_Overlap_CropField");
			}
			var reasons = new List<string>();
			foreach (var line in text.Split('\n')) {
				string reason = line.Trim();
				if (reason.Length > 0) reasons.Add(reason);
			}
			return Spoken.Join(reasons);
		}
	}
}
