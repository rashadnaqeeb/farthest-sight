using System;
using UnityEngine.InputSystem;

namespace FarthestSight.Input {
	/// <summary>The legacy Input key code for an Input System key: the mod reads the keyboard
	/// through the Input System, the game through the legacy class.</summary>
	public static class KeyCodes {
		/// <summary>The legacy key code, or None for a key the legacy class has no name for.</summary>
		public static UnityEngine.KeyCode Of(Key key) {
			switch (key) {
				case Key.Enter: return UnityEngine.KeyCode.Return;
				case Key.NumpadEnter: return UnityEngine.KeyCode.KeypadEnter;
				case Key.LeftCtrl: return UnityEngine.KeyCode.LeftControl;
				case Key.RightCtrl: return UnityEngine.KeyCode.RightControl;
				case Key.LeftMeta: return UnityEngine.KeyCode.LeftWindows;
				case Key.RightMeta: return UnityEngine.KeyCode.RightWindows;
				case Key.Backquote: return UnityEngine.KeyCode.BackQuote;
				case Key.PageUp: return UnityEngine.KeyCode.PageUp;
				case Key.PageDown: return UnityEngine.KeyCode.PageDown;
				case Key.NumpadPlus: return UnityEngine.KeyCode.KeypadPlus;
				case Key.NumpadMinus: return UnityEngine.KeyCode.KeypadMinus;
				case Key.NumpadMultiply: return UnityEngine.KeyCode.KeypadMultiply;
				case Key.NumpadDivide: return UnityEngine.KeyCode.KeypadDivide;
				case Key.NumpadPeriod: return UnityEngine.KeyCode.KeypadPeriod;
				case Key.Equals: return UnityEngine.KeyCode.Equals;
				case Key.LeftBracket: return UnityEngine.KeyCode.LeftBracket;
				case Key.RightBracket: return UnityEngine.KeyCode.RightBracket;
			}
			string name = key.ToString();
			if (name.StartsWith("Digit", StringComparison.Ordinal)) name = "Alpha" + name.Substring(5);
			else if (name.StartsWith("Numpad", StringComparison.Ordinal)) name = "Keypad" + name.Substring(6);
			return Enum.TryParse(name, out UnityEngine.KeyCode code) ? code : UnityEngine.KeyCode.None;
		}
	}
}
