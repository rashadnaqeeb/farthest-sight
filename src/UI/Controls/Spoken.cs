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
		/// <summary>The parts that have something to say, joined as a spoken list. Null when none has.</summary>
		public static string Join(IEnumerable<string> parts) {
			var said = new List<string>();
			if (parts != null)
				foreach (string part in parts)
					if (!string.IsNullOrWhiteSpace(part)) said.Add(part.Trim());
			return said.Count == 0 ? null : string.Join(", ", said);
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
