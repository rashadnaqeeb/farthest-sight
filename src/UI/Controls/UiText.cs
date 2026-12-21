using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.UI.Controls {
	/// <summary>
	/// The game writes its texts with two components: TextMeshPro (<see cref="TMP_Text"/>), and
	/// Unity's older <see cref="Text"/> in some windows. Both are a <see cref="Graphic"/>; this reads
	/// either, so the readers need no second copy of every walk.
	/// </summary>
	public static class UiText {
		/// <summary>Whether this component is one of the game's texts.</summary>
		public static bool Is(Component c) => c is TMP_Text || c is Text;

		/// <summary>The text a text component shows, raw (the speech layer cleans rich text), with
		/// the game's tutorials fitted to the mod (<see cref="Game.AdaptedText"/>). Null for
		/// anything that is not a text.</summary>
		public static string Of(Component c) {
			if (c is TMP_Text tmp) return Game.AdaptedText.Of(tmp.text?.Trim());
			if (c is Text text) return Game.AdaptedText.Of(text.text?.Trim());
			return null;
		}

		/// <summary>Shown and readable: enabled, not faded out, not empty.</summary>
		public static bool Readable(Graphic g) {
			if (g == null || !g.enabled) return false;
			if (g is TMP_Text tmp) return tmp.alpha > 0.01f && !string.IsNullOrWhiteSpace(tmp.text);
			if (g is Text text) return text.color.a > 0.01f && !string.IsNullOrWhiteSpace(text.text);
			return false;
		}

		// One list for every walk: the readers run several times a second.
		private static readonly List<Graphic> _graphics = new List<Graphic>();

		/// <summary>Every shown text under an object (the object's own included), in hierarchy
		/// order. Only active objects. The list is the caller's to fill.</summary>
		public static void Under(Component root, List<Graphic> into) {
			into.Clear();
			if (root == null) return;
			root.GetComponentsInChildren(false, _graphics);
			foreach (var g in _graphics)
				if ((g is TMP_Text || g is Text) && Readable(g)) into.Add(g);
		}

		/// <summary>The first readable text under an object, or null.</summary>
		public static Graphic First(Component root) {
			if (root == null) return null;
			root.GetComponentsInChildren(false, _graphics);
			foreach (var g in _graphics)
				if ((g is TMP_Text || g is Text) && Readable(g)) return g;
			return null;
		}
	}
}
