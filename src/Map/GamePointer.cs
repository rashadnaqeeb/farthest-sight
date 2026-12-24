using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The mouse, as the game sees it, while a map tool aims it. The game finds what is under the
	/// mouse by a ray from the camera through the mouse position (<c>MiscUtilities.ScreenPointToRay</c>):
	/// placement ghosts, the click that places a building, the terrain point under the cursor. While
	/// the mod aims, that ray comes straight down onto the cursor's cell instead, so the game does
	/// all of its own work (snapping, validity, the ghost, the click) on the cell the player chose.
	///
	/// Only rays through the mouse position are redirected; the game also casts rays through fixed
	/// screen points (the corners, for its fog check), and those are left alone.
	///
	/// A click the mod makes for the player must not be taken for a click on the interface: the
	/// game asks <c>GameManager.pointerIsOverUI</c> before placing, and the real mouse may be resting
	/// on a panel. While <see cref="Clicking"/> runs, the answer is no.
	///
	/// Some of the game's buttons act only if Unity says the mouse button went down this frame
	/// (<c>Input.GetMouseButtonDown</c>): the build menu's. While the mod presses a control
	/// (<see cref="UI.Controls.Press.Pressing"/>), that button is answered as down.
	///
	/// Whatever is being placed clicks each time it moves a cell. While the mod aims it that is every
	/// step of the cursor, which has its footstep, so the click is left out.
	///
	/// The patches are installed once per module load and removed when it is disposed.
	/// </summary>
	internal static class GamePointer {
		private const string HarmonyId = "farthestsight.map.pointer";
		// How far above the ground the ray starts. The game's raycasts for what is under the mouse
		// (a unit, a tree, an enemy) reach only 500 m from the ray's start: from much higher they
		// find nothing, and a right-click on a tree or a raider fell through to a move.
		private const float RayHeight = 250f;

		private static HarmonyLib.Harmony _harmony;
		private static Vector3? _aim;
		private static int _clicking;
		private static Rect? _selecting;  // a box tool's area, in metres on the ground
		private static bool _removing;    // the box takes things out of the selection

		private static HashSet<GameObject> _found; // what a look at a box has met so far

		/// <summary>True while a tool aims the game's mouse.</summary>
		public static bool Aiming => _aim != null;

		/// <summary>Aim the game's mouse at a point of the map (its height is ignored).</summary>
		public static void Aim(Vector3 world) => _aim = world;

		/// <summary>Give the mouse back to the player.</summary>
		public static void Release() => _aim = null;

		/// <summary>Run <paramref name="click"/> (a mouse signal pushed to the game) with the
		/// pointer counted as off the interface.</summary>
		public static void Clicking(Action click) {
			_clicking++;
			try {
				click();
			} finally {
				_clicking--;
			}
		}

		/// <summary>Run <paramref name="push"/> (the game's "area selected" signal) with the box
		/// tools' selection taken as <paramref name="area"/> on the ground, whatever is on screen,
		/// and with Shift, the game's key for taking things out, held when
		/// <paramref name="remove"/>.</summary>
		public static void Selecting(Rect area, bool remove, Action push) {
			_selecting = area;
			_removing = remove;
			_clicking++;
			try {
				push();
			} finally {
				_clicking--;
				_selecting = null;
				_removing = false;
			}
		}

		/// <summary>What the clear and manage tools would select on <paramref name="area"/>, by the
		/// game's own selection routine, with nothing selected or lit up: each thing it would add is
		/// noted instead. Things already selected are among them.</summary>
		public static HashSet<GameObject> WouldSelect(UIObjectSelection selection, TerrainManagerBase.SelectMode mode, Rect area, bool useFow) {
			var found = new HashSet<GameObject>();
			// The routine adds the tags it looks for to this list, for its own later test.
			var tags = selection.buildingTags;
			selection.buildingTags = new List<string>(tags);
			_found = found;
			try {
				selection.OnClearAllSelectionMade(mode, area, Rect.zero, deselect: false, useFow);
			} catch (Exception e) {
				Main.Log?.Error("[map] looking at a box failed: " + e);
			} finally {
				_found = null;
				selection.buildingTags = tags;
			}
			return found;
		}

		internal static void Install() {
			if (_harmony != null) return;
			_harmony = new HarmonyLib.Harmony(HarmonyId);
			try {
				var ray = AccessTools.Method(typeof(MiscUtilities), nameof(MiscUtilities.ScreenPointToRay), new[] { typeof(Vector3) });
				_harmony.Patch(ray, prefix: new HarmonyMethod(typeof(GamePointer), nameof(RayPrefix)));
				var overUi = AccessTools.PropertyGetter(typeof(GameManager), nameof(GameManager.pointerIsOverUI));
				_harmony.Patch(overUi, prefix: new HarmonyMethod(typeof(GamePointer), nameof(OverUiPrefix)));
				var down = AccessTools.Method(typeof(UnityEngine.Input), nameof(UnityEngine.Input.GetMouseButtonDown), new[] { typeof(int) });
				_harmony.Patch(down, prefix: new HarmonyMethod(typeof(GamePointer), nameof(ButtonDownPrefix)));
				var world = AccessTools.Method(typeof(TerrainManagerBase), nameof(TerrainManagerBase.GetHighlightRect_WorldSpace));
				_harmony.Patch(world, prefix: new HarmonyMethod(typeof(GamePointer), nameof(WorldRectPrefix)));
				var screen = AccessTools.Method(typeof(TerrainManagerBase), nameof(TerrainManagerBase.GetHighlightRect_ScreenSpace));
				_harmony.Patch(screen, prefix: new HarmonyMethod(typeof(GamePointer), nameof(ScreenRectPrefix)));
				var valid = AccessTools.Method(typeof(UIObjectSelection), "SelectedObjectIsValid");
				_harmony.Patch(valid, prefix: new HarmonyMethod(typeof(GamePointer), nameof(SelectionValidPrefix)));
				var added = AccessTools.Method(typeof(UIObjectSelection), "AddSelectedObject");
				_harmony.Patch(added, prefix: new HarmonyMethod(typeof(GamePointer), nameof(AddSelectedPrefix)));
				var lit = AccessTools.Method(typeof(PaintedTerrainArea), nameof(PaintedTerrainArea.SetHighlight));
				_harmony.Patch(lit, prefix: new HarmonyMethod(typeof(GamePointer), nameof(HighlightPrefix)));
				var moved = AccessTools.Method(typeof(Placeable), nameof(Placeable.PlayGridMovementSound));
				_harmony.Patch(moved, prefix: new HarmonyMethod(typeof(GamePointer), nameof(MovementSoundPrefix)));
				var key = AccessTools.Method(typeof(UnityEngine.Input), nameof(UnityEngine.Input.GetKey), new[] { typeof(KeyCode) });
				_harmony.Patch(key, prefix: new HarmonyMethod(typeof(GamePointer), nameof(KeyPrefix)));
			} catch (Exception e) {
				Main.Log?.Error("[map] pointer patches failed: " + e);
				Dispose();
			}
		}

		internal static void Dispose() {
			_aim = null;
			_clicking = 0;
			_selecting = null;
			_removing = false;
			_found = null;
			if (_harmony == null) return;
			try {
				_harmony.UnpatchSelf();
			} catch (Exception e) {
				Main.Log?.Error("[map] pointer unpatch failed: " + e);
			}
			_harmony = null;
		}

		private static bool RayPrefix(Vector3 screenPoint, ref Ray __result) {
			if (_aim == null) return true;
			var mouse = UnityEngine.Input.mousePosition;
			if (screenPoint.x != mouse.x || screenPoint.y != mouse.y) return true;
			var at = _aim.Value;
			var terrain = Game.FfState.Manager?.terrainManager;
			float ground = terrain != null ? terrain.GetHeight(at.x, at.z) : 0f;
			__result = new Ray(new Vector3(at.x, ground + RayHeight, at.z), Vector3.down);
			return false;
		}

		private static bool ButtonDownPrefix(int button, ref bool __result) {
			var pressing = UI.Controls.Press.Pressing;
			if (pressing == null || (int)pressing.Value != button) return true;
			__result = true;
			return false;
		}

		// The selection's area on the ground: the game takes it from the screen box's corners.
		private static bool WorldRectPrefix(ref Rect __result) {
			if (_selecting == null) return true;
			__result = _selecting.Value;
			return false;
		}

		// No screen filter: the game drops what lies outside the box on screen, and an empty rect
		// is its own "no filter". The area may run off the screen.
		private static bool ScreenRectPrefix(ref Rect __result) {
			if (_selecting == null) return true;
			__result = Rect.zero;
			return false;
		}

		// The clear and manage tools filter by the screen again, a frame later for trees, without
		// the terrain's rule that an empty filter is none. Only the mod's box hands them an empty
		// one: a dragged box always has a place on the screen.
		private static bool SelectionValidPrefix(GameObject obj, Rect filterRect, bool useFow, ref bool __result) {
			if (filterRect != Rect.zero || obj == null) return true;
			__result = !useFow || FOWSystem.instance == null || FOWSystem.instance.IsExplored(obj.transform.position);
			return false;
		}

		// The same test as the game's, but for what is selected already.
		private static bool AddSelectedPrefix(UIObjectSelection __instance, GameObject obj) {
			if (_found == null) return true;
			if (obj != null && (__instance.miscTags.Contains(obj.tag) || __instance.buildingTags.Contains(obj.tag))) _found.Add(obj);
			return false;
		}

		private static bool HighlightPrefix() => _found == null;

		private static bool MovementSoundPrefix() => _aim == null;

		private static bool KeyPrefix(KeyCode key, ref bool __result) {
			if (!_removing || key != KeyCode.LeftShift) return true;
			__result = true;
			return false;
		}

		private static bool OverUiPrefix(ref bool __result) {
			if (_clicking == 0) return true;
			__result = false;
			return false;
		}
	}
}
