using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using FarthestSight.Events;
using FarthestSight.Events.Core;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using HarmonyLib;
using Steamworks;
using UnityEngine;

namespace FarthestSight.Overview {
	/// <summary>
	/// Achievements on the Mono build. The game counts every settlement of a "(Mono)" version as one
	/// with custom options, which earns none, since that is the build mods run on. This mod changes
	/// nothing in the player's favor, so the version is taken out of the check
	/// (<c>SettingsManager.AreCustomGameOptionsSetInternal</c>). The rest of it stands: a settlement
	/// with custom options still earns nothing.
	///
	/// A copy of the game outside a Steam library is a test copy, whose towns are made by hand, and
	/// Steam still takes it for the player's own game. There nothing is ever written to the
	/// account; if that cannot be made sure of, achievements stay off.
	/// </summary>
	internal static class Achievements {
		private const string HarmonyId = "farthestsight.overview.achievements";
		private static HarmonyLib.Harmony _harmony;
		private static bool _found;

		private static readonly EventDef Unlocked = new EventDef("achievement", "mod", "events.notification");

		// Every call that changes the account.
		private static readonly HashSet<string> Writes = new HashSet<string> {
			nameof(SteamUserStats.SetAchievement), nameof(SteamUserStats.ClearAchievement), nameof(SteamUserStats.SetStat),
			nameof(SteamUserStats.StoreStats), nameof(SteamUserStats.ResetAllStats), nameof(SteamUserStats.UpdateAvgRateStat),
			nameof(SteamUserStats.IndicateAchievementProgress),
		};

		internal static bool TestCopy =>
			(Application.dataPath ?? "").Replace('\\', '/').IndexOf("/steamapps/common/", StringComparison.OrdinalIgnoreCase) < 0;

		internal static void Install() {
			if (_harmony != null || !Application.version.Contains("Mono")) return;
			_harmony = new HarmonyLib.Harmony(HarmonyId);
			try {
				if (TestCopy) {
					var hold = new HarmonyMethod(typeof(Achievements), nameof(Hold));
					foreach (var method in AccessTools.GetDeclaredMethods(typeof(SteamUserStats)))
						if (Writes.Contains(method.Name)) _harmony.Patch(method, prefix: hold);
					Main.Log?.Log("[achievements] a copy outside Steam's library: nothing is written to the account");
				}
				_found = false;
				_harmony.Patch(AccessTools.Method(typeof(SettingsManager), nameof(SettingsManager.AreCustomGameOptionsSetInternal)),
					transpiler: new HarmonyMethod(typeof(Achievements), nameof(AnyVersion)));
				if (!_found) Main.Log?.Error("[achievements] the game's version check was not found: achievements stay off");
				_harmony.Patch(AccessTools.Method(typeof(SteamAchievement), nameof(SteamAchievement.UnlockAchievement)),
					prefix: new HarmonyMethod(typeof(Achievements), nameof(Before)), postfix: new HarmonyMethod(typeof(Achievements), nameof(After)));
			} catch (Exception e) {
				Main.Log?.Error("[achievements] patches failed: " + e);
				Dispose();
			}
		}

		internal static void Dispose() {
			_harmony?.UnpatchSelf();
			_harmony = null;
		}

		private static bool Hold(ref bool __result) {
			__result = true;
			return false;
		}

		// "Mono" in the check becomes a text no version has.
		private static IEnumerable<CodeInstruction> AnyVersion(IEnumerable<CodeInstruction> code) {
			foreach (var step in code) {
				if (step.opcode == OpCodes.Ldstr && step.operand as string == "Mono") {
					step.operand = "\u0001";
					_found = true;
				}
				yield return step;
			}
		}

		// An unlocked achievement: Steam shows it in a corner, drawn and unread.
		private static void Before(SteamAchievement __instance, out bool __state) => __state = __instance.isUnlocked;

		private static void After(SteamAchievement __instance, bool __state) {
			if (__state || !__instance.isUnlocked) return;
			GameEvents.Raise(Unlocked, Loc.T("achievements.announce", new { name = Name(__instance) }), Description(__instance), null);
		}

		internal static string Name(SteamAchievement a) => GameText.Get(a.id + "_NAME");
		internal static string Description(SteamAchievement a) => GameText.Get(a.id + "_DESC");
	}

	/// <summary>
	/// The achievements window: a group for each of the game's four categories with how many are
	/// earned; in it a line each, the earned first, as the game sorts them. The game hides what
	/// some are ("????") until they are earned. With custom options set the game covers the
	/// window with "Achievements Disabled", and that is the one line.
	///
	/// Read from the game's own list, not from the window's rows, which it only fills once.
	/// </summary>
	public sealed class AchievementsScreen: ViewScreen<UIAchievementWindow> {
		private static readonly (SteamAchievement.Category category, string key)[] Categories = {
			(SteamAchievement.Category.CAT_CIVIC, "Achievements_Civic"), (SteamAchievement.Category.CAT_SURVIVAL, "Achievements_Survival"),
			(SteamAchievement.Category.CAT_PRODUCTION, "Achievements_Production"), (SteamAchievement.Category.CAT_MILITARY, "Achievements_Military"),
		};

		public override string Key => "window.achievements";
		public override int Layer => Layers.Panel + 30;

		protected override UIAchievementWindow Locate() =>
			FfState.Scene == FfState.GameScene ? FfState.Manager?.uiManager?.windowManager?.achievementWindow : null;

		protected override bool IsShown(UIAchievementWindow view) => view.isOpen && view.gameObject.activeInHierarchy;

		protected override string Title(UIAchievementWindow view) => GameText.Get("Achievements_Title");

		protected override Component CloseControl(UIAchievementWindow view) {
			foreach (var button in view.GetComponentsInChildren<UnityEngine.UI.Button>(false))
				if (button.name.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0) return button;
			return null;
		}

		protected override void Build(GraphBuilder b, UIAchievementWindow view) {
			b.BeginStop("achievements");
			if (SettingsManager.AreCustomGameOptionsSet(true) && !SettingsManager.allowCustomSettingsForAchievements) {
				b.Line("achievements.off", () => GameText.Get("Achievements_Disabled"));
				return;
			}
			var steam = UnitySingletonPersistent<CESteamManager>.Instance;
			if (steam == null || steam.achievementListRO == null) return;
			foreach (var (category, key) in Categories) {
				var earned = new List<SteamAchievement>();
				var open = new List<SteamAchievement>();
				foreach (var a in steam.achievementListRO)
					if (a.category == category) (a.isUnlocked ? earned : open).Add(a);
				string name = key;
				string count = earned.Count + " / " + (earned.Count + open.Count);
				var id = ControlId.Structural("achievements:" + category);
				b.BeginGroup(id, GraphNodes.Group(() => Spoken.Join(GameText.Get(name), count), searchInside: true));
				if (b.IsExpanded(id)) {
					earned.AddRange(open);
					foreach (var a in earned) {
						var shown = a;
						b.AddItem(ControlId.Structural("achievement:" + a.idString), GraphNodes.Text(() => Line(shown)));
					}
				}
				b.EndGroup();
			}
		}

		private static string Line(SteamAchievement a) {
			if (a.hide && !a.isUnlocked) return Loc.T("achievements.hidden");
			string state = a.isUnlocked ? Loc.T("achievements.earned") : null;
			if (state == null && a.UsesStat()) {
				bool whole = a.gameIntStatTracker != null || a.maxInts.Count > 0;
				state = whole ? a.GetCurrentAsString() + " / " + a.GetMaxAsString() : a.GetCurrentAsString();
			}
			return Spoken.Join(Achievements.Name(a), state, Achievements.Description(a));
		}
	}
}
