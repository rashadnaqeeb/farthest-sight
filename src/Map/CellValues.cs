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

		/// <summary>The desirability of a cell for a house, in percent, negative where something
		/// nearby lowers it: the game's desirability display (<c>UISubWidgetDesirabilityDisplay</c>).</summary>
		public static int Desirability(Cell cell) {
			var happiness = Game?.happinessManager;
			return happiness == null ? 0 : Percent(happiness.GetStrategicPlanningBonusAtLocation(cell.Center));
		}

		/// <summary>Whole metres above the map's water level; negative under water.</summary>
		public static int Height(Cell cell) => Mathf.RoundToInt(cell.Height);

		/// <summary>"3 to 12 metres", the lowest and highest of some cells, or "12 metres" for one height.</summary>
		public static string HeightText(System.Collections.Generic.List<Cell> cells) {
			int min = int.MaxValue, max = int.MinValue;
			foreach (var cell in cells) {
				int metres = Height(cell);
				min = Mathf.Min(min, metres);
				max = Mathf.Max(max, metres);
			}
			string count = min == max ? MapGrid.Signed(max) : Loc.T("map.place.range", new { min = MapGrid.Signed(min), max = MapGrid.Signed(max) });
			return Localization.Plurals.Text("map.value.height", System.Math.Abs(max), new { count });
		}

		private static Vector2 Middle(Cell cell) => new Vector2(cell.Center.x, cell.Center.z);

		private static int Percent(float fraction) => Mathf.RoundToInt(fraction * 100f);
	}
}
