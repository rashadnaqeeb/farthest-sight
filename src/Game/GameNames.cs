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

		/// <summary>A thing on the map: its widget's name, else its widget's tooltip title (a
		/// deceased villager), else the title its window shows, from its own English name with the
		/// spaces taken out (an explore flag).</summary>
		public static string OfThing(Resource thing) {
			if (thing == null) return null;
			var board = thing.widgetBlackboard;
			string name = Of(board);
			if (name == null && board is ResourceWidgetBlackboard resource && !string.IsNullOrEmpty(resource.tooltipLocTag))
				name = TextUtil.StripRichText(GameText.Get(resource.tooltipLocTag));
			if (name != null || string.IsNullOrEmpty(thing.displayName)) return name;
			return GameText.Get("ResourceInfo_Title_" + thing.displayName.Replace(" ", ""));
		}

		/// <summary>What is left of a destroyed building, as its window's title says it: "Smithy
		/// (Destroyed)".</summary>
		public static string OfRuins(BuildingRuins ruins) =>
			(TextUtil.StripRichText(ruins.buildingDisplayName) + " (" + GameText.Get("RuinsPanel_Destroyed") + ")").Trim();

		/// <summary>What a thing on the map has left, as its widget counts it with the game's
		/// detailed widgets on: "40", the game's "Unlimited" for a
		/// deep deposit, the game's "Empty" for nothing (a plant picked or out of season, a den
		/// whose animals are gone; what runs out for good the game removes). Read live. Null when
		/// the thing keeps no count: salvage and excavation sites only say that something is there, and
		/// a fish school's number is its bonus to the yield, the same for every school, which its
		/// panel says.</summary>
		public static string Amount(Component thing) {
			if (thing == null) return null;
			var board = thing.GetComponent<ResourceWidgetBlackboard>();
			if (board == null) return null;
			if (board.countIsPercentage) return null;
			int count = board.resourceCount;
			// UIResourceWidget's own forms.
			if (board.hasInfiniteResources) return GameText.Get("SettingsMenu_Unlimited") ?? MiscUtilities.infString;
			if (count == 0 && board.hasResourcesAvailable) return null;
			if (count == 0) return GameText.Get("CropFieldWindow_Status_Empty") ?? "0";
			return count.ToString("N0");
		}

		/// <summary>Whether a thing that counts what it has has nothing now.</summary>
		public static bool IsEmpty(Component thing) {
			var board = thing != null ? thing.GetComponent<ResourceWidgetBlackboard>() : null;
			return board != null && !board.countIsPercentage && !board.hasInfiniteResources
				&& board.resourceCount == 0 && !board.hasResourcesAvailable;
		}

		// A number, said as the widget writes it, "x40": bare, it would sound like one of the cell's
		// coordinates. Not a word.
		private static bool IsCount(string amount) => char.IsDigit(amount[0]) && char.IsDigit(amount[amount.Length - 1]);

		/// <summary>A name with what the thing has left after it ("Rock x40", "Wolf Den,
		/// Empty"), or the name alone.</summary>
		public static string WithAmount(string name, Component thing) {
			if (string.IsNullOrEmpty(name)) return name;
			string amount = Amount(thing);
			if (string.IsNullOrEmpty(amount)) return name;
			return IsCount(amount) ? Loc.T("map.amount.count", new { name, amount }) : Loc.T("map.amount", new { name, amount });
		}

		/// <summary>A villager by name, with what they are doing now as their window says it
		/// ("Chopping Trees").</summary>
		public static string OfVillager(Villager villager) {
			if (villager == null || string.IsNullOrEmpty(villager.villagerName)) return null;
			string task = TextUtil.StripRichText(villager.GetStateString());
			return string.IsNullOrEmpty(task) ? villager.villagerName : Loc.T("map.villager", new { name = villager.villagerName, task });
		}

		/// <summary>An ore by its kind, as the game names the item.</summary>
		public static string OfOre(MineralSite.MineralType type) {
			switch (type) {
				case MineralSite.MineralType.Iron: return GameText.Get("ItemDescriptionSingular_IronOre");
				case MineralSite.MineralType.Gold: return GameText.Get("ItemDescriptionSingular_GoldOre");
				case MineralSite.MineralType.Coal: return GameText.Get("ItemDescriptionSingular_Coal");
				default: return null;
			}
		}

		/// <summary>An ore deposit as the cell and the scanner say it: the deposit's own name with
		/// what it has left ("Iron Ore x11,712", "Deep Iron Deposit, Unlimited"), or the ore alone
		/// when the game has no deposit object for the site.</summary>
		public static string OfDeposit(MineralDeposit deposit, MineralSite.MineralType type) {
			if (deposit == null) return OfOre(type);
			return WithAmount(Of(deposit) ?? OfOre(type), deposit);
		}

		/// <summary>A tree species by its prefab, as the game's window names a tree once it is cut:
		/// the term is the prefab's English name with the spaces taken out (<c>TreeResource</c>).</summary>
		public static string OfTree(TreeResource tree) {
			if (tree == null || string.IsNullOrEmpty(tree.displayName)) return null;
			return GameText.Get("ResourceInfo_Title_" + tree.displayName.Replace(" ", "")) ?? tree.displayName;
		}
	}
}
