using System;
using HarmonyLib;

namespace FarthestSight.Overview {
	/// <summary>
	/// The bells on the town's page (<c>UITownCenterGarrison</c>), and a fix to the game. The game hides
	/// them when the page opens with no town center built, which F1 allows, and shows them again only if
	/// it is built while the page is open. Otherwise they stayed hidden until the save was loaded again.
	/// They are shown whenever the page opens and there is a town center.
	/// </summary>
	internal static class TownBells {
		private const string HarmonyId = "farthestsight.overview.bells";
		private static HarmonyLib.Harmony _harmony;

		internal static void Install() {
			if (_harmony != null) return;
			_harmony = new HarmonyLib.Harmony(HarmonyId);
			try {
				_harmony.Patch(AccessTools.Method(typeof(UITownCenterGarrison), nameof(UITownCenterGarrison.SetupInstance)),
					postfix: new HarmonyMethod(typeof(TownBells), nameof(Show)));
			} catch (Exception e) {
				Main.Log?.Error("[overview] bells patch failed: " + e);
				Dispose();
			}
		}

		internal static void Dispose() {
			_harmony?.UnpatchSelf();
			_harmony = null;
		}

		private static void Show(UITownCenterGarrison __instance) {
			if (__instance.townCenter != null && !__instance.gameObject.activeSelf) __instance.gameObject.SetActive(true);
		}
	}
}
