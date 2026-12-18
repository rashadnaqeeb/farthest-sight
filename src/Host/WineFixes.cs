using System;
using System.IO;
using HarmonyLib;

namespace FarthestSight {
	/// <summary>
	/// Fixes for the game under Wine, where blind players on a Mac run it.
	///
	/// Under Wine, Mono's <c>File.Delete</c> throws an IOException ("Unknown error") for a file that
	/// is not there, where Windows returns quietly. The game's save library (Easy Save 2) deletes
	/// its temp file after every save without checking, so the first save of a new settlement
	/// throws, the loading coroutine dies and the loading screen never goes. The patch skips the
	/// delete when the file is already gone, which is what Windows does anyway.
	///
	/// In the host, not the module: the game must be able to save whatever the module is doing,
	/// and the host is never reloaded, so the patch goes in once.
	/// </summary>
	public static class WineFixes {
		private static HarmonyLib.Harmony _harmony;

		internal static void Install(ModLogger log) {
			if (_harmony != null) return;
			_harmony = new HarmonyLib.Harmony("farthestsight.winefixes");
			try {
				var utility = AccessTools.TypeByName("ES2FileUtility");
				var delete = utility == null ? null : AccessTools.Method(utility, "Delete", new[] { typeof(string) });
				if (delete == null) {
					log.Warning("[wine] ES2FileUtility.Delete not found; saving under Wine may fail");
					return;
				}
				_harmony.Patch(delete, prefix: new HarmonyMethod(typeof(WineFixes), nameof(DeletePrefix)));
			} catch (Exception e) {
				log.Error("[wine] patching the save library failed: " + e);
			}
		}

		private static bool DeletePrefix(string path) {
			try { return File.Exists(path); } catch { return true; }
		}
	}
}
