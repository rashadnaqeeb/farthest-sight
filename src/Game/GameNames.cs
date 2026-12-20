using System.Collections.Generic;
using UnityEngine;

namespace FarthestSight.Game {
	/// <summary>
	/// The names the game shows for things on the map. Its windows and widgets take a name from
	/// the object's <see cref="WidgetBlackboard"/>, which holds either the text itself or, when
	/// <see cref="WidgetBlackboard.nameNeedsTranslation"/> is set, a term to translate
	/// (<c>UIHarvestableResourceWindow</c> does exactly this).
	/// </summary>
	public static class GameNames {
		/// <summary>The name the game shows for an object, or null when it has none.</summary>
		public static string Of(Component thing) {
			if (thing == null) return null;
			return Of(thing.GetComponent<WidgetBlackboard>());
		}

		public static string Of(WidgetBlackboard board) {
			if (board == null || string.IsNullOrEmpty(board.displayName)) return null;
			if (!board.nameNeedsTranslation) return Clean(board.displayName);
			ThisFrame();
			if (_translated.TryGetValue(board.displayName, out string name)) return name;
			name = TextUtil.StripRichText(GameText.Get(board.displayName) ?? board.displayName);
			_translated[board.displayName] = name;
			return name;
		}

		/// <summary>A name of the game's with its markup taken out, as it is spoken. Null or empty
		/// stays so.</summary>
		public static string Clean(string raw) {
			if (string.IsNullOrEmpty(raw)) return raw;
			ThisFrame();
			if (_plain.TryGetValue(raw, out string name)) return name;
			name = TextUtil.StripRichText(raw);
			_plain[raw] = name;
			return name;
		}

		// A scan names thousands of things of a few dozen kinds, and translating and cleaning a
		// name is the slow part: each name is worked out once a frame. Nothing is kept past the
		// frame, so a change of language or of a name is read the next time.
		private static void ThisFrame() {
			int frame = Time.frameCount;
			if (frame == _frame) return;
			_frame = frame;
			_translated.Clear();
			_plain.Clear();
		}

		private static readonly Dictionary<string, string> _translated = new Dictionary<string, string>();
		private static readonly Dictionary<string, string> _plain = new Dictionary<string, string>();
		private static int _frame = -1;

		/// <summary>A thing on the map: its widget's name, else the title its window shows, from its
		/// own English name with the spaces taken out (an explore flag).</summary>
		public static string OfThing(Resource thing) {
			if (thing == null) return null;
			string name = Of(thing.widgetBlackboard);
			if (name != null || string.IsNullOrEmpty(thing.displayName)) return name;
			return GameText.Get("ResourceInfo_Title_" + thing.displayName.Replace(" ", ""));
		}

		/// <summary>A tree species by its prefab, as the game's window names a tree once it is cut:
		/// the term is the prefab's English name with the spaces taken out (<c>TreeResource</c>).</summary>
		public static string OfTree(TreeResource tree) {
			if (tree == null || string.IsNullOrEmpty(tree.displayName)) return null;
			return GameText.Get("ResourceInfo_Title_" + tree.displayName.Replace(" ", "")) ?? tree.displayName;
		}
	}
}
