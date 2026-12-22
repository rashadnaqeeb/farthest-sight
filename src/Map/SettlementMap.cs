using System;
using FarthestSight.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarthestSight.Map {
	/// <summary>
	/// The settlement map's shared parts, and the seams the HUD and the map tools build on: the
	/// cursor, the HUD's Tab stops, map modes and map keys.
	///
	/// Everything registered here is registered at load, from <see cref="MapRegistration"/>, and is
	/// forgotten when the module loads again.
	/// </summary>
	public static class SettlementMap {
		/// <summary>The active map mode, and how one starts and ends.</summary>
		public static readonly MapModes Modes = new MapModes();

		/// <summary>The cursor. (After <see cref="Modes"/>: it is built with them.)</summary>
		public static readonly MapCursor Cursor = new MapCursor(Modes);

		/// <summary>The HUD's Tab stops.</summary>
		public static readonly MapHud Hud = new MapHud();

		/// <summary>Where map keys and mode keys are registered.</summary>
		public static readonly MapKeys Keys = new MapKeys(InputCategory.Settlement, InputCategory.Placement, Modes);

		/// <summary>The map screen, once registered.</summary>
		public static MapScreen Screen { get; internal set; }

		/// <summary>True while a settlement is loaded and its grid exists (not while it is still
		/// loading).</summary>
		public static bool Loaded {
			get {
				if (Game.FfState.Scene != Game.FfState.GameScene || Game.FfState.Loading) return false;
				var game = Game.FfState.Manager;
				// gameReadyToPlay, not isGameFinishedLoading: the latter is set only by loading a save,
				// never for a new settlement. A save still loading is caught by Loading above.
				return game != null && GameManager.gameReadyToPlay && MapGrid.Graph != null && !Opening(game);
			}
		}

		// A new settlement fades in over some seconds with nothing explored yet, up to the scouts'
		// message and its Confirm, which gives the player the camera: no map to read before that.
		private static bool Opening(GameManager game) {
			var setup = game.initialSetupManager;
			return setup != null && !setup.tcPlaced && game.inputManager != null && !game.inputManager.isCamInputEnabled;
		}

		/// <summary>The action keys of the cursor's own map keys, for a mode's
		/// <see cref="MapMode.OnKey"/>.</summary>
		public static class Actions {
			public const string Up = "map.cursor.up";
			public const string Down = "map.cursor.down";
			public const string Left = "map.cursor.left";
			public const string Right = "map.cursor.right";
			public const string SkipUp = "map.cursor.skipUp";
			public const string SkipDown = "map.cursor.skipDown";
			public const string SkipLeft = "map.cursor.skipLeft";
			public const string SkipRight = "map.cursor.skipRight";
			public const string Coordinates = "map.cursor.coordinates";
			public const string Grow = "map.cursor.grow";
			public const string Shrink = "map.cursor.shrink";
			public const string ResetSize = "map.cursor.reset";
			public const string Fertility = "map.cell.fertility";
			public const string Groundwater = "map.cell.groundwater";
			public const string Desirability = "map.cell.desirability";
			public const string FruitTrees = "map.cell.fruitTrees";
			public const string Grazing = "map.cell.grazing";
			public const string GoatGrazing = "map.cell.goatGrazing";
			public const string Height = "map.cell.height";
			public const string Pause = "map.time.pause";
			public const string Speed1 = "map.time.speed1";
			public const string Speed2 = "map.time.speed2";
			public const string Speed3 = "map.time.speed3";
			public const string Speed4 = "map.time.speed4";
			public const string Speed5 = "map.time.speed5";
		}

		internal static void RegisterInput() {
			Reset(); // the first of the map's registrations in a load

			Keys.Register(Actions.Up, "map.bind.cursor.move", () => Cursor.Step(Vector2Int.up)).Fixed().AddBinding(Key.UpArrow).Repeating();
			Keys.Register(Actions.Down, "map.bind.cursor.move", () => Cursor.Step(Vector2Int.down)).Fixed().AddBinding(Key.DownArrow).Repeating();
			Keys.Register(Actions.Left, "map.bind.cursor.move", () => Cursor.Step(Vector2Int.left)).Fixed().AddBinding(Key.LeftArrow).Repeating();
			Keys.Register(Actions.Right, "map.bind.cursor.move", () => Cursor.Step(Vector2Int.right)).Fixed().AddBinding(Key.RightArrow).Repeating();
			Keys.Register(Actions.SkipUp, "map.bind.cursor.skip", () => Cursor.Skip(Vector2Int.up)).Fixed().AddBinding(Key.UpArrow, ctrl: true);
			Keys.Register(Actions.SkipDown, "map.bind.cursor.skip", () => Cursor.Skip(Vector2Int.down)).Fixed().AddBinding(Key.DownArrow, ctrl: true);
			Keys.Register(Actions.SkipLeft, "map.bind.cursor.skip", () => Cursor.Skip(Vector2Int.left)).Fixed().AddBinding(Key.LeftArrow, ctrl: true);
			Keys.Register(Actions.SkipRight, "map.bind.cursor.skip", () => Cursor.Skip(Vector2Int.right)).Fixed().AddBinding(Key.RightArrow, ctrl: true);

			Keys.Register(Actions.Grow, "map.bind.cursor.grow", () => Cursor.Resize(+1)).AddBinding(Key.UpArrow, shift: true);
			Keys.Register(Actions.Shrink, "map.bind.cursor.shrink", () => Cursor.Resize(-1)).AddBinding(Key.DownArrow, shift: true);
			Keys.Register(Actions.ResetSize, "map.bind.cursor.reset", () => Cursor.Resize(-BigCursor.Radii.Length)).AddBinding(Key.DownArrow, ctrl: true, shift: true);
			Keys.Register(Actions.Coordinates, "map.bind.cursor.coordinates",
				() => { if (Loaded) Speak(MapGrid.Coordinates(Cursor.Position)); }).AddBinding(Key.K);

			Keys.Register(Actions.Fertility, "map.bind.cell.fertility", () => Overlays.Toggle(Overlays.Fertility)).AddBinding(Key.Digit1, shift: true);
			Keys.Register(Actions.Groundwater, "map.bind.cell.groundwater", () => Overlays.Toggle(Overlays.Groundwater)).AddBinding(Key.Digit2, shift: true);
			Keys.Register(Actions.Desirability, "map.bind.cell.desirability", () => Overlays.Toggle(Overlays.Desirability)).AddBinding(Key.Digit3, shift: true);
			Keys.Register(Actions.Height, "map.bind.cell.height", () => Overlays.Toggle(Overlays.Height)).AddBinding(Key.Digit4, shift: true);
			Keys.Register(Actions.FruitTrees, "map.label.fruit_trees", () => Overlays.Toggle(Overlays.FruitTrees)).AddBinding(Key.Digit5, shift: true);
			Keys.Register(Actions.Grazing, "map.label.grazing", () => Overlays.Toggle(Overlays.Grazing)).AddBinding(Key.Digit6, shift: true);
			Keys.Register(Actions.GoatGrazing, "map.label.goat_grazing", () => Overlays.Toggle(Overlays.GoatGrazing)).AddBinding(Key.Digit7, shift: true);

			// Alt+Space as well: while placing, Space places. Right after stepping through units,
			// Space puts the one landed on in or out of the selection instead.
			Keys.Register(Actions.Pause, "map.bind.time.pause", () => {
				if (!Combat.UnitStepper.TakeSpace()) GameClock.TogglePause();
			}).AddBinding(Key.Space).AddBinding(Key.Space, alt: true);
			Keys.Register(Actions.Speed1, "map.bind.time.speed1", () => GameClock.SetSpeed(0)).HelpAs("map.bind.time.speed").AddBinding(Key.Digit1);
			Keys.Register(Actions.Speed2, "map.bind.time.speed2", () => GameClock.SetSpeed(1)).HelpAs("map.bind.time.speed").AddBinding(Key.Digit2);
			Keys.Register(Actions.Speed3, "map.bind.time.speed3", () => GameClock.SetSpeed(2)).HelpAs("map.bind.time.speed").AddBinding(Key.Digit3);
			Keys.Register(Actions.Speed4, "map.bind.time.speed4", () => GameClock.SetSpeed(3)).HelpAs("map.bind.time.speed").AddBinding(Key.Digit4);
			// Above 3 only where the game's own setting for it is on; the game refuses it otherwise.
			Keys.Register(Actions.Speed5, "map.bind.time.speed5", () => GameClock.SetSpeed(4)).HelpAs("map.bind.time.speed").AddBinding(Key.Digit5);
		}

		internal static void RegisterScreens() {
			CellReadout.RegisterCorePieces();
			Overlays.RegisterPiece();
		}

		internal static void Speak(string text) => Tts.Speak(text, interrupt: true);

		// Forget every registration and the state of the last load. The module can be loaded again
		// on this same assembly (a rolled back reload), so nothing may survive in these statics.
		internal static void Reset() {
			Modes.Drop();
			Placement.Reset();
			Hud.Clear();
			Cursor.ClearListeners();
			CellReadout.Clear();
			Footsteps.Reset();
			GameClock.Reset();
			Overlays.Clear();
			Screen = null;
		}
	}
}
