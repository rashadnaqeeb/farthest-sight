using System.Text;
using FarthestSight.UI.Tooltips.Renderers;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.UI.Tooltips {
	/// <summary>
	/// The game's tooltip sources on a control, read at rest. A control's tooltip is a provider
	/// component on the control or on the row that holds it (<c>GenericTooltipDataProvider</c>,
	/// or a <c>ReroutedTooltipDataProvider</c> pointing at one). The game's tooltip shows its rows
	/// as a column of names beside a column of values; a row without a value is a paragraph.
	/// </summary>
	public static class TooltipSources {
		// How far above a control its row may hold the tooltip (a slider's row is two levels up).
		private const int RowDepth = 3;

		/// <summary>The tooltip of a control as a thing the details page can show, or null.</summary>
		public static object Read(Component control) {
			var provider = Provider(control);
			if (provider == null) return null;
			var text = Text(provider);
			return text == null ? null : new PlainDetails(null, text) { Again = () => Again(control) };
		}

		private static PlainDetails Again(Component control) {
			if (control == null) return null;
			var provider = Provider(control);
			string text = provider != null ? Text(provider) : null;
			return text == null ? null : new PlainDetails(null, text);
		}

		/// <summary>The generic provider that answers for this control, or null.</summary>
		public static GenericTooltipDataProvider Provider(Component control) {
			if (control == null) return null;
			Transform t = control.transform;
			for (int depth = 0; depth <= RowDepth && t != null; depth++, t = t.parent) {
				// A level that holds another control is a list of rows: its tooltip is not this one's.
				if (depth > 0 && HoldsOtherControl(t, control)) return null;
				var generic = t.GetComponent<GenericTooltipDataProvider>();
				if (generic != null) return generic;
				var rerouted = t.GetComponent<ReroutedTooltipDataProvider>();
				if (rerouted != null && rerouted.provider != null) return rerouted.provider;
			}
			return null;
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
					if (hasName && hasValue) sb.Append(name.Trim()).Append(": ").Append(value.Trim());
					else sb.Append(hasName ? name.Trim() : value.Trim());
				}
				return sb.Length == 0 ? null : sb.ToString();
			} finally {
				provider.PreHideToolTip();
			}
		}
	}
}
