using System;
using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using FarthestSight.UI.Tooltips;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Hud {
	/// <summary>
	/// The settlement's difficulty: the top bar's icon, and the small window the game shows while
	/// the mouse rests on it (<c>UITopBar.OnDifficultyLevelEnter</c>): the four challenge levels, the
	/// map's size and terrain, and the custom settings. Space on the HUD line opens it as the mouse
	/// does, and Escape does what the mouse leaving does.
	/// </summary>
	internal sealed class DifficultyWindowScreen: ViewScreen<UIDifficultyLevelQuickView> {
		private static bool _asked;      // the player opened it, until closed
		private static bool _wasOpen;    // seen open since it was asked for

		private static UITopBar Bar => TopBar.Bar;

		private static UIDifficultyLevelQuickView Window(UITopBar bar) =>
			bar != null ? Traverse.Create(bar).Field("difficultyLevelQuickView").GetValue() as UIDifficultyLevelQuickView : null;

		/// <summary>The difficulty as the game's window titles it. Worked out as the game does, from
		/// the settings: the window fills its own title only the first time it is shown.</summary>
		internal static string Level() {
			if (Custom()) return GameText.Get("StartScreen_MapType_Custom");
			switch (SettingsManager.difficultyLevel) {
				case SettingsManager.DifficultyLevel.DL_Easy: return GameText.Get("StartScreen_Difficulty_Easy");
				case SettingsManager.DifficultyLevel.DL_Normal: return GameText.Get("StartScreen_Difficulty_Normal");
				case SettingsManager.DifficultyLevel.DL_Hard: return GameText.Get("StartScreen_Difficulty_Hard");
				default: return GameText.Get("StartScreen_MapType_Advanced");
			}
		}

		// Whether a custom option is set. The game's own check says yes to every settlement of the
		// Mono build, which keeps its achievements off (SettingsManager.AreCustomGameOptionsSetInternal).
		private static bool Custom() {
			const SettingsManager.CstmOptionLevel normal = SettingsManager.CstmOptionLevel.COL_Normal;
			return SettingsManager.cstmDisableDisease || SettingsManager.cstmDisableHunger || SettingsManager.cstmDisableCropDisease
				|| SettingsManager.cstmDisableAnimalAttacks || SettingsManager.cstmDisableRaiderAttacks || SettingsManager.cstmDisableDesirability
				|| SettingsManager.cstmDisableSpirituality || SettingsManager.cstmEnableFreeBuildings
				|| SettingsManager.cstmCoal != normal || SettingsManager.cstmIron != normal || SettingsManager.cstmGold != normal
				|| SettingsManager.cstmClay != normal || SettingsManager.cstmSand != normal || SettingsManager.cstmForageables != normal
				|| SettingsManager.cstmDeer != normal || SettingsManager.cstmWolves != normal || SettingsManager.cstmBoars != normal
				|| SettingsManager.cstmFish != normal || SettingsManager.cstmKpu != normal;
		}

		internal static string Line() => Loc.T("hud.difficulty", new { level = Level() });

		/// <summary>Space on the line: the mouse arriving on the icon.</summary>
		internal static Action Opener(Component owner) => () => {
			var bar = Bar;
			if (bar == null) return;
			_asked = true;
			_wasOpen = false;
			// The pointer stays on the icon while focus is in the window, or the game hides it.
			if (owner != null) FocusShow.Hold(owner, () => _asked);
			bar.OnDifficultyLevelEnter();
		};

		public override string Key => "hud.difficulty.window";
		public override int Layer => Layers.Panel + 5;

		protected override UIDifficultyLevelQuickView Locate() => null;

		protected override UIDifficultyLevelQuickView Resolve() {
			if (!_asked) return null;
			var window = Window(Bar);
			if (window == null) return null;
			if (IsShown(window)) _wasOpen = true;
			else if (_wasOpen) {
				// The game hid it: the mouse has left.
				Leave();
				return null;
			}
			return window;
		}

		protected override bool IsShown(UIDifficultyLevelQuickView view) => view.gameObject.activeInHierarchy;

		protected override string Title(UIDifficultyLevelQuickView view) => Line();

		protected override void Build(GraphBuilder b, UIDifficultyLevelQuickView view) {
			b.BeginStop("window");
			var reader = new ViewReader(b);
			// The title repeats the screen's name.
			foreach (var text in view.GetComponentsInChildren<TMPro.TMP_Text>(false))
				if (text.name == "Difficulty_TitleText" && text.transform.parent.name == "TitleTextArea") reader.Skip(text);
			// Each challenge is drawn as one or two plus or minus signs, coloured for good, neutral or
			// bad: said as the signs and their colour, the game's description on Space.
			foreach (var tip in DifficultyRows.Under(view)) {
				var entry = tip;
				reader.At(entry.transform, () => b.Line(entry, () => DifficultyRows.Line(entry.transform)).WithDetails(Details.OfControl(entry)));
			}
			// The map's terrain, which the window shows only as its icon.
			var icon = view.mapTypeIcon;
			var place = icon != null ? icon.transform.parent?.parent : null;
			if (place != null) {
				reader.At(place, () => b.Line(place, () => {
					var terrain = Game.FfState.Manager?.terrainManager?.GetComponent<TerrainGen.TerrainGenerator>();
					if (terrain == null || GlobalAssets.mapTypeData == null) return null;
					string type = GameText.Get("StartScreen_MapType_" + GlobalAssets.mapTypeData.GetMapTypeFromTheme(terrain.theme));
					return type == null ? null : GameText.Get("StartScreen_Difficulty_Title_MapType") + " " + type;
				}));
			}
			// A multiplier and its level, side by side: "Clay Multiplier, Normal".
			foreach (var text in view.GetComponentsInChildren<TMPro.TMP_Text>(false)) {
				if (!text.name.EndsWith("LevelText")) continue;
				var row = text.transform.parent;
				reader.At(row, () => b.Line(row, () => {
					var said = new List<string>();
					foreach (var part in row.GetComponentsInChildren<TMPro.TMP_Text>(false)) said.Add(UiText.Of(part));
					return Spoken.Join(said.ToArray());
				}));
			}
			reader.Read(view.transform);
		}

		// The mouse leaving.
		protected override void Close(UIDifficultyLevelQuickView view) => Leave();

		private static void Leave() {
			_asked = false;
			_wasOpen = false;
			Bar?.OnDifficultyLevelExit();
		}
	}
}
