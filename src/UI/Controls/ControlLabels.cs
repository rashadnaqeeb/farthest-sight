using System.Collections.Generic;
using FarthestSight.UI.Tooltips;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.UI.Controls {
	/// <summary>
	/// Finds the text a sighted player reads as a control's name. The game keeps no reference from
	/// a control to its label: a button's label is a text inside it, a toggle's, slider's or
	/// dropdown's label is a text beside it in the same row, and an icon button is named only by
	/// its tooltip. All of it is read live from the shown texts and returned raw (the speech layer
	/// cleans rich text).
	///
	/// A screen that knows better passes its own label to the node factory instead.
	/// </summary>
	public static class ControlLabels {
		// How far up from a control its row can be: control, its wrapper, the row.
		private const int RowDepth = 3;

		private static readonly List<Graphic> _texts = new List<Graphic>();
		private static readonly List<Selectable> _selectables = new List<Selectable>();

		/// <summary>The control's name: the text inside it (for a control that carries its own),
		/// else the text beside it in its row, else a text field's placeholder, else its tooltip's
		/// name. Null when it has none.</summary>
		public static string Of(Component control) {
			var text = TextOf(control);
			if (text != null) return UiText.Of(text);
			// A text field with nothing beside it is named by its placeholder, as on screen.
			if (control is TMP_InputField field && field.placeholder is TMP_Text placeholder
				&& !string.IsNullOrWhiteSpace(placeholder.text)) return placeholder.text;
			if (control is InputField legacy && legacy.placeholder is Text legacyPlaceholder
				&& !string.IsNullOrWhiteSpace(legacyPlaceholder.text)) return legacyPlaceholder.text;
			return TooltipName(control);
		}

		/// <summary>The text object that names the control: inside it, else beside it. Null when
		/// only a tooltip names it. A reader that lists a view's texts uses this to leave out the
		/// ones that are already spoken as a control's name.</summary>
		public static Graphic TextOf(Component control) {
			if (control == null) return null;
			if (IsButton(control)) return Inside(control); // a button is never named by a text beside it
			return (HasOwnText(control) ? Inside(control) : null) ?? Beside(control)
				// A slider that holds its own label (the row is the slider).
				?? (control is Slider ? Inside(control) : null);
		}

		/// <summary>The first shown, non-empty text inside the control.</summary>
		public static Graphic Inside(Component control) => control == null ? null : UiText.First(control);

		/// <summary>The text that shows a slider's value in a row of a label, a value and the slider:
		/// the first shown text of the row after its label, inside the slider or beside it. Null when
		/// the row has no second text.</summary>
		public static Graphic ValueBeside(Component control) {
			var label = TextOf(control);
			if (label == null) return null;
			Transform row = label.transform.parent;
			for (int depth = 0; depth < RowDepth && row != null; depth++, row = row.parent) {
				if (!control.transform.IsChildOf(row) && !row.IsChildOf(control.transform)) continue;
				UiText.Under(row, _texts);
				bool past = false;
				foreach (var text in _texts) {
					if (text == label) { past = true; continue; }
					if (past) return text;
				}
				return null;
			}
			return null;
		}

		/// <summary>The first shown, non-empty text beside the control: in its parent, or up to
		/// <see cref="RowDepth"/> levels up as long as that level holds no other control (a level
		/// with several controls is a list of rows, not a row).</summary>
		public static Graphic Beside(Component control) {
			if (control == null) return null;
			Transform inner = control.transform;
			for (int depth = 0; depth < RowDepth && inner.parent != null; depth++) {
				Transform row = inner.parent;
				row.GetComponentsInChildren(false, _selectables);
				foreach (var other in _selectables)
					if (!other.transform.IsChildOf(control.transform) && !(other is Scrollbar)) return null;
				// The game's own toggles are controls too: a row of them is no label's row.
				foreach (var other in row.GetComponentsInChildren<CEToggle>(false))
					if (!other.transform.IsChildOf(control.transform) && !control.transform.IsChildOf(other.transform)) return null;
				UiText.Under(row, _texts);
				foreach (var text in _texts)
					if (!text.transform.IsChildOf(control.transform)) return text;
				inner = row;
			}
			return null;
		}

		/// <summary>The label of a row that holds several controls: the first shown text directly
		/// under the control's parent row that is not part of any control. For a screen to name
		/// each control of such a row itself (<see cref="Beside"/> gives up on a row of several).</summary>
		public static string RowLabel(Component control) {
			if (control == null || control.transform.parent == null) return null;
			UiText.Under(control.transform.parent, _texts);
			foreach (var text in _texts)
				if (text.GetComponentInParent<Selectable>() == null) return UiText.Of(text);
			return null;
		}

		/// <summary>The name the control's tooltip gives it, read at rest without showing the
		/// tooltip: the game's short name for what the tooltip describes where it has one ("Herd
		/// Size" for "Set the maximum herd size..."). Null when it has none.</summary>
		public static string TooltipName(Component control) {
			string name = FromTooltip(control);
			return Game.GameText.ShortFor(name) ?? (OneSentence(name) ? name.TrimEnd('.', '\u3002') : name);
		}

		// A sentence for a name ("Locate this building's grazing area on the map.") drops its stop: the
		// role and state follow it.
		private static bool OneSentence(string name) =>
			name != null && name.IndexOfAny(new[] { '.', '\u3002' }) == name.Length - 1;

		private static string FromTooltip(Component control) {
			if (control == null) return null;
			string name = Details.NameOfControl(control);
			if (!string.IsNullOrWhiteSpace(name)) return name;
			// A tooltip with no heading, on a control with no text (an icon button): its one
			// paragraph is what the control is ("Choose Random Map Seed").
			if (TooltipReader.Read(control) is FarthestSight.UI.Tooltips.Renderers.PlainDetails text) {
				string only = TooltipReader.OneParagraph(text.Body);
				if (only != null) return only;
				// A longer tooltip starts with the name of what the control is (a policy, a perk).
				var (first, _) = FarthestSight.UI.Tooltips.TooltipSources.FirstRow(FarthestSight.UI.Tooltips.TooltipSources.Provider(control));
				return first;
			}
			return null;
		}

		// A dropdown's inner text is its current option and a text field's is what was typed: neither
		// is a name. A slider has no text of its own.
		private static bool HasOwnText(Component control)
			=> !(control is TMP_Dropdown) && !(control is Dropdown) && !(control is TMP_InputField) && !(control is InputField) && !(control is Slider);

		// A lone picture button would otherwise take the nearest heading as its name.
		private static bool IsButton(Component control) => control is Button;
	}
}
