using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.UI.Controls {
	/// <summary>
	/// The words for the pieces the game's views are built from, read from the live piece at the
	/// moment of speaking: several parts joined as a spoken list, the texts under an object. A
	/// screen composes a line from these instead of gluing text itself.
	/// </summary>
	public static class Spoken {
		/// <summary>The parts that have something to say, joined as a spoken list. A part ending in
		/// a colon is a label: the next part is its value, after a space ("Year: 1"). Null when
		/// none has anything to say.</summary>
		public static string Join(IEnumerable<string> parts) {
			var said = new System.Text.StringBuilder();
			bool label = false;
			if (parts != null)
				foreach (string part in parts) {
					if (string.IsNullOrWhiteSpace(part)) continue;
					string trimmed = part.Trim();
					string plain = TextUtil.StripRichText(trimmed);
					if (!Says(plain)) {
						// Markup or punctuation alone says nothing, but a colon on its own marks
						// the part before it as a label ("Capacity", ":", "0 / 0").
						if (said.Length > 0 && (plain == ":" || plain == "\uff1a")) {
							said.Append(plain);
							label = true;
						}
						continue;
					}
					if (said.Length > 0) said.Append(label ? " " : ", ");
					said.Append(trimmed);
					label = plain.EndsWith(":") || plain.EndsWith("\uff1a");
				}
			return said.Length == 0 ? null : said.ToString();
		}

		private static bool Says(string text) {
			if (string.IsNullOrEmpty(text)) return false;
			foreach (char c in text)
				if (char.IsLetterOrDigit(c)) return true;
			return false;
		}

		/// <summary>The same for parts listed in place.</summary>
		public static string Join(params string[] parts) => Join((IEnumerable<string>)parts);

		private static readonly List<Graphic> _texts = new List<Graphic>();

		/// <summary>Every shown, non-empty text under an object, joined.</summary>
		public static string Texts(Component root) {
			if (root == null) return null;
			UiText.Under(root, _texts);
			var parts = new List<string>();
			foreach (var text in _texts)
				if (GraphBuilderControls.Shown(text)) parts.Add(UiText.Of(text));
			return Join(parts);
		}
	}
}
