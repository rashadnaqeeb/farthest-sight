using FarthestSight.Map;
using FarthestSight.UI.Controls;
using UnityEngine.InputSystem;

namespace FarthestSight.Panels {
	/// <summary>The panels of things on the map: Enter on a cell, and the screen over the game's panel.</summary>
	internal static class PanelsRegistration {
		internal static void RegisterInput() {
			SettlementMap.Keys.Register("panels.open", "panels.bind.open", CellOpen.Open).AddBinding(Key.Enter);
			Overview.WindowKeys.RegisterInput();
		}

		internal static void RegisterScreens() {
			NameEdits.Install();
			Screens.ScreenManager.Register(new SelectionScreen());
			Screens.ScreenManager.Register(new CropChoiceScreen());
			Screens.ScreenManager.Register(new TradeScreen());
			Screens.ScreenManager.Register(new TradeMenuScreen());
			Screens.ScreenManager.Register(new VillagerListScreen());
			Screens.ScreenManager.Register(new ExploreFlagScreen());
			Screens.ScreenManager.Register(new CompostScreen());
			Screens.ScreenManager.Register(new ItemDetailsScreen());
			Screens.ScreenManager.Register(new Overview.GameWindowScreen<UITutorialList>("tutorials", m => m.tutorialList,
				w => Game.GameText.Get("TutorialWindow_Title"),
				(reader, b, w) => reader.Skip(w.transform.Find("Top Bar/Title"), w.guideButton)));
			Screens.ScreenManager.Register(new Overview.TownOverviewScreen());
			Screens.ScreenManager.Register(new Overview.KnowledgeScreen());
			Overview.ReportGraph.Install();
			Screens.ScreenManager.Register(new Overview.ReportScreen());
			// The game turns achievements off in every Mono build and covers the window with "Achievements
			// Disabled": nothing under it can be used.
			Screens.ScreenManager.Register(new Overview.GameWindowScreen<UIAchievementWindow>("achievements", m => m.achievementWindow,
				w => Game.GameText.Get("Achievements_Title"), (reader, b, w) => {
					reader.Skip(w.transform.Find("GenericWindow/GenericTopBar"));
					if (w.disabledOverlay != null && w.disabledOverlay.alpha > 0.05f) reader.Skip(w.civicButton, w.survivalButton, w.productionButton, w.militaryButton);
				}));
			// Choosing a barn for livestock bought or moved.
			Screens.ScreenManager.Register(new Overview.GameWindowScreen<UISelectGameObjectWindow>("selectobject", m => m.selectGameObjectWindow,
				w => UI.Controls.UiText.Of(w.titleText), SelectObjectWindow.Steer));
		}
	}
}
