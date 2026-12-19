using System;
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
	/// The patches are installed once per module load and removed when it is disposed.
	/// </summary>
	internal static class GamePointer {
		private const string HarmonyId = "farthestsight.map.pointer";
		private const float RayHeight = 5000f;

		private static HarmonyLib.Harmony _harmony;
		private static Vector3? _aim;
		private static int _clicking;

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
			} catch (Exception e) {
				Main.Log?.Error("[map] pointer patches failed: " + e);
				Dispose();
			}
		}

		internal static void Dispose() {
			_aim = null;
			_clicking = 0;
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
			__result = new Ray(new Vector3(at.x, RayHeight, at.z), Vector3.down);
			return false;
		}

		private static bool ButtonDownPrefix(int button, ref bool __result) {
			var pressing = UI.Controls.Press.Pressing;
			if (pressing == null || (int)pressing.Value != button) return true;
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
