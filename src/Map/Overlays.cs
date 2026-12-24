using System;
using System.Collections.Generic;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The map's overlays: the game's six (fertility, groundwater, desirability, fruit trees, grazing,
	/// goat grazing) and height (<see cref="CellValues"/>), each switched on and off by its own key. One that is on leads every cell the cursor reads
	/// until it is switched off. The game draws one of its overlays at a time; here any of them can
	/// be on together, as they are only words. All are off when a settlement opens.
	///
	/// With the big cursor an overlay says its value over the explored cells of the square: the
	/// average, as the game gives a crop field's fertility, and for height also how much it varies.
	/// </summary>
	internal static class Overlays {
		private sealed class Overlay {
			internal Func<string> Name;
			internal Func<List<Cell>, string> Value;     // over some cells, or the one; null for nothing to say
			internal Func<string, string> Named;         // a value as a cell says it
			internal bool On;
		}

		internal static readonly int Fertility = 0, Groundwater = 1, Desirability = 2, Height = 3, FruitTrees = 4, Grazing = 5, GoatGrazing = 6;

		private static readonly Overlay[] All = {
			Share("map.label.fertility", CellValues.Fertility),
			Share("map.label.groundwater", CellValues.Groundwater),
			Share("map.label.desirability", CellValues.Desirability),
			// Metres need no name.
			new Overlay { Name = () => Loc.T("map.bind.cell.height"), Value = CellValues.HeightText, Named = value => value },
			Share("map.label.fruit_trees", CellValues.FruitTrees),
			Share("map.label.grazing", CellValues.Grazing),
			Share("map.label.goat_grazing", CellValues.GoatGrazing),
		};

		private static Overlay Share(string label, Func<Cell, int> percent) => new Overlay {
			Name = () => Loc.T(label),
			Value = cells => {
				float sum = 0;
				foreach (var cell in cells) sum += percent(cell);
				int average = Mathf.RoundToInt(sum / cells.Count);
				// 0% goes unsaid, as the owner chose; cells at 0 still count in an average.
				return average == 0 ? null : Loc.T("map.value.percent", new { value = MapGrid.Signed(average) });
			},
			Named = value => Loc.T("map.value.named", new { name = Loc.T(label), value }),
		};

		/// <summary>Switch one on or off and say so; switched on, with its value at the cursor.</summary>
		internal static void Toggle(int which) {
			if (!SettlementMap.Loaded) return;
			var overlay = All[which];
			overlay.On = !overlay.On;
			if (overlay.On) Audio.InterfaceSounds.SwitchOn();
			else Audio.InterfaceSounds.SwitchOff();
			string value = null;
			if (overlay.On) {
				var cells = Explored(SettlementMap.Cursor.Position, SettlementMap.Cursor.Radius);
				value = cells.Count > 0 ? overlay.Value(cells) : Loc.T("map.cell.unexplored");
			}
			SettlementMap.Speak(Spoken.Join(overlay.Name(), Loc.T(overlay.On ? "common.value.on" : "common.value.off"), value));
		}

		/// <summary>The overlays that are on, for the big cursor's square. Null for none.</summary>
		internal static string Square(Vector2Int middle, int radius) {
			return Array.Exists(All, o => o.On) ? Of(Explored(middle, radius)) : null;
		}

		private static string Of(List<Cell> cells) {
			if (cells.Count == 0) return null;
			var parts = new List<string>();
			foreach (var overlay in All) {
				string value = overlay.On ? overlay.Value(cells) : null;
				if (value != null) parts.Add(overlay.Named(value));
			}
			return parts.Count == 0 ? null : Spoken.Join(parts);
		}

		private static List<Cell> Explored(Vector2Int middle, int radius) {
			var cells = new List<Cell>();
			var scope = CellScope.Around(middle, radius);
			for (int dx = -radius; dx <= radius; dx++)
				for (int dy = -radius; dy <= radius; dy++) {
					var cell = Cell.At(middle + new Vector2Int(dx, dy), scope);
					if (cell != null && cell.Explored) cells.Add(cell);
				}
			return cells;
		}

		// On the cell, behind why a building cannot be placed there and before what is there. Under
		// fog the readout says so by itself. Changing from cell to cell, it is no stop for a skip.
		internal static void RegisterPiece() =>
			CellReadout.Add("overlays", CellReadout.Order.Prefix + 20, cell => Of(new List<Cell> { cell }), transient: true);

		internal static void Clear() {
			foreach (var overlay in All) overlay.On = false;
		}
	}
}
