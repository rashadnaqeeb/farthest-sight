using System;
using System.Collections.Generic;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using FarthestSight.UI.Tooltips;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Hud {
	/// <summary>
	/// The four challenges of a difficulty (Starting Resources, Hunting and Wildlife, Hostile
	/// Forces, Healthcare Adversity). The game draws them the same way on each difficulty of the new
	/// settlement setup and in the settlement's difficulty window: a name, and one or two plus or
	/// minus signs coloured for good, neutral or bad, with a tooltip on the row.
	/// </summary>
	internal static class DifficultyRows {
		/// <summary>The rows shown under an object, each marked by its tooltip.</summary>
		internal static GenericTooltipDataProvider[] Under(Component root) =>
			root.GetComponentsInChildren<GenericTooltipDataProvider>(false);

		/// <summary>One row: "Hostile Forces: plus plus, bad".</summary>
		internal static string Line(Transform entry) {
			string name = null;
			foreach (var text in entry.GetComponentsInChildren<TMPro.TMP_Text>(false))
				if (!string.IsNullOrWhiteSpace(UiText.Of(text))) { name = UiText.Of(text); break; }
			// Found by walking: the game's name for it has a slash, which Find takes for a path.
			Transform area = null;
			for (int i = 0; i < entry.childCount && area == null; i++)
				if (entry.GetChild(i).name == "Plus/MinusArea") area = entry.GetChild(i);
			if (area == null) return name;
			var marks = new List<string>();
			Image first = null;
			foreach (var image in area.GetComponentsInChildren<Image>(false)) {
				if (image.sprite == null) continue;
				if (first == null) first = image;
				bool minus = image.sprite.name.IndexOf("Minus", StringComparison.OrdinalIgnoreCase) >= 0;
				marks.Add(Loc.T(minus ? "hud.difficulty.minus" : "hud.difficulty.plus"));
			}
			if (marks.Count == 0) return name;
			return Loc.T("hud.difficulty.row", new { name, marks = string.Join(" ", marks), tone = Tone(first.color) });
		}

		/// <summary>Every row under an object on one line.</summary>
		internal static string Summary(Component root) {
			var said = new List<string>();
			foreach (var row in Under(root)) said.Add(Line(row.transform));
			return said.Count > 0 ? string.Join(". ", said) : null;
		}

		/// <summary>A level of one category (the advanced settings): its marks, then what the level
		/// gives, which is the tooltip of the level itself.</summary>
		internal static NodeVtable WithLevel(this NodeVtable node, Component level) {
			var name = node.SearchText;
			node.OnDetails = () => UI.Tooltips.Details.OpenPage(doc => {
				if (level == null) return;
				Write(doc, level);
				if (TooltipReader.Read(level) is UI.Tooltips.Renderers.PlainDetails text) doc.Text(text.Body);
			});
			return node.With(GraphNodes.TooltipPart(() => {
				// What the category is about comes first in the game's tooltip and is the same on every
				// level: said last, after what this level gives.
				var parts = TooltipReader.DescriptionParts(level, name?.Invoke());
				if (parts != null && parts.Count > 1) {
					parts.Add(parts[0]);
					parts.RemoveAt(0);
				}
				string marks = Summary(level), gives = TooltipReader.Join(parts);
				return marks != null && gives != null ? marks + ". " + gives : marks ?? gives;
			}));
		}

		/// <summary>What Space does on a difficulty: each row, with the game's description of it.</summary>
		internal static Action Details(Component root) => () => UI.Tooltips.Details.OpenPage(doc => {
			if (root != null) Write(doc, root);
		});

		private static void Write(DetailsDoc doc, Component root) {
			foreach (var row in Under(root)) {
				doc.Line(Line(row.transform));
				foreach (var text in row.toolTipRowKeyNames) doc.Text(text);
			}
		}

		// By hue: the game's green, orange (its neutral) and red.
		private static string Tone(Color color) {
			if (color.g > color.r + 0.15f) return Loc.T("hud.difficulty.good");
			if (color.r > color.g + 0.6f) return Loc.T("hud.difficulty.bad");
			return Loc.T("hud.difficulty.neutral");
		}
	}
}
