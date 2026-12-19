namespace FarthestSight.Game {
	/// <summary>The names the game shows for items (logs, bread, tools).</summary>
	public static class ItemNames {
		/// <summary>An item's name, as the resources window shows it.</summary>
		public static string Of(Item item) {
			if (item == null) return null;
			string name = GameText.Get(item.descriptionLocTag);
			return string.IsNullOrEmpty(name) ? item.name : TextUtil.StripRichText(name);
		}
	}
}
