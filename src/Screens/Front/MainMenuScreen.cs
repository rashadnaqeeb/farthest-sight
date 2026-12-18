using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;

namespace FarthestSight.Screens.Front {
	/// <summary>
	/// The main menu: its buttons (Continue, New Settlement, Load Game, Settings, Credits, Exit,
	/// Game Guide, Community) and the version line. The buttons are the game's own toggles; each
	/// opens its panel, which has a screen of its own over this one.
	/// </summary>
	public sealed class MainMenuScreen: ViewScreen<StartSceneManager> {
		public override string Key => "front.mainmenu";
		public override int Layer => Layers.Base;
		// The credits hide the menu; back from them, focus is where it was.
		public override bool KeepStateOnPop => true;

		protected override StartSceneManager Locate() => StartMenu.Manager;
		// The new settlement panel covers the menu until it has faded out: after Start, the game
		// begins loading from under it, and the menu must not be read in between.
		protected override bool IsShown(StartSceneManager m) => ReferenceEquals(m, StartMenu.Manager) && StartMenu.Ready
			&& !(m.currentTab == StartSceneManager.ActiveTab.NEW_GAME && m.newSettlementPanel != null && m.newSettlementPanel.gameObject.activeInHierarchy);
		protected override string Title(StartSceneManager m) => Loc.T("front.mainmenu.title");

		protected override void Build(GraphBuilder b, StartSceneManager m) {
			b.BeginStop("main");
			foreach (var button in new[] { m.continueButton, m.newGameButton, m.loadGameButton, m.settingsButton,
					m.achievementsButton, m.creditsButton, m.exitButton, m.gameGuideButton, m.communityButton }) {
				if (button == null || button.isDisabled) continue;
				b.Button(button);
			}
			b.BeginStop("version");
			b.Text(m.versionText);
		}
	}
}
