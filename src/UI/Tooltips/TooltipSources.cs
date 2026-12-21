using System.Collections.Generic;
using System.Text;
using FarthestSight.UI.Tooltips.Renderers;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.UI.Tooltips {
	/// <summary>
	/// The game's tooltip sources on a control, read at rest. A control's tooltip is a provider
	/// component on the control, on the row that holds it, or on the pictures inside it, which the
	/// game shows as the mouse passes over that part (<c>GenericTooltipDataProvider</c>, or a
	/// <c>ReroutedTooltipDataProvider</c> pointing at one). The game's tooltip shows its rows
	/// as a column of names beside a column of values; a row without a value is a paragraph. The
	/// game's tooltips of a kind of their own are written out by <see cref="SpecialTooltips"/>.
	/// </summary>
	public static class TooltipSources {
		// How far above a control its row may hold the tooltip (a slider's row is two levels up).
		private const int RowDepth = 3;

		/// <summary>The tooltip of a control as a thing the details page can show, or null.</summary>
		public static object Read(Component control) {
			var text = Text(control, true);
			return text == null ? null : new PlainDetails(null, text) { Again = () => Again(control) };
		}

		/// <summary>The tooltip of a control as it is spoken with the control, or null: a villager's
		/// summary is left to the details page, all but their ailments.</summary>
		public static PlainDetails Spoken(Component control) {
			var text = Text(control, false);
			return text == null ? null : new PlainDetails(null, text);
		}

		private static PlainDetails Again(Component control) {
			string text = Text(control, true);
			return text == null ? null : new PlainDetails(null, text);
		}

		/// <summary>The generic provider that answers for this control, or null.</summary>
		public static GenericTooltipDataProvider Provider(Component control) {
			foreach (var source in Sources(control))
				if (source is GenericTooltipDataProvider generic) return generic;
			return null;
		}

		// Every tooltip that answers for the control: its own, else its row's, else all those on the
		// parts inside it.
		private static List<ITooltipDataProvider> Sources(Component control) {
			var found = new List<ITooltipDataProvider>();
			if (control == null) return found;
			var own = On(control.transform);
			if (own != null) {
				found.Add(own);
				return found;
			}
			// A villager's or a pet's slot shows its states as pictures inside, beside a button or two: nothing
			// above speaks for one slot.
			if (control.GetComponent<UIVillagerWindowResident>() != null || control.GetComponent<UIPetResident>() != null) {
				Inside(control, found);
				return found;
			}
			Transform t = control.transform.parent;
			for (int depth = 1; depth <= RowDepth && t != null; depth++, t = t.parent) {
				// A level that holds another control is a list of rows: its tooltip is not this one's.
				if (HoldsOtherControl(t, control)) break;
				var above = On(t);
				if (above != null) {
					found.Add(above);
					return found;
				}
			}
			// A control that holds others is a panel that takes clicks: what is in it speaks for itself.
			if (!HoldsControlInside(control)) Inside(control, found);
			return found;
		}

		// The provider on an object, of a kind the mod reads.
		private static ITooltipDataProvider On(Transform t) {
			var generic = t.GetComponent<GenericTooltipDataProvider>();
			if (generic != null) return generic;
			var rerouted = t.GetComponent<ReroutedTooltipDataProvider>();
			if (rerouted != null && rerouted.provider != null) return rerouted.provider;
			return SpecialTooltips.On(t);
		}

		// The tooltips of the shown parts inside a control, less those that belong to a control in it.
		// The game shows none on a part it has switched off for the mouse or faded out.
		private static void Inside(Component control, List<ITooltipDataProvider> found) {
			foreach (var component in control.GetComponentsInChildren<ITooltipDataProvider>(false)) {
				var part = component as Component;
				if (part == null || !Reachable(part.transform, control.transform)) continue;
				var source = On(part.transform);
				if (source != null && !found.Contains(source)) found.Add(source);
			}
		}

		private static bool Reachable(Transform part, Transform control) {
			var cursor = part.GetComponent<CursorOverTooltip>();
			if (cursor != null && !cursor.enabled) return false;
			for (var t = part; t != null && t != control; t = t.parent) {
				if (t.GetComponent<Selectable>() != null || t.GetComponent<CEToggle>() != null) return false;
				var group = t.GetComponent<CanvasGroup>();
				if (group != null && group.alpha <= 0.01f) return false;
			}
			return true;
		}

		private static bool HoldsControlInside(Component control) {
			foreach (var other in control.GetComponentsInChildren<Selectable>(false))
				if (other.transform != control.transform && !(other is Scrollbar)) return true;
			foreach (var other in control.GetComponentsInChildren<CEToggle>(false))
				if (other.transform != control.transform) return true;
			return false;
		}

		/// <summary>The first row of a provider's tooltip: its name, which is the name of what it
		/// is over (an item, a need, a state) in the game's icon tooltips, and its value, if any.
		/// Nulls when it has none.</summary>
		public static (string name, string value) FirstRow(GenericTooltipDataProvider provider) {
			if (provider == null) return (null, null);
			provider.PreSendProviderToReceiver();
			try {
				var names = provider.toolTipRowKeyNames;
				var values = provider.toolTipRowValues;
				for (int i = 0; i < names.Count; i++) {
					string name = names[i];
					string value = i < values.Count ? values[i] : null;
					if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(value)) continue;
					return (Clean(name), Clean(value));
				}
				return (null, null);
			} finally {
				provider.PreHideToolTip();
			}
		}

		// The row's first line: a long row is a name, then a paragraph about it.
		private static string Clean(string text) {
			if (string.IsNullOrWhiteSpace(text)) return null;
			text = text.Trim();
			int end = text.IndexOf('\n');
			if (end > 0) text = text.Substring(0, end);
			return TextUtil.StripRichText(text).Trim();
		}

		private static bool HoldsOtherControl(Transform level, Component control) {
			foreach (var other in level.GetComponentsInChildren<Selectable>(false))
				if (!other.transform.IsChildOf(control.transform) && !control.transform.IsChildOf(other.transform) && !(other is Scrollbar))
					return true;
			foreach (var other in level.GetComponentsInChildren<CEToggle>(false))
				if (!other.transform.IsChildOf(control.transform) && !control.transform.IsChildOf(other.transform))
					return true;
			return false;
		}

		// The texts of every tooltip of the control, a paragraph each; none twice (the game puts one
		// tooltip on a picture and again on what holds it).
		private static string Text(Component control, bool summaries) {
			var sources = Sources(control);
			if (sources.Count == 0) return null;
			// The villager's own summary comes after what is wrong with them, and leaves out the
			// illnesses where they have a tooltip of their own.
			bool illnesses = false;
			foreach (var source in sources) illnesses |= source is ResidentDiseaseTooltipDataProvider;
			var texts = new List<string>();
			void Add(string text) {
				if (text != null && !texts.Contains(text)) texts.Add(text);
			}
			foreach (var source in sources)
				if (source is GenericTooltipDataProvider generic) Add(Text(generic));
				else if (!(source is VillagerTooltipDataProvider)) Add(SpecialTooltips.Text(source));
			foreach (var source in sources)
				if (source is VillagerTooltipDataProvider villager)
					Add(summaries ? SpecialTooltips.Villager(villager, !illnesses) : illnesses ? null : SpecialTooltips.Ailments(villager));
			return texts.Count == 0 ? null : string.Join("\n\n", texts);
		}

		// The rows as the game would show them now: the provider's owner may fill them just before
		// showing, so it is told, as the game tells it, and told after that the tooltip is gone.
		private static string Text(GenericTooltipDataProvider provider) {
			provider.PreSendProviderToReceiver();
			try {
				var names = provider.toolTipRowKeyNames;
				var values = provider.toolTipRowValues;
				var sb = new StringBuilder();
				for (int i = 0; i < names.Count; i++) {
					string name = names[i];
					string value = i < values.Count ? values[i] : null;
					bool hasName = !string.IsNullOrWhiteSpace(name);
					bool hasValue = !string.IsNullOrWhiteSpace(value);
					if (!hasName && !hasValue) continue;
					if (sb.Length > 0) sb.Append("\n\n");
					// Some of the game's names end in a colon of their own, some do not.
					if (hasName && hasValue) sb.Append(TextUtil.WithoutColon(name.Trim())).Append(": ").Append(value.Trim());
					else if (hasName && Heads(names, values, i)) sb.Append("<b>").Append(TextUtil.WithoutColon(name.Trim())).Append("</b>");
					else sb.Append(hasName ? Game.AdaptedText.Of(name.Trim()) : value.Trim());
				}
				return sb.Length == 0 ? null : sb.ToString();
			} finally {
				provider.PreHideToolTip();
			}
		}

		// A name alone with named values under it is their heading ("Recurring", "Age Brackets:"),
		// marked as the game marks one inside a text. A sentence is not.
		private static bool Heads(List<string> names, List<string> values, int row) {
			string said = TextUtil.StripRichText(names[row])?.Trim() ?? "";
			if (said.IndexOf('\n') >= 0 || said.EndsWith(".") || said.EndsWith("\u3002")) return false;
			for (int i = row + 1; i < names.Count; i++) {
				bool hasName = !string.IsNullOrWhiteSpace(names[i]);
				bool hasValue = i < values.Count && !string.IsNullOrWhiteSpace(values[i]);
				if (hasName || hasValue) return hasName && hasValue;
			}
			return false;
		}
	}
}
