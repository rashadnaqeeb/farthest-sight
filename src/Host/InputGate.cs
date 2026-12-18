using System;
using HarmonyLib;
using UnityEngine;

namespace FarthestSight {
	/// <summary>
	/// The gate between the keyboard and the game. The game reads every key through Unity's legacy
	/// <c>Input</c> class: its hotkeys through <c>HotkeyManager</c>, Escape and the click modifiers
	/// directly, and Unity's UI module reads Submit and Cancel the same way. These wrappers are
	/// patched once, here in the host, as the game starts: before the game's own code is compiled,
	/// so no caller has the wrappers inlined, and never again, so a module reload cannot leave a
	/// window in which they are unpatched.
	///
	/// The module decides. While <see cref="SwallowKey"/> answers true for a key the game is told it
	/// is not pressed; <see cref="SimulateKey"/> makes a key read as held (a modified click the mod
	/// sends). Mouse buttons always pass. The mod itself reads the keyboard through the Input
	/// System, which this gate does not touch.
	///
	/// The deciders run inside the game's input reads: they must never throw. A throw is caught
	/// here and the game keeps the key.
	/// </summary>
	public static class InputGate {
		/// <summary>True: the game must not see this key. Set by the module; null passes everything.</summary>
		public static Func<KeyCode, bool> SwallowKey;

		/// <summary>True: the game must see this key as held, whatever the keyboard says.</summary>
		public static Func<KeyCode, bool> SimulateKey;

		/// <summary>True: the game must not see this virtual button (Submit, Cancel, Camera Rotation).</summary>
		public static Func<string, bool> SwallowButton;

		/// <summary>Dev builds: keys the dev server presses, as the game should read them this frame.
		/// Bit 1: held; bit 2: went down this frame; bit 4: came up this frame. A swallowed key stays
		/// swallowed, as a real one would.</summary>
		public static Func<KeyCode, int> DevKeys;
		/// <summary>True when the patches are in.</summary>
		public static bool Installed { get; private set; }

		/// <summary>How many times a decider threw; the game kept the key each time.</summary>
		public static int Faults;

		private static HarmonyLib.Harmony _harmony;

		internal static void Install(ModLogger log) {
			if (_harmony != null) return;
			_harmony = new HarmonyLib.Harmony("farthestsight.inputgate");
			var input = typeof(Input);
			var self = typeof(InputGate);
			try {
				var keyCode = new[] { typeof(KeyCode) };
				var name = new[] { typeof(string) };
				_harmony.Patch(AccessTools.Method(input, nameof(Input.GetKey), keyCode), prefix: new HarmonyMethod(self, nameof(HeldPrefix)));
				_harmony.Patch(AccessTools.Method(input, nameof(Input.GetKeyDown), keyCode), prefix: new HarmonyMethod(self, nameof(DownPrefix)));
				_harmony.Patch(AccessTools.Method(input, nameof(Input.GetKeyUp), keyCode), prefix: new HarmonyMethod(self, nameof(UpPrefix)));
				_harmony.Patch(AccessTools.Method(input, nameof(Input.GetKey), name), prefix: new HarmonyMethod(self, nameof(NamePrefix)));
				_harmony.Patch(AccessTools.Method(input, nameof(Input.GetKeyDown), name), prefix: new HarmonyMethod(self, nameof(NamePrefix)));
				_harmony.Patch(AccessTools.Method(input, nameof(Input.GetKeyUp), name), prefix: new HarmonyMethod(self, nameof(NamePrefix)));
				_harmony.Patch(AccessTools.Method(input, nameof(Input.GetButton), name), prefix: new HarmonyMethod(self, nameof(ButtonPrefix)));
				_harmony.Patch(AccessTools.Method(input, nameof(Input.GetButtonDown), name), prefix: new HarmonyMethod(self, nameof(ButtonPrefix)));
				_harmony.Patch(AccessTools.Method(input, nameof(Input.GetButtonUp), name), prefix: new HarmonyMethod(self, nameof(ButtonPrefix)));
				Installed = true;
			} catch (Exception e) {
				// Half-patched is worse than off: some keys blocked, others not.
				_harmony.UnpatchSelf();
				log.Error("[input gate] patching Unity's input failed; the game's keys cannot be blocked: " + e);
			}
		}

		private static bool Swallows(KeyCode key) {
			if (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6) return false;
			try {
				var f = SwallowKey;
				return f != null && f(key);
			} catch {
				Faults++;
				return false;
			}
		}

		private static bool Simulates(KeyCode key) {
			try {
				var f = SimulateKey;
				return f != null && f(key);
			} catch {
				Faults++;
				return false;
			}
		}

		private static bool HeldPrefix(KeyCode key, ref bool __result) {
			if (Simulates(key)) { __result = true; return false; }
			return Read(key, 1, ref __result);
		}

		private static bool DownPrefix(KeyCode key, ref bool __result) => Read(key, 2, ref __result);

		private static bool UpPrefix(KeyCode key, ref bool __result) => Read(key, 4, ref __result);

		// Swallowed: false. Pressed by the dev server: true. Otherwise Unity answers.
		private static bool Read(KeyCode key, int bit, ref bool __result) {
			if (Swallows(key)) { __result = false; return false; }
			if (Dev(key, bit)) { __result = true; return false; }
			return true;
		}

		private static bool Dev(KeyCode key, int bit) {
			try {
				var f = DevKeys;
				return f != null && (f(key) & bit) != 0;
			} catch {
				Faults++;
				return false;
			}
		}

		// Keys by name ("escape", "left shift"): nothing in the game reads these, but a library may.
		// While anything is swallowed, so are they.
		private static bool NamePrefix(ref bool __result) {
			if (!Swallows(KeyCode.None)) return true;
			__result = false;
			return false;
		}

		private static bool ButtonPrefix(string buttonName, ref bool __result) {
			try {
				var f = SwallowButton;
				if (f == null || !f(buttonName)) return true;
			} catch {
				Faults++;
				return true;
			}
			__result = false;
			return false;
		}
	}
}
