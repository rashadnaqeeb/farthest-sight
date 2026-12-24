using System.Collections.Generic;
using FarthestSight.Input;

namespace FarthestSight.Game {
	/// <summary>
	/// The game's tutorials and window hints, fitted to the mod. The game's text is kept as it is
	/// except where it tells the player to do something the mod does another way: there a line is
	/// replaced, or a sentence is added to a line. Everything else stays the game's.
	///
	/// A text is known by what it says, in the game's language, so it is fitted wherever it is read
	/// (<see cref="UI.Controls.UiText.Of"/>, and the rows of a tooltip). Lines are the game's own, split at its line breaks,
	/// which are the same in every language for the terms below.
	///
	/// The keys in our sentences are asked for as they are read, so a changed binding is right by
	/// itself. A change to what a key does is not: check these strings (settlement.tutorial.*) then.
	/// </summary>
	internal static class AdaptedText {
		private struct Change {
			public int Line;       // the game's line, from 0
			public string Key;     // our string
			public bool Add;       // added after the line, not in its place
			public bool Rest;      // and every line after it goes
		}

		private static Change Replace(int line, string key, bool rest = false) => new Change { Line = line, Key = key, Rest = rest };
		private static Change Add(int line, string key) => new Change { Line = line, Key = key, Add = true };

		private static readonly Dictionary<string, Change[]> Changes = new Dictionary<string, Change[]> {
			// "click and drag... Hold SHIFT to deselect"
			{ "TutorialScreen_HarvestResources_02", new[] { Replace(0, "settlement.tutorial.harvest") } },
			// "drag selecting villagers by holding and then releasing Left-click"
			{ "TutorialScreen_Combat_01", new[] { Replace(0, "settlement.tutorial.combat") } },
			// "Left-Click the Work Area button and then move the cursor... The tooltip will give you insight"
			{ "TutorialScreen_WorkAreas_01", new[] { Replace(1, "settlement.tutorial.work_area") } },
			// "if the number of builders is red"
			{ "TutorialScreen_BuilderShortage_02", new[] { Add(0, "settlement.tutorial.open.professions"), Replace(1, "settlement.tutorial.builders") } },
			{ "TutorialScreen_LaborShortage_02", new[] { Add(0, "settlement.tutorial.open.professions"), Replace(1, "settlement.tutorial.laborers") } },
			// green, red and yellow chevrons
			{ "TutorialScreen_Desirability_02", new[] { Replace(0, "settlement.tutorial.desirability") } },
			// Windows whose key is the mod's.
			{ "TutorialScreen_Knowledge_01", new[] { Add(0, "settlement.tutorial.open.knowledge") } },
			{ "TutorialScreen_Policies_01", new[] { Add(0, "settlement.tutorial.open.policies") } },
			// The professions window's hints: the number that turns red, and the click modifiers.
			{ "ProfessionsWindow_HelpMessage_Laborer", new[] { Replace(2, "settlement.tutorial.hint.laborers") } },
			{ "ProfessionsWindow_HelpMessage_WorkerAssignment", new[] { Replace(2, "settlement.tutorial.hint.steps", rest: true) } },
			// "Mouse over a crop to see detailed information"
			{ "CropFieldWindow_HelpMessage_CropSelection", new[] { Replace(0, "settlement.tutorial.hint.crop") } },
			// "Click any of the three crop rotation bars", "Click to..."
			{ "CropFieldWindow_HelpMessage_CropRotation", new[] { Replace(0, "settlement.tutorial.hint.rotation") } },
			{ "CropFieldWindow_HelpMessage_ClearCrop", new[] { Replace(0, "settlement.tutorial.hint.clear") } },
			{ "CropFieldWindow_HelpMessage_ExpandField", new[] { Replace(0, "settlement.tutorial.hint.expand") } },
			{ "UITradingPostWindow_HelpMessage_StartTrading", new[] { Replace(0, "settlement.tutorial.hint.trade") } },
			{ "UITradingPostWindow_HelpMessage_MaintainCount", new[] { Replace(0, "settlement.tutorial.hint.keep") } },
			{ "UITradingPostWindow_HelpMessage_RequestItem", new[] { Replace(0, "settlement.tutorial.hint.request") } },
			// "Select a resource to set... storage limits", where Enter allows or forbids the resource.
			{ "ResourcesWindow_StorageLimitHint", new[] { Replace(2, "settlement.tutorial.hint.limits") } },
			{ "ResourcesWindow_SelectLimitTooltip", new[] { Replace(0, "settlement.tutorial.hint.limit") } },
		};

		// The texts of the terms above in the game's language, to the term. Made once per language:
		// the game's texts do not change while it runs.
		private static Dictionary<string, string> _terms;
		private static string _language;
		private static int _shortest;

		private static Dictionary<string, string> Terms() {
			string language = I2.Loc.LocalizationManager.CurrentLanguage;
			if (_terms != null && _language == language) return _terms;
			var map = new Dictionary<string, string>();
			_shortest = int.MaxValue;
			foreach (var term in Changes.Keys) {
				string text = GameText.Get(term)?.Trim();
				if (string.IsNullOrEmpty(text)) continue;
				map[text] = term;
				if (text.Length < _shortest) _shortest = text.Length;
			}
			_terms = map;
			_language = language;
			return map;
		}

		/// <summary>A text the game shows, fitted to the mod when it is one of the above; any other
		/// text as it is. <paramref name="shown"/> is trimmed.</summary>
		internal static string Of(string shown) {
			if (string.IsNullOrEmpty(shown)) return shown;
			// An endless deposit's amount is a sign alone ("Stone: \u221e"), which is not spoken.
			if (shown.Contains(MiscUtilities.infString)) return shown.Replace(MiscUtilities.infString, GameText.Get("SettingsMenu_Unlimited"));
			var terms = Terms();
			if (shown.Length < _shortest || !terms.TryGetValue(shown, out var term)) return shown;
			var lines = new List<string>(shown.Split('\n'));
			foreach (var change in Changes[term]) {
				if (change.Line >= lines.Count) continue; // not the text we know: leave it the game's
				string ours = Sentence(change.Key);
				if (change.Add) lines[change.Line] = lines[change.Line].TrimEnd() + Gap(lines[change.Line]) + ours;
				else lines[change.Line] = ours;
				if (change.Rest) lines.RemoveRange(change.Line + 1, lines.Count - change.Line - 1);
			}
			return string.Join("\n", lines.ToArray());
		}

		// Chinese and Japanese put no space between sentences.
		private static string Gap(string line) => line.TrimEnd().EndsWith("\u3002") ? "" : " ";

		// Our sentence, with the keys as they are bound now.
		private static string Sentence(string key) {
			switch (key) {
				case "settlement.tutorial.harvest":
					return Loc.T("settlement.tutorial.harvest", new {
						place = ModInput.KeyOf(Map.Placement.Actions.Place), remove = ModInput.KeyOf(Map.BoxMode.Remove),
						finish = ModInput.KeyOf(Map.Placement.Actions.Finish), filters = ModInput.KeyOf(Map.BoxMode.Filters),
						remove_box = ModInput.KeyOf(Map.BoxMode.RemoveBox),
					});
				case "settlement.tutorial.combat":
					return Loc.T("settlement.tutorial.combat", new {
						select = ModInput.KeyOf("combat.select.box"), order = ModInput.KeyOf("combat.act"), attack_move = ModInput.KeyOf("combat.attackMove"),
					});
				case "settlement.tutorial.work_area":
					return Loc.T("settlement.tutorial.work_area", new { place = ModInput.KeyOf(Map.Placement.Actions.Place), back = ModInput.KeyOf("ui.back") });
				case "settlement.tutorial.builders": return Loc.T("settlement.tutorial.builders");
				case "settlement.tutorial.laborers": return Loc.T("settlement.tutorial.laborers");
				case "settlement.tutorial.desirability": return Loc.T("settlement.tutorial.desirability");
				case "settlement.tutorial.open.professions": return Loc.T("settlement.tutorial.open.professions", new { key = ModInput.KeyOf("window.professions") });
				case "settlement.tutorial.open.policies": return Loc.T("settlement.tutorial.open.policies", new { key = ModInput.KeyOf("window.policies") });
				case "settlement.tutorial.open.knowledge": return Loc.T("settlement.tutorial.open.knowledge", new { key = ModInput.KeyOf("window.knowledge") });
				case "settlement.tutorial.hint.laborers": return Loc.T("settlement.tutorial.hint.laborers");
				case "settlement.tutorial.hint.steps":
					return Loc.T("settlement.tutorial.hint.steps", new { less = ModInput.KeyOf("ui.left"), more = ModInput.KeyOf("ui.right") });
				case "settlement.tutorial.hint.crop": return Loc.T("settlement.tutorial.hint.crop", new { key = ModInput.KeyOf("ui.details") });
				case "settlement.tutorial.hint.limits": return Loc.T("settlement.tutorial.hint.limits", new { key = ModInput.KeyOf("ui.details") });
				case "settlement.tutorial.hint.limit": return Loc.T("settlement.tutorial.hint.limit", new { key = ModInput.KeyOf("ui.details") });
				case "settlement.tutorial.hint.rotation": return Loc.T("settlement.tutorial.hint.rotation", new { key = ModInput.KeyOf("ui.activate") });
				case "settlement.tutorial.hint.clear": return Loc.T("settlement.tutorial.hint.clear", new { name = GameText.Get("CropInfoWindow_Button_ClearCrop"), key = ModInput.KeyOf("ui.activate") });
				case "settlement.tutorial.hint.expand": return Loc.T("settlement.tutorial.hint.expand", new { name = GameText.Get("CropInfoWindow_Button_ExpandCrop") });
				case "settlement.tutorial.hint.trade": return Loc.T("settlement.tutorial.hint.trade", new { key = ModInput.KeyOf("ui.activate") });
				case "settlement.tutorial.hint.keep": return Loc.T("settlement.tutorial.hint.keep", new { name = Panels.TradeScreen.KeepInStock() });
				case "settlement.tutorial.hint.request":
					return Loc.T("settlement.tutorial.hint.request", new { name = GameText.Get("UITradingPostWindow_ModalRequest_Title") });
				default: return null;
			}
		}

		/// <summary>A task of the guided start as the game words it, with the mod's keys where the
		/// mod has its own for the window (the game puts its hotkey in brackets), and without the
		/// click for a technology.</summary>
		internal static string Task(UIBlurbObjectives panel, UIBlurbObjectives.BlurbSubObjective task) {
			switch (task.subObjectiveTag) {
				case "Objectives_SubTask_WindowResources": return Keyed(task.subObjectiveTag, "window.items");
				case "Objectives_SubTask_WindowPopulation": return Keyed(task.subObjectiveTag, "window.professions");
				case "Objectives_SubTask_WindowTechTree": return Keyed(task.subObjectiveTag, "window.knowledge");
				case "Objectives_SubTask_WindowTechTree_Point":
					return Loc.T("settlement.tutorial.discover", new { key = ModInput.KeyOf("ui.activate") });
				default: return panel.LocalizeSubObjective(task);
			}
		}

		private static string Keyed(string term, string action) => GameText.Get(term)?.Replace("{0}", ModInput.KeyOf(action));
	}
}
