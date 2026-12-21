namespace FarthestSight.Game {
	/// <summary>The names the game shows for items (logs, bread, tools).</summary>
	public static class ItemNames {
		/// <summary>An item's name, as the resources window shows it.</summary>
		public static string Of(Item item) {
			if (item == null) return null;
			// The Tome of Knowledge's name there is a whole sentence; its other name is the title alone.
			string name = GameText.Get(item.descriptionLocTag == "ItemDescription_KnowledgeTome" ? "ResourceInfo_Title_KnowledgeTome" : item.descriptionLocTag);
			return string.IsNullOrEmpty(name) ? item.name : TextUtil.StripRichText(name);
		}
	}
}
