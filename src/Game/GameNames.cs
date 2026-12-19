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
			string name = board.nameNeedsTranslation ? GameText.Get(board.displayName) ?? board.displayName : board.displayName;
			return TextUtil.StripRichText(name);
		}

		/// <summary>A tree species by its prefab, as the game's window names a tree once it is cut:
		/// the term is the prefab's English name with the spaces taken out (<c>TreeResource</c>).</summary>
		public static string OfTree(TreeResource tree) {
			if (tree == null || string.IsNullOrEmpty(tree.displayName)) return null;
			return GameText.Get("ResourceInfo_Title_" + tree.displayName.Replace(" ", "")) ?? tree.displayName;
		}
	}
}
