using System;
using System.Collections.Generic;
using System.Text;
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

		/// <summary>The whole tooltip, spoken as the control's description: its heading, every
		/// paragraph and every line, less any that only repeat the control's name, and less a
		/// villager's summary, which Space opens. Null when it says nothing more than the name.</summary>
		public static string DescriptionOf(Component control, string name) =>
			control == null ? null : Join(Parts(TooltipSources.Spoken(control), name));

		/// <summary>What the tooltip of a line that shows a value explains: its sentences. Rows of
		/// further figures and headings are left to Space. Null when it explains nothing.</summary>
		public static string ExplanationOf(Component source, string line) =>
			source == null ? null : Join(Parts(TooltipSources.Spoken(source), line)?.FindAll(TextUtil.IsSentence));

		/// <summary>The same for a text of the game's.</summary>
		public static string ExplanationOf(string text, string line) =>
			string.IsNullOrEmpty(text) ? null : Join(Parts(new PlainDetails(null, text), line).FindAll(TextUtil.IsSentence));

		/// <summary>The parts of the whole tooltip, one a line of its page, cleaned, less any that only
		/// repeat the control's name. Empty when there is nothing beyond the name; null when there is
		/// no tooltip.</summary>
		public static List<string> DescriptionParts(Component control, string name) =>
			control == null ? null : Parts(Read(control) as PlainDetails, name);

		private static List<string> Parts(PlainDetails text, string name) {
			if (text == null) return null;
			string same = Comparable(name);
			var parts = new List<string>();
			void Add(string part, bool heading = false) {
				part = TextUtil.StripRichText(part)?.Trim();
				if (GameData.IsMissing(part)) return;
				if (Says(same, Comparable(part))) return;
				// "Toggle Building Production", on the switch "Production": what a switch is for.
				if (part == Game.GameText.Get("BuildingInfo_ButtonProductionToggle")?.Trim()) return;
				parts.Add(heading && !TextUtil.EndsWithColon(part) ? part + ":" : part);
			}
			if (!GameData.IsBlank(text.Header)) Add(text.Header);
			foreach (string paragraph in TextUtil.Paragraphs(text.Body)) Add(paragraph);
			foreach (var line in text.Lines) Add(line.Text, line.Heading);
			return parts;
		}

		/// <summary>Parts read as one: a part that ends a sentence is followed by a space, any other
		/// by a comma.</summary>
		public static string Join(List<string> parts) {
			if (parts == null || parts.Count == 0) return null;
			var said = new StringBuilder();
			foreach (string part in parts) {
				if (said.Length > 0) said.Append(".!?:,\u3002".IndexOf(said[said.Length - 1]) >= 0 ? " " : ", ");
				said.Append(part);
			}
			return said.ToString();
		}

		// Whether the name already says this: it is the name, or one of the parts of a name put
		// together from several ("Berries, abundance 2 of 3").
		private static bool Says(string name, string part) {
			if (name == null || part == null) return false;
			for (int at = name.IndexOf(part, System.StringComparison.Ordinal); at >= 0; at = name.IndexOf(part, at + 1, System.StringComparison.Ordinal)) {
				int end = at + part.Length;
				if ((at == 0 || at >= 2 && name[at - 1] == ' ' && ",.".IndexOf(name[at - 2]) >= 0)
					&& (end == name.Length || ",.".IndexOf(name[end]) >= 0 || CountFollows(name, end))) return true;
			}
			return false;
		}

		// Whether the name goes on with how many there are: "Berries 40", "Berries x40".
		private static bool CountFollows(string name, int end) {
			if (name[end] != ' ') return false;
			int at = end + 1;
			if (at < name.Length && name[at] == 'x') at++;
			return at < name.Length && char.IsDigit(name[at]);
		}

		// A text as it compares with a name: no markup, case or closing stop or colon.
		private static string Comparable(string text) {
			text = TextUtil.StripRichText(text)?.Trim().TrimEnd('.', ':', '\uff1a', '\u3002', ' ');
			return string.IsNullOrEmpty(text) ? null : text.ToLowerInvariant();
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
