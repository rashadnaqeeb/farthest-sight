using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using TMPro;
using UnityEngine;

namespace FarthestSight.Panels {
	/// <summary>
	/// The game's Hints switch, which some of its windows have. While it is on the game writes its
	/// hints over the parts of the window they are about; here they come right after the switch, so
	/// that turning it on shows what it did, and are read nowhere else in the window.
	/// </summary>
	internal static class HintsSwitch {
		/// <summary>In a window a reader reads: the switch where the reader meets it, the hints after
		/// it. <paramref name="hints"/> is the window's own list of what the switch shows.</summary>
		internal static void At(GraphBuilder b, ViewReader reader, CEToggle toggle, List<GameObject> hints) {
			if (hints != null) reader.Skip(hints.ToArray());
			if (toggle != null) reader.At(toggle, () => Add(b, toggle, hints));
		}

		/// <summary>The switch and its hints, here.</summary>
		internal static void Add(GraphBuilder b, CEToggle toggle, List<GameObject> hints) {
			b.Toggle(toggle, () => GameText.Get("Label_Hints"));
			if (!GraphBuilderControls.Shown(toggle) || !toggle.isToggledOn || hints == null) return;
			// Some windows hold one hint in several places.
			var said = new HashSet<string>();
			foreach (var part in hints) {
				if (part == null) continue;
				foreach (var text in part.GetComponentsInChildren<TMP_Text>(true)) {
					if (!IsHint(text.transform, part.transform)) continue;
					string words = Words(text);
					if (string.IsNullOrWhiteSpace(words) || !said.Add(words)) continue;
					var its = text;
					b.Line("hint:" + its.GetInstanceID(), () => its != null ? Words(its) : null);
				}
			}
		}

		// Beside its hints a window may show an example, such as a row of goods: not a hint.
		private static bool IsHint(Transform text, Transform part) {
			for (var t = text; t != null; t = t.parent) {
				if (t.name.StartsWith("HelpMessage")) return true;
				if (t == part) return false;
			}
			return false;
		}

		// By its term: a hint inside a part that is closed (a crop field's list of crops) has not
		// been put into the game's language yet.
		private static string Words(TMP_Text text) {
			var term = text.GetComponent<I2.Loc.Localize>()?.Term;
			string words = GameText.Get(term);
			return words != null ? AdaptedText.Of(words.Trim()) : UiText.Of(text);
		}
	}
}
