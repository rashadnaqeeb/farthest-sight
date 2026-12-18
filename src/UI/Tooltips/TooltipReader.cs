using System;
using FarthestSight.UI.Tooltips.Renderers;
using UnityEngine;

namespace FarthestSight.UI.Tooltips {
	/// <summary>
	/// Reads the game's tooltip for a control without showing it: what the player would see by
	/// resting the mouse there. The game's tooltip sources sit on the control or just above it.
	/// </summary>
	public static class TooltipReader {
		/// <summary>The tooltip of a control as a thing the details page can show, or null when it has none.</summary>
		public static object Read(Component control) => TooltipSources.Read(control);

		/// <summary>The name the tooltip gives the control (its header), or null.</summary>
		public static string NameOf(Component control) {
			if (!(Read(control) is PlainDetails text)) return null;
			return GameData.IsBlank(text.Header) ? null : TextUtil.StripRichText(text.Header);
		}

		/// <summary>The tooltip's text when it is one paragraph and says more than the control's
		/// name: spoken as the control's description. Null otherwise.</summary>
		public static string DescriptionOf(Component control, string name) {
			if (control == null) return null;
			if (!(Read(control) is PlainDetails text) || text.Lines.Count > 0) return null;
			string only = OneParagraph(text.Body);
			if (only == null || string.Equals(only, TextUtil.StripRichText(name), StringComparison.OrdinalIgnoreCase)) return null;
			return only;
		}

		/// <summary>A text that is one paragraph, cleaned. Null for a longer one, and for none.</summary>
		public static string OneParagraph(string body) {
			string only = null;
			foreach (string paragraph in TextUtil.Paragraphs(body)) {
				if (only != null) return null;
				only = TextUtil.StripRichText(paragraph);
			}
			return GameData.IsMissing(only) ? null : only;
		}
	}
}
