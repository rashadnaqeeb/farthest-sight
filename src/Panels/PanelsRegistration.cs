using FarthestSight.Map;
using UnityEngine.InputSystem;

namespace FarthestSight.Panels {
	/// <summary>The panels of things on the map: Enter on a cell, and the screen over the game's panel.</summary>
	internal static class PanelsRegistration {
		internal static void RegisterInput() {
			SettlementMap.Keys.Register("panels.open", "panels.bind.open", CellOpen.Open).AddBinding(Key.Enter);
			Overview.WindowKeys.RegisterInput();
		}

		internal static void RegisterScreens() {
			Screens.ScreenManager.Register(new SelectionScreen());
			Screens.ScreenManager.Register(new TradeScreen());
			Screens.ScreenManager.Register(new TradeMenuScreen());
			Screens.ScreenManager.Register(new Overview.TownOverviewScreen());
			Screens.ScreenManager.Register(new Overview.KnowledgeScreen());
			Screens.ScreenManager.Register(new Overview.GameWindowScreen<UIReportWindow>("report", m => m.reportWindow,
				w => Game.GameText.Get("UIAlertButtonAnnualReport_ButtonText"), Overview.Tables.Report));
			Screens.ScreenManager.Register(new Overview.GameWindowScreen<UIAchievementWindow>("achievements", m => m.achievementWindow,
				w => Game.GameText.Get("Achievements_Title")));
		}
	}
}
