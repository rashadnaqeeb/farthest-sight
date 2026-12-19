using System.Collections.Generic;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Overview {
	/// <summary>
	/// The game's tables: a row of column names ("Column Headers"), then rows of as many texts.
	/// Each row is one line, its first cell, then each other cell after its column's name, the
	/// empty and zero ones left out: "Protein, Produced: 50, Consumed: 36". A row the game opens
	/// and closes (a category of the annual report) is its button: Enter opens it.
	/// </summary>
	internal static class Tables {
		internal static void Steer(ViewReader reader, GraphBuilder b, Component view) {
			foreach (var header in view.GetComponentsInChildren<Transform>(true)) {
				if (header.name != "Column Headers" || header.parent == null) continue;
				var heads = Cells(header);
				if (heads.Count < 2) continue;
				reader.Skip(header);
				foreach (var row in header.parent.GetComponentsInChildren<Transform>(true)) {
					if (row == header || Cells(row).Count != heads.Count) continue;
					var r = row;
					reader.At(row, () => {
						System.Func<string> label = () => Line(heads, Cells(r));
						var button = r.GetComponentInChildren<Button>(false);
						if (button != null) b.Button(button, label);
						else b.Line(r, label);
					});
				}
			}
		}

		/// <summary>The annual report: its tables, its three page tabs named (they show only
		/// icons), and its graph left out (axis numbers and a legend; the tables hold the figures).</summary>
		internal static void Report(ViewReader reader, GraphBuilder b, UIReportWindow view) {
			Steer(reader, b, view);
			foreach (var part in view.GetComponentsInChildren<Transform>(true))
				if (part.name.StartsWith("Graph", System.StringComparison.Ordinal)) reader.Skip(part);
			foreach (var toggle in view.GetComponentsInChildren<Toggle>(true)) {
				string term = null;
				string place = toggle.transform.parent != null ? toggle.transform.parent.name : "";
				if (place.Contains("Food")) term = "ReportWindow_FoodProduction";
				else if (place.Contains("Item")) term = "ReportWindow_GoodsAndMaterialsProduction";
				else if (place.Contains("Villager")) term = "ReportWindow_VillagerInfo";
				if (term == null) continue;
				var t = toggle;
				string name = term;
				reader.Use(toggle, ControlNodes.Tab(toggle, () => t.isOn, () => FarthestSight.Game.GameText.Get(name)));
			}
		}

		private static string Line(List<TMP_Text> heads, List<TMP_Text> cells) {
			var parts = new List<string> { UiText.Of(cells[0]) };
			for (int i = 1; i < cells.Count && i < heads.Count; i++) {
				string value = UiText.Of(cells[i]);
				if (string.IsNullOrWhiteSpace(value) || value.Trim() == "0") continue;
				string name = UiText.Of(heads[i]);
				parts.Add(string.IsNullOrWhiteSpace(name) ? value : name.Trim().TrimEnd(':') + ": " + value.Trim());
			}
			return Spoken.Join(parts);
		}

		// The texts directly under a row, in order.
		private static List<TMP_Text> Cells(Transform row) {
			var cells = new List<TMP_Text>();
			for (int i = 0; i < row.childCount; i++) {
				var text = row.GetChild(i).GetComponent<TMP_Text>();
				if (text != null) cells.Add(text);
			}
			return cells;
		}
	}
}
