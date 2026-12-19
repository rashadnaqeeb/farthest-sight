using FarthestSight.Game;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The numbers behind the game's overlays, for one cell: fertility, groundwater (the game's
	/// water overlay) and desirability, each as the game shows it in percent, and the height of
	/// the ground above the map's water level. On the number row while the map has the keyboard.
	/// Under fog each says only that the cell is unexplored, as the overlays show nothing there.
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

		/// <summary>The desirability of a cell for a house, in percent, negative where something
		/// nearby lowers it: the game's desirability display (<c>UISubWidgetDesirabilityDisplay</c>).</summary>
		public static int Desirability(Cell cell) {
			var happiness = Game?.happinessManager;
			return happiness == null ? 0 : Percent(happiness.GetStrategicPlanningBonusAtLocation(cell.Center));
		}

		/// <summary>Whole metres above the map's water level; negative under water.</summary>
		public static int Height(Cell cell) => Mathf.RoundToInt(cell.Height);

		public static string FertilityText(Cell cell) => Named(cell, "map.label.fertility", c => Fertility(c));
		public static string GroundwaterText(Cell cell) => Named(cell, "map.label.groundwater", c => Groundwater(c));
		public static string DesirabilityText(Cell cell) => Named(cell, "map.label.desirability", c => Desirability(c));

		public static string HeightText(Cell cell) {
			if (cell == null) return null;
			if (!cell.Explored) return Loc.T("map.cell.unexplored");
			int metres = Height(cell);
			return Localization.Plurals.Text("map.value.height", System.Math.Abs(metres), new { count = MapGrid.Signed(metres) });
		}

		private static string Named(Cell cell, string labelKey, System.Func<Cell, int> value) {
			if (cell == null) return null;
			if (!cell.Explored) return Loc.T("map.cell.unexplored");
			return Loc.T("map.value.percent", new { name = Loc.T(labelKey), value = MapGrid.Signed(value(cell)) });
		}

		private static Vector2 Middle(Cell cell) => new Vector2(cell.Center.x, cell.Center.z);

		private static int Percent(float fraction) => Mathf.RoundToInt(fraction * 100f);
	}
}
