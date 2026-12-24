using System.Collections.Generic;
using FarthestSight.UI.Controls;

namespace FarthestSight.Game {
	/// <summary>
	/// What things cost, against what the settlement has, by the Against the Storm mod's rule: a good
	/// there is enough of is only its amount ("10 Logs"), one there is too little of says so ("10 Logs,
	/// not enough"). The game writes those in red. Having too little seldom stops the player: a
	/// building can be placed, and waits for its goods.
	/// </summary>
	internal static class Costs {
		/// <summary>"10 Logs", and that it is not enough where it is.</summary>
		public static string Material(Item item, int count) {
			string amount = Amount(count, item.descriptionSingularLocTag, item.descriptionLocTag);
			return IsShort(item, count) ? Short(amount) : amount;
		}

		public static string Amount(int count, string singular, string plural) =>
			Loc.T("settlement.build.amount", new { count, item = GameText.Get(count == 1 ? singular : plural) ?? GameText.Get(plural) });

		/// <summary>Whether the settlement has too little of a good, by the count the game's red goes
		/// by (<c>UIConstructionItemCountEntry</c>). Work is no good.</summary>
		public static bool IsShort(Item item, float count) {
			if (item == null || item is ItemWorkUnit || item.name == "ItemWork") return false;
			var info = FfState.Manager?.resourceManager?.GetItemInfo(item);
			return info != null && info.unusedCount < count;
		}

		public static string Short(string good) => Loc.T("settlement.cost.short", new { good });

		/// <summary>"Not enough: 8 Logs", of a building's materials, or null when there is enough.</summary>
		public static string Missing(BuildingData building) {
			if (building == null) return null;
			var goods = new List<string>();
			foreach (var pair in building.GetRequiredMaterialsDict())
				if (IsShort(pair.Key, pair.Value)) goods.Add(Amount(pair.Value, pair.Key.descriptionSingularLocTag, pair.Key.descriptionLocTag));
			return goods.Count == 0 ? null : Loc.T("settlement.cost.missing", new { goods = Spoken.Join(goods) });
		}
	}
}
