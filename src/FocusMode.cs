using System;
using FarthestSight.Screens;
using UnityEngine;
using Screen = FarthestSight.Screens.Screen;
using UnityEngine.EventSystems;

namespace FarthestSight {
	/// <summary>
	/// Keeps the game's own keyboard handling quiet while a mod screen has the keyboard, and
	/// leaves the mouse alone.
	///
	/// The game reads every key through Unity's legacy Input class, which the host's
	/// <see cref="InputGate"/> patches once at start. Focus mode gives the gate its answers:
	/// - a key is swallowed while a mod screen has the keyboard and that screen does not hand the
	///   key to the game (<see cref="Screen.AllowsGameKey"/>);
	/// - the virtual buttons (Submit, Cancel, Camera Rotation) are swallowed with them, so Unity's
	///   UI module cannot press a selected button a second time;
	/// - Shift, Ctrl or Alt reads as held for the length of a modified click the mod sends
	///   (<see cref="UI.Controls.Press.Left(Component, UI.Controls.ClickModifier)"/>).
	///
	/// The UI module is a second path: it sends Enter to whatever uGUI control is selected, and a
	/// mouse click (or the mod's own synthetic click) selects a button. While blocking,
	/// <see cref="Tick"/> clears that selection every frame, unless it is a text field the player
	/// is typing in.
	///
	/// Blocking is on only while focus mode is active AND a mod screen is focused AND that screen
	/// does not hand the raw keyboard to the game. With no mod screen up (loading, the intro
	/// cinematic) the game keeps all its keys.
	/// </summary>
	public static class FocusMode {
		public static bool Active { get; private set; }

		/// <summary>True while the game's keys are being swallowed.</summary>
		public static bool Blocking => BlockingScreen != null;

		private static int _latchFrame = -1;
		private static Screen _latched;

		// The screen that blocks the game's keys: the one this frame's tick saw, even after it has
		// left the stack. A key the mod acts on can close the screen that was blocking (Escape
		// closing a window); the game, polling later in the same frame, must still not see that key.
		private static Screen BlockingScreen => _latchFrame == Time.frameCount ? _latched : BlockingScreenNow;

		private static Screen BlockingScreenNow {
			get {
				if (!Active) return null;
				var screen = ScreenManager.Current;
				return screen != null && !screen.CapturesRawInput ? screen : null;
			}
		}

		/// <summary>Turn focus mode off (module unload).</summary>
		public static void Reset() => Set(false);

		public static void Set(bool on) {
			if (on == Active) return;
			_latchFrame = -1;
			_latched = null;
			if (!on) {
				Active = false;
				InputGate.SwallowKey = null;
				InputGate.SwallowButton = null;
				InputGate.SimulateKey = null;
				return;
			}
			if (!InputGate.Installed) {
				Main.Log?.Error("[focus] the host's input gate is not installed; game hotkeys are not blocked");
				// Without focus mode only the keys that work everywhere are live: the player must know why.
				Tts.Speak(Loc.T("common.keys.unsupported"));
				return;
			}
			InputGate.SwallowKey = SwallowKey;
			InputGate.SwallowButton = SwallowButton;
			InputGate.SimulateKey = SimulateKey;
			Active = true;
		}

		/// <summary>Per frame, before the mod's input poll and long before the UI module runs.</summary>
		public static void Tick() {
			_latched = BlockingScreenNow;
			_latchFrame = Time.frameCount;
			if (_latched == null) return;
			var eventSystem = EventSystem.current;
			if (eventSystem == null) return;
			if (eventSystem.currentSelectedGameObject == null) return;
			if (UI.Controls.GameState.TypingInField) return;
			eventSystem.SetSelectedGameObject(null);
		}

		/// <summary>What focus mode is doing, for the dev server.</summary>
		public static string Describe() => "focus mode: " + (Active ? "on" : "off")
			+ "\nblocking: " + (Blocking ? "yes, for " + BlockingScreen.Key : "no")
			+ "\ngate installed: " + (InputGate.Installed ? "yes" : "no")
			+ "\ngate faults: " + InputGate.Faults + "\n";

		// These run inside the game's input reads, through the host's gate: they must never throw
		// (the gate keeps the key for the game if they do).
		private static bool SwallowKey(KeyCode key) {
			if (UI.Controls.Press.SendingModified && UI.Controls.Press.IsModifier(key)) return false;
			var screen = BlockingScreen;
			return screen != null && !screen.AllowsGameKey(key);
		}

		private static bool SwallowButton(string name) => BlockingScreen != null;

		private static bool SimulateKey(KeyCode key) => UI.Controls.Press.SendingModified && UI.Controls.Press.Simulates(key);
	}
}
