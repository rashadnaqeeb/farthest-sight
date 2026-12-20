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

		/// <summary>The game's short name for a thing it describes with this text, when it has one:
		/// a description kept under a term like <c>X_Desc</c> whose thing is named by <c>X</c>
		/// ("Set the maximum herd size..." is "Herd Size"). Null when there is none.</summary>
		public static string ShortFor(string description) {
			if (string.IsNullOrWhiteSpace(description)) return null;
			var terms = DescriptionTerms();
			if (!terms.TryGetValue(description.Trim(), out var term)) return null;
			int cut = term.LastIndexOf('_');
			string name = cut > 0 ? Get(term.Substring(0, cut)) : null;
			// A name, not another sentence.
			if (name == null || name.Length >= description.Length || name.Length > 40 || name.TrimEnd().EndsWith(".")) return null;
			return name.Trim();
		}

		// The ends of the terms the game keeps descriptions under. Only these: a term like
		// "Month_04" would otherwise give "April" the short name "Month".
		private static readonly string[] DescriptionEnds = { "_desc", "_description", "_tooltip", "_tt" };

		private static bool IsDescriptionTerm(string term) {
			foreach (var end in DescriptionEnds)
				if (term.EndsWith(end, System.StringComparison.OrdinalIgnoreCase)) return true;
			return false;
		}

		// Every description of the game's language, to the term it is kept under. Made once per
		// language: the game's texts do not change while it runs.
		private static System.Collections.Generic.Dictionary<string, string> _byText;
		private static string _byTextLanguage;

		private static System.Collections.Generic.Dictionary<string, string> DescriptionTerms() {
			string language = I2.Loc.LocalizationManager.CurrentLanguage;
			if (_byText != null && _byTextLanguage == language) return _byText;
			var map = new System.Collections.Generic.Dictionary<string, string>();
			foreach (var source in I2.Loc.LocalizationManager.Sources)
				foreach (var data in source.mTerms) {
					string term = data.Term;
					if (term == null || term.LastIndexOf('_') <= 0 || !IsDescriptionTerm(term)) continue;
					string text = Get(term);
					if (string.IsNullOrWhiteSpace(text)) continue;
					text = text.Trim();
					if (!map.ContainsKey(text)) map[text] = term;
				}
			_byText = map;
			_byTextLanguage = language;
			return map;
		}

		/// <summary>The game's language as a code (en, de, zh-CN...).</summary>
		public static string LanguageCode => I2.Loc.LocalizationManager.CurrentLanguageCode;
	}
}
