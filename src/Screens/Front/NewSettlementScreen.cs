using FarthestSight.Hud;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Screens.Front {
	/// <summary>
	/// The new settlement setup. Three Tab stops: the settlement (name, a random name, the
	/// terrain, the map size, pacifist mode, pests, the guided journey), the difficulty (the three
	/// presets, or with Advanced Settings the map seed and a choice per category), and the
	/// buttons (Custom Settings, Advanced Settings as a switch, Start). The terrain and the custom
	/// settings open panels of their own, which have their own screens.
	///
	/// Every control is the game's own, so its checks and sounds come along: Start refuses until
	/// the name and seed are valid, and the game's error line is read when it shows.
	///
	/// Escape presses the panel's close button, or the main menu's New Settlement button.
	/// </summary>
	public sealed class NewSettlementScreen: ViewScreen<UIStartMenu_NewSettlement> {
		public override string Key => "front.newsettlement";
		public override int Layer => Layers.Panel;

		protected override UIStartMenu_NewSettlement Locate() => StartMenu.Manager?.newSettlementPanel;

		protected override bool IsShown(UIStartMenu_NewSettlement panel) =>
			StartMenu.Ready && StartMenu.Tab == StartSceneManager.ActiveTab.NEW_GAME
			&& ReferenceEquals(panel, StartMenu.Manager.newSettlementPanel)
			&& panel.gameObject.activeInHierarchy && panel.mainGroup != null && panel.mainGroup.interactable;

		protected override string Title(UIStartMenu_NewSettlement panel) => Game.GameText.Get("StartScreen_Difficulty_Title_MainWindow")
			?? ControlLabels.Of(StartMenu.Manager.newGameButton);

		protected override Component CloseControl(UIStartMenu_NewSettlement panel) =>
			GraphBuilderControls.Shown(panel.closeButton) ? (Component)panel.closeButton : StartMenu.Manager?.newGameButton;

		protected override void Build(GraphBuilder b, UIStartMenu_NewSettlement p) {
			b.BeginStop("settlement");
			b.TextField(p.settlementNameInputField, () => Loc.T("front.newsettlement.name"));
			b.Button(p.rerollSettlementNameButton, () => Game.GameText.Get("StartScreen_Difficulty_Tooltip_RandomName"))
				.WithResult(() => p.settlementNameInputField.text);
			b.Button(p.mapTypeButton, () => TrimColon(Game.GameText.Get("StartScreen_Difficulty_Title_MapType")))
				.WithValue(() => UiText.Of(p.mapTypeText));
			b.Slider(p.mapSizeSlider, () => TrimColon(UiText.Of(p.mapSizeTitleText)), () => UiText.Of(p.mapSizeText));
			b.Toggle(p.pacifistToggle);
			b.Toggle(p.pacifistPetDLCToggle);
			b.Toggle(p.guidedStartToggle);
			if (p.errorText != null && UiText.Readable(p.errorText)) b.Text(p.errorText);

			b.BeginStop("difficulty");
			if (GroupShown(p.advancedSettingsGroup)) {
				b.PushList(Game.GameText.Get("ButtonText_AdvancedSettings"));
				b.TextField(p.mapSeedInputField, () => TrimColon(Game.GameText.Get("StartScreen_Difficulty_Title_MapSeed")));
				b.Button(p.rerollMapButton).WithResult(() => p.mapSeedInputField.text);
				Category(b, p.startingResourcesDifficultyToggleGroup, "StartScreen_Difficulty_Title_StartingResources");
				Category(b, p.diseaseDifficultyToggleGroup, "StartScreen_Difficulty_Title_Diseases");
				Category(b, p.wildlifeDifficultyToggleGroup, "StartScreen_Difficulty_Title_Wildlife");
				Category(b, p.raiderDifficultyToggleGroup, "StartScreen_Difficulty_Title_Raiders");
				b.PopContext();
			} else if (GroupShown(p.basicSettingsGroup)) {
				// Each is a card: its name, and four challenges with their marks and a description each.
				b.PushList(Loc.T("front.newsettlement.difficulty"));
				foreach (var preset in p.basicSettingsGroup.GetComponentsInChildren<UIStartMenu_DifficultyButton>(false)) {
					var card = preset;
					b.Toggle(card.ceToggle).With(GraphNodes.TooltipPart(() => DifficultyRows.Summary(card)))
						.WithDetails(DifficultyRows.Details(card));
				}
				b.PopContext();
			}

			b.BeginStop("buttons");
			// Each pair is one button the game swaps for the other: one place, so focus stays on it.
			// The two custom settings buttons differ only by their icon: the second says they are on.
			Swapped(b, "custom", p.customSettingsButton_OFF, p.customSettingsButton_ON)?
				.WithValue(() => Loc.T(GraphBuilderControls.Shown(p.customSettingsButton_ON) ? "common.value.on" : "common.value.off"));
			// Advanced Settings and Basic Settings are one switch: a press says "on" or "off", where the
			// other button's name in answer would sound like the wrong one had been pressed.
			var advanced = GraphBuilderControls.Shown(p.advancedSettingsButton) ? p.advancedSettingsButton
				: GraphBuilderControls.Shown(p.basicSettingsButton) ? p.basicSettingsButton : null;
			if (advanced != null)
				b.AddItem(ControlId.Structural("newsettlement:advanced"), ControlNodes.Switch(advanced,
					() => p.isUsingAdvancedSettings ? p.basicSettingsButton : p.advancedSettingsButton,
					() => ControlNodes.State(p.isUsingAdvancedSettings),
					() => Game.GameText.Get("ButtonText_AdvancedSettings")));
			b.Button(p.startGameButton);
		}

		// One category of the advanced difficulty: a row of its levels, named by the category.
		private static void Category(GraphBuilder b, CEToggleGroup group, string titleTerm) {
			if (group == null) return;
			b.PushContext(TrimColon(Game.GameText.Get(titleTerm)));
			b.StartRow("category");
			foreach (var level in group.toggles) b.Toggle(level).WithLevel(level);
			b.EndRow();
			b.PopContext();
		}

		private static NodeVtable Swapped(GraphBuilder b, string key, CEToggle first, CEToggle second) {
			var shown = GraphBuilderControls.Shown(first) ? first : GraphBuilderControls.Shown(second) ? second : null;
			if (shown == null) return null;
			var node = ControlNodes.Button(shown);
			b.AddItem(ControlId.Structural("newsettlement:" + key), node);
			return node;
		}

		internal static bool GroupShown(CanvasGroup group) =>
			group != null && group.gameObject.activeInHierarchy && group.alpha > 0.01f && group.interactable;

		private static string TrimColon(string text) => TextUtil.WithoutColon(text?.Trim());
	}

	/// <summary>
	/// The terrain picker of the new settlement setup: one button per kind of terrain, each with
	/// the game's description of it, and Back. Picking one closes the picker.
	/// </summary>
	public sealed class MapTypeScreen: ViewScreen<UIStartMenu_NewSettlement> {
		public override string Key => "front.maptype";
		public override int Layer => Layers.Panel + 1;

		protected override UIStartMenu_NewSettlement Locate() => StartMenu.Manager?.newSettlementPanel;
		protected override bool IsShown(UIStartMenu_NewSettlement panel) =>
			StartMenu.Ready && panel.gameObject.activeInHierarchy && panel.isChangingMapType && NewSettlementScreen.GroupShown(panel.mapTypeGroup);
		protected override string Title(UIStartMenu_NewSettlement panel) => TextUtil.WithoutColon(Game.GameText.Get("MainMenu_SelectMapType")?.Trim());
		protected override Component CloseControl(UIStartMenu_NewSettlement panel) => panel.mapTypeBackButton;

		protected override void Build(GraphBuilder b, UIStartMenu_NewSettlement panel) {
			b.BeginStop("types");
			// In the order the picker shows them, named by their shown titles.
			foreach (var type in panel.mapTypeGroup.GetComponentsInChildren<UIStartMenu_MapTypeButton>(false)) {
				if (type.button == null) continue;
				b.Button(type.button).WithWholeTooltip(type);
			}
			b.BeginStop("back");
			b.Button(panel.mapTypeBackButton, () => Loc.T("front.maptype.back"));
		}
	}

	/// <summary>
	/// The custom settings of the new settlement setup: the switch that turns them on, then the
	/// options (each switch and each amount with the game's own description), and Confirm,
	/// Defaults, Cancel and Close. Escape presses Cancel, which puts back what was there before,
	/// or Close while the settings are switched off.
	/// </summary>
	public sealed class CustomSettingsScreen: ViewScreen<UIStartMenu_NewSettlement> {
		public override string Key => "front.customsettings";
		public override int Layer => Layers.Panel + 1;

		protected override UIStartMenu_NewSettlement Locate() => StartMenu.Manager?.newSettlementPanel;
		protected override bool IsShown(UIStartMenu_NewSettlement panel) =>
			StartMenu.Ready && panel.gameObject.activeInHierarchy && NewSettlementScreen.GroupShown(panel.customSettingsGroup);
		protected override string Title(UIStartMenu_NewSettlement panel) => Game.GameText.Get("StartScreen_Difficulty_Title_CustomSettings");
		// Cancel puts back what was there; while the settings are switched off it is greyed out with
		// them, and the panel's close button is the way out.
		protected override Component CloseControl(UIStartMenu_NewSettlement panel) =>
			Press.CanPress(panel.customSettingsCancelButton) ? (Component)panel.customSettingsCancelButton : panel.customSettingsCloseButton;

		protected override void Build(GraphBuilder b, UIStartMenu_NewSettlement p) {
			b.BeginStop("options");
			new ViewReader(b).RowValues()
				.Skip(p.customSettingsConfirmButton, p.customSettingsResetButton, p.customSettingsCancelButton, p.customSettingsCloseButton)
				.Read(p.customSettingsGroup.transform);
			b.BeginStop("buttons");
			b.Button(p.customSettingsConfirmButton);
			b.Button(p.customSettingsResetButton);
			b.Button(p.customSettingsCancelButton);
			b.Button(p.customSettingsCloseButton, () => Loc.T("common.action.close"));
		}
	}
}
