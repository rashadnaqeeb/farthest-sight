namespace FarthestSight.Game {
	/// <summary>
	/// The game's own texts, through I2 Localization, which the game's
	/// <c>LocalizationManager.Localize</c> wraps. Use these for any word the game already has.
	/// </summary>
	public static class GameText {
		/// <summary>The game's text for a term, in the game's language. Null when the term is unknown.</summary>
		public static string Get(string term) {
			if (string.IsNullOrEmpty(term)) return null;
			string text = I2.Loc.LocalizationManager.GetTranslation(term);
			return string.IsNullOrEmpty(text) ? null : text;
		}

		/// <summary>The game's language as a code (en, de, zh-CN...).</summary>
		public static string LanguageCode => I2.Loc.LocalizationManager.CurrentLanguageCode;
	}
}
