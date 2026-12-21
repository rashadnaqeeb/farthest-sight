using System.Collections.Generic;
using FarthestSight.Map;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarthestSight.Hud {
	/// <summary>
	/// The game's top bar (<c>UITopBar</c>): the date and weather, villagers and housing, the sick,
	/// knowledge, months of food, the main resources and gold.
	///
	/// Four keys speak it without leaving the map: T the time (paused, the season and year as the
	/// game words them, the date, the speed), S the villagers (how many and their housing, their
	/// happiness, the sick, and raiders when they come), W the weather, R the resources (gold, food,
	/// then the bar's six). The whole bar is the HUD's first stop on Tab, one line per value, each
	/// over the game's own entry so Space reads the game's tooltip for it (the villagers' age
	/// brackets, the gold's monthly change).
	///
	/// Everything is read from the game at the moment of speaking.
	/// </summary>
	internal static class TopBar {
		private static GameManager Game => FarthestSight.Game.FfState.Manager;

		internal static void RegisterInput() {
			SettlementMap.Keys.Register("hud.time", "hud.bind.time", () => Say(Time())).AddBinding(Key.T);
			SettlementMap.Keys.Register("hud.villagers", "hud.bind.villagers", () => Say(People())).AddBinding(Key.S);
			SettlementMap.Keys.Register("hud.weather", "hud.bind.weather", () => Say(Weather())).AddBinding(Key.W);
			SettlementMap.Keys.Register("hud.resources", "hud.bind.resources", () => Say(Stores())).AddBinding(Key.R);
		}

		private static void Say(string text) {
			if (SettlementMap.Loaded && !string.IsNullOrEmpty(text)) Tts.Speak(text, interrupt: true);
		}

		// ---- the lines ----

		/// <summary>"Paused, Early Spring - Year 1, April 9, Speed 1".</summary>
		internal static string Time() {
			var game = Game;
			var time = game?.timeManager;
			if (time == null) return null;
			var date = time.currentDate;
			string month = FarthestSight.Game.GameText.Get("Month_" + date.month.ToString("00"));
			return Spoken.Join(
				game.paused ? Loc.T("map.time.paused") : null,
				time.realWorldSeasonString,
				Loc.T("hud.time.date", new { month, day = date.dayOfMonth }),
				GameClock.Stopped() ?? Loc.T("map.time.speed", new { speed = time.GetTimeScale().ToString("0.#") }));
		}

		/// <summary>"Freezing Temp, Moderate Breeze", in the game's words.</summary>
		private static string Weather() {
			var weather = Game?.weather;
			return weather != null ? weather.GetWeatherString() : null;
		}

		// Villagers and housing, happiness, the sick, and the game's warning while raiders come.
		private static string People() => Game?.resourceManager == null ? null : Spoken.Join(Villagers(), Happiness(), Sick(), Attack());

		// Gold, food, then the bar's six resources in its order.
		private static string Stores() {
			if (Game?.resourceManager == null) return null;
			var parts = new List<string> { Gold(), Food() };
			var bar = Bar;
			if (bar != null)
				foreach (var (field, term) in Resources) {
					var text = Field<TextMeshProUGUI>(bar, field);
					if (text != null) parts.Add(Resource(term, text));
				}
			return Spoken.Join(parts);
		}

		private static string Resource(string term, TextMeshProUGUI count) =>
			Loc.T("hud.resource", new { name = FarthestSight.Game.GameText.Get(term), count = UiText.Of(count) });

		private static string Villagers() {
			var resources = Game.resourceManager;
			return Loc.T("hud.villagers", new { count = (int)resources.villagerCount, housing = (int)resources.availableHousingCount });
		}

		private static string Happiness() {
			var happiness = Game.happinessManager;
			return happiness == null ? null : Loc.T("hud.happiness", new { percent = Mathf.RoundToInt(happiness.GetAverageHappiness() * 100f) });
		}

		private static string Sick() {
			var disease = Game.diseaseManager;
			return disease == null ? null : Loc.T("hud.sick", new { count = disease.stats.sickCount });
		}

		private static string Food() {
			var resources = Game.resourceManager;
			return Loc.T("hud.food", new { months = (int)resources.estimatedMonthsOfFoodLeft, spoilage = resources.estimatedMonthsOfFoodSpoilage });
		}

		private static string Gold() {
			var bar = Bar;
			string change = bar != null ? UiText.Of(Field<TextMeshProUGUI>(bar, "goldMonthlyChangeText")) : null;
			change = string.IsNullOrWhiteSpace(change) ? null : change.Trim().Trim('(', ')');
			string gold = UiText.Of(bar != null ? Field<TextMeshProUGUI>(bar, "goldValueText") : null);
			if (string.IsNullOrWhiteSpace(gold)) return null;
			return change == null ? Loc.T("hud.gold", new { gold })
				: Loc.T("hud.gold.change", new { gold, change = MapGrid.Signed(int.TryParse(change, out int n) ? n : 0) });
		}

		private static string Knowledge() {
			var tech = Game.techTreeManager;
			if (tech == null) return null;
			int months = tech.GetMonthsBeforeNextKnowledgePoint();
			return months >= 0
				? Loc.T("hud.knowledge.next", new { count = tech.knowledgePoints, months })
				: Loc.T("hud.knowledge", new { count = tech.knowledgePoints });
		}

		// The game's own line while raiders come, when it shows one.
		private static string Attack() {
			var bar = Bar;
			var panel = bar != null ? Field<GameObject>(bar, "attackAlertPanel") : null;
			if (panel == null || !panel.activeInHierarchy) return null;
			return UiText.Of(Field<TextMeshProUGUI>(bar, "attackAlertText"));
		}

		// ---- the HUD stop ----

		// The game's build manager holds the bar. Never a search of the scene: one costs a
		// quarter of a second.
		internal static UITopBar Bar => Game?.buildManager?.uiTopBar;

		/// <summary>The bar's Annual Report button, listed with the game's other windows.</summary>
		internal static Button ReportButton => Bar != null ? Field<Button>(Bar, "reportWindowButton") : null;

		private static T Field<T>(UITopBar bar, string name) where T : class => Traverse.Create(bar).Field(name).GetValue() as T;

		internal static void RegisterHud() {
			SettlementMap.Hud.Add("top.bar", 100, b => {
				var bar = Bar;
				if (bar == null || !bar.gameObject.activeInHierarchy) return;
				b.PushList(Loc.T("hud.status"));
				b.Line("time", Time);
				b.Line("weather", Weather);
				// The difficulty icon: its window on Space, as the mouse resting there shows it.
				foreach (var t in bar.GetComponentsInChildren<Transform>(false))
					if (t.name == "DifficultyContainer") {
						b.Line(t, DifficultyWindowScreen.Line).WithDetails(DifficultyWindowScreen.Opener(t));
						break;
					}
				Entry(b, bar, "villagersValueText", Villagers, details: true);
				Entry(b, bar, "Happiness Display", Happiness, byName: true, window: TopBarWindowScreen.Kind.Happiness);
				Entry(b, bar, "TownHealthBarPreventionOnly", Sick, byName: true, window: TopBarWindowScreen.Kind.Health);
				Entry(b, bar, "knowledgePointText", Knowledge, window: TopBarWindowScreen.Kind.Knowledge);
				Entry(b, bar, "foodValueText", Food, window: TopBarWindowScreen.Kind.Food);
				foreach (var (field, term) in Resources) {
					var text = Field<TextMeshProUGUI>(bar, field);
					if (text == null) continue;
					var entry = text.transform.parent;
					b.Line(entry, () => Resource(term, text));
				}
				Entry(b, bar, "goldValueText", Gold, up: 2);
				b.Line("attack", Attack);
				b.PopContext();
			});
		}

		private static readonly (string field, string term)[] Resources = {
			("logsValueText", "ResourcesToolTip_Logs"),
			("firewoodValueText", "ResourcesToolTip_Firewood"),
			("planksValueText", "ResourcesToolTip_Planks"),
			("stoneValueText", "ResourcesToolTip_Stone"),
			("clayValueText", "ResourcesToolTip_Clay"),
			("brickValueText", "ItemDescription_Brick"),
		};

		// A line over the game's entry for a value, so its tooltip is the line's details.
		private static NodeVtable Entry(GraphBuilder b, UITopBar bar, string field, System.Func<string> text, bool byName = false, int up = 0, bool details = false, TopBarWindowScreen.Kind? window = null) {
			Component owner = null;
			if (byName) {
				foreach (var t in bar.GetComponentsInChildren<Transform>(false))
					if (t.name == field) { owner = t; break; }
			} else {
				owner = Field<Component>(bar, field);
				for (int i = 0; i < up && owner != null && owner.transform.parent != null; i++) owner = owner.transform.parent;
			}
			var node = owner == null ? b.Line(field, text) : b.Line(owner, text);
			// Space on these opens the window the game shows while the mouse rests on them.
			if (window != null) return node.WithDetails(TopBarWindowScreen.Opener(window.Value, text, owner));
			if (owner == null) return node;
			// Space: the game's tooltip, where it says more than the line (the villagers' ages,
			// workers, tools and schooling).
			if (details) node.WithDetails(FarthestSight.UI.Tooltips.Details.OfControl(owner));
			return node;
		}
	}
}
