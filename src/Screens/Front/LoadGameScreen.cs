using FarthestSight.Game;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Screens.Front {
	/// <summary>
	/// The main menu's Load Game panel: one row per save, newest first. A row is the save (its
	/// name, then the game's line of facts about it: settlement, seed, villagers, year, time
	/// played, date), which Enter loads, and beside it (Right) its restart and delete buttons. Each
	/// asks first, in the menu's confirmation box. While the game is still reading the saves, or
	/// when there are none, its own message is read.
	///
	/// Escape presses the main menu's Load Game button, which closes the panel.
	/// </summary>
	public sealed class LoadGameScreen: ViewScreen<StartSceneManager> {
		public override string Key => "front.loadgame";
		public override int Layer => Layers.Panel;

		protected override StartSceneManager Locate() => StartMenu.Manager;
		protected override bool IsShown(StartSceneManager m) =>
			ReferenceEquals(m, StartMenu.Manager) && StartMenu.Ready && m.currentTab == StartSceneManager.ActiveTab.LOAD_GAME;
		protected override string Title(StartSceneManager m) => ControlLabels.Of(m.loadGameButton);
		protected override Component CloseControl(StartSceneManager m) => m.loadGameButton;

		protected override void Build(GraphBuilder b, StartSceneManager m) {
			b.BeginStop("saves");
			if (m.loadingSavesObject != null && m.loadingSavesObject.activeInHierarchy) {
				new ViewReader(b).Read(m.loadingSavesObject.transform);
				return;
			}
			if (m.noSavesObject != null && m.noSavesObject.activeInHierarchy) {
				new ViewReader(b).Read(m.noSavesObject.transform);
				return;
			}
			var content = m.loadGameScrollRect != null ? m.loadGameScrollRect.content : null;
			if (content == null) return;
			// The widgets in the order the list shows them: the game sorts them by sibling index.
			for (int i = 0; i < content.childCount; i++) {
				var save = content.GetChild(i).GetComponent<UISavedGameWidget>();
				if (save == null || !save.gameObject.activeInHierarchy) continue;
				Row(b, save);
			}
		}

		private static void Row(GraphBuilder b, UISavedGameWidget save) {
			b.StartRow("save");
			var open = OpenButton(save);
			if (open != null) {
				b.Button(open, () => Name(save)).WithValue(() => Facts(save), live: false);
			} else {
				// The save's own click goes through an event on the row object that no Button
				// carries: call the method the game wires to it.
				b.AddItem(ControlId.Referenced(save, "save:" + save.GetInstanceID()),
					GraphNodes.Button(() => Name(save), save.OnClick).WithValue(() => Facts(save), live: false));
			}
			// Both are icons with no text: the game's own words for them.
			b.Button(save.rerollButton, () => GameText.Get("ButtonText_RestartMap"));
			b.Button(save.deleteButton, () => GameText.Get("ResourceInfo_Button_Delete"));
			b.EndRow();
		}

		// The button that loads the save: one on the row itself or inside it that is neither
		// restart nor delete.
		private static Button OpenButton(UISavedGameWidget save) {
			foreach (var button in save.GetComponentsInChildren<Button>(false))
				if (button != save.deleteButton && button != save.rerollButton) return button;
			return null;
		}

		internal static string Name(UISavedGameWidget save) => UiText.Of(save.fileNameText) ?? save.fileName;

		internal static string Facts(UISavedGameWidget save) =>
			Spoken.Join(UiText.Of(save.metaDataText), UiText.Of(save.versionText));
	}
}
