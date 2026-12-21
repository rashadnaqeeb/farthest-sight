using System;
using FarthestSight.UI.Controls;
using HarmonyLib;

namespace FarthestSight.Panels {
	/// <summary>
	/// Names the player can change in a villager's or a pet's panel. The game ends such an edit
	/// whenever the mouse is not over the name, which it looks at every second while paused; the
	/// mod's player types with the mouse anywhere, so the check stands down while they do. Enter
	/// and Escape end the edit, as they do for the game's own.
	/// </summary>
	internal static class NameEdits {
		private const string HarmonyId = "farthestsight.panels.names";
		private static HarmonyLib.Harmony _harmony;

		internal static void Install() {
			if (_harmony != null) return;
			_harmony = new HarmonyLib.Harmony(HarmonyId);
			try {
				var typing = new HarmonyMethod(typeof(NameEdits), nameof(NotTyping));
				_harmony.Patch(AccessTools.Method(typeof(UIVillagerWindow_New), nameof(UIVillagerWindow_New.DeselectCheck)), prefix: typing);
				_harmony.Patch(AccessTools.Method(typeof(UIHarvestableResourceWindow), nameof(UIHarvestableResourceWindow.DeselectCheck)), prefix: typing);
			} catch (Exception e) {
				Main.Log?.Error("[panels] name patches failed: " + e);
				Dispose();
			}
		}

		internal static void Dispose() {
			_harmony?.UnpatchSelf();
			_harmony = null;
		}

		private static bool NotTyping() => !TextEntry.Active;
	}
}
