namespace FarthestSight.UI.Tooltips {
	/// <summary>Small tests on the game's texts that every reader needs.</summary>
	public static class GameData {
		/// <summary>True for a text that is nothing to say: empty, I2's missing-term marker, or a
		/// bare term key the game has no text for ("UI_Button_Ok").</summary>
		public static bool IsMissing(string text) {
			if (string.IsNullOrWhiteSpace(text)) return true;
			text = text.Trim();
			if (text[0] == '>' && text[text.Length - 1] == '<') return true;
			if (text.IndexOf(' ') >= 0 || text.IndexOf('_') < 0) return false;
			foreach (char c in text)
				if (!char.IsLetterOrDigit(c) && c != '_' && c != '/') return false;
			return true;
		}

		/// <summary>The same after rich text is taken out: a text that is only markup is blank too.</summary>
		public static bool IsBlank(string text) => IsMissing(TextUtil.StripRichText(text));
	}
}
