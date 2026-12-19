using FarthestSight.Map;
using UnityEngine.InputSystem;

namespace FarthestSight.Panels {
	/// <summary>The panels of things on the map: Enter on a cell, and the screen over the game's panel.</summary>
	internal static class PanelsRegistration {
		internal static void RegisterInput() {
			SettlementMap.Keys.Register("panels.open", "panels.bind.open", CellOpen.Open).AddBinding(Key.Enter);
		}

		internal static void RegisterScreens() {
			Screens.ScreenManager.Register(new SelectionScreen());
			Screens.ScreenManager.Register(new Overview.TownOverviewScreen());
		}
	}
}
