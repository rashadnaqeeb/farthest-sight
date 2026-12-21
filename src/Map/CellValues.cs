using FarthestSight.Game;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The numbers behind the game's overlays, for one cell: fertility, groundwater (the game's
	/// water overlay) and desirability, each as the game shows it in percent, and the height of
	/// the ground above the map's water level. Spoken as overlays (<see cref="Overlays"/>). For
	/// explored cells only: the game's overlays show nothing under fog.
	/// </summary>
	public static class CellValues {
		private static GameManager Game => FfState.Manager;

		/// <summary>The fertility of a cell's soil, 0 to 100, as the game's fertility overlay and
		/// a field's placement read it (<c>AgricultureManager.GetFertilityPercent</c>).</summary>
		public static int Fertility(Cell cell) {
			var farming = Game?.agricultureManager;
			return farming == null ? 0 : Percent(farming.GetFertilityPercent(farming.GetResourceIndex(Middle(cell))));
		}

		/// <summary>The groundwater under a cell, 0 to 100: the game's water overlay.</summary>
		public static int Groundwater(Cell cell) {
			var farming = Game?.agricultureManager;
			return farming == null ? 0 : Percent(farming.GetWaterPercent(farming.GetResourceIndex(Middle(cell))));
		}

		/// <summary>How well fruit trees grow on a cell, 0 to 100: the game's fruit tree overlay, from
		/// the soil, less for clay and sand and for groundwater.</summary>
		public static int FruitTrees(Cell cell) {
			var farming = Game?.agricultureManager;
			return farming == null ? 0 : Percent(farming.GetFruitTreeFertilityPercent(farming.GetResourceIndex(Middle(cell))));
		}

		/// <summary>The fodder growing on a cell for chickens, cows and horses, 0 to 100: the game's
		/// grazing overlay.</summary>
		public static int Grazing(Cell cell) {
			var farming = Game?.agricultureManager;
			return farming == null ? 0 : Percent(farming.GetResourcePercent(farming.GetResourceIndex(Middle(cell)), farming.cachedFodderData));
		}

		/// <summary>The same for goats, which eat other plants: the game's goat grazing overlay.</summary>
		public static int GoatGrazing(Cell cell) {
			var farming = Game?.agricultureManager;
			return farming == null ? 0 : Percent(farming.GetResourcePercent(farming.GetResourceIndex(Middle(cell)), farming.goatCachedFodderData));
		}

		/// <summary>The desirability of a cell for a house, in percent, negative where something
		/// nearby lowers it: the game's desirability display (<c>UISubWidgetDesirabilityDisplay</c>).</summary>
		public static int Desirability(Cell cell) {
			var happiness = Game?.happinessManager;
			return happiness == null ? 0 : Percent(happiness.GetStrategicPlanningBonusAtLocation(cell.Center));
		}

		/// <summary>Whole metres above the map's water level; negative under water.</summary>
		public static int Height(Cell cell) => Mathf.RoundToInt(cell.Height);

		/// <summary>"12 metres" for one cell; for more, their average and standard
		/// deviation, "12 metres, ±5", worked out as the game does to
		/// tell whether ground is flat enough for a building (<c>CalculateFlatness</c>). Not the
		/// game's own call, which would count the cells under fog.</summary>
		public static string HeightText(System.Collections.Generic.List<Cell> cells) {
			double sum = 0;
			foreach (var cell in cells) sum += cell.Height;
			double average = sum / cells.Count;
			int metres = Mathf.RoundToInt((float)average);
			string height = Localization.Plurals.Text("map.value.height", System.Math.Abs(metres), new { count = MapGrid.Signed(metres) });
			if (cells.Count == 1) return height;
			double squares = 0;
			foreach (var cell in cells) squares += (cell.Height - average) * (cell.Height - average);
			double varies = System.Math.Sqrt(squares / (cells.Count - 1));
			string amount = varies.ToString("0.#");
			// Level ground says no variation, as the owner chose.
			return amount == 0.ToString("0.#") ? height : Loc.T("map.value.varies", new { height, amount });
		}

		private static Vector2 Middle(Cell cell) => new Vector2(cell.Center.x, cell.Center.z);

		private static int Percent(float fraction) => Mathf.RoundToInt(fraction * 100f);
	}
}
