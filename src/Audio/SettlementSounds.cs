using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using FarthestSight.Game;
using FarthestSight.Settings;
using HarmonyLib;

namespace FarthestSight.Audio {
	/// <summary>
	/// Whether the settlement goes on sounding while the game is paused (on unless the player turns
	/// it off) and while another window has the focus (off unless turned on).
	///
	/// The game's pause stops no sound: it mutes the ambient and effects mixers. Only the mutes
	/// inside <c>AudioManager.OnPauseToggledEvent</c> are held back, so the ambient mute of the
	/// game over and victory windows, which pause as well, is left alone.
	/// What villagers and animals do is silent all the same: they stand still.
	///
	/// When its window loses the focus the game turns all its sound off, music included
	/// (<c>AudioManager.OnApplicationFocus</c>), and fades it in again on return. With its own Run In
	/// Background off it stops altogether, and nothing here changes that.
	/// </summary>
	internal static class SettlementSounds {
		private const string HarmonyId = "farthestsight.audio.settlement";

		private static readonly MethodInfo GameMute = AccessTools.Method(typeof(AudioSettingsManager), nameof(AudioSettingsManager.Mute));

		private static HarmonyLib.Harmony _harmony;
		private static BoolSetting _paused;
		private static BoolSetting _background;

		private static bool WhilePaused => _paused == null || _paused.Value;
		private static bool InBackground => _background != null && _background.Value;

		internal static void RegisterSettings(CategorySetting general) {
			const string key = "mod.settings.pause_sounds", backgroundKey = "mod.settings.background_sounds";
			_paused = new BoolSetting("pause_sounds", key, true, key);
			_paused.Changed += on => Apply(muted: !on);
			general.Add(_paused);
			general.Add(_background = new BoolSetting("background_sounds", backgroundKey, false, backgroundKey) { DescriptionKey = "mod.settings.background_sounds.description" });
		}

		internal static void Install() {
			if (_harmony != null) return;
			_harmony = new HarmonyLib.Harmony(HarmonyId);
			Patch("OnPauseToggledEvent", transpiler: nameof(OurMute));
			Patch("OnApplicationFocus", prefix: nameof(Focus));
			Apply(muted: !WhilePaused); // a reload in a paused game
		}

		internal static void Dispose() {
			if (_harmony != null) Apply(muted: true);
			_harmony?.UnpatchSelf();
			_harmony = null;
			_paused = null;
			_background = null;
		}

		private static void Patch(string method, string prefix = null, string transpiler = null) {
			try {
				_harmony.Patch(AccessTools.DeclaredMethod(typeof(AudioManager), method), Mine(prefix), transpiler: Mine(transpiler));
			} catch (Exception e) {
				Main.Log?.Error("[settlement sounds] AudioManager." + method + " could not be patched: " + e.Message);
			}
		}

		private static HarmonyMethod Mine(string name) => name != null ? new HarmonyMethod(typeof(SettlementSounds), name) : null;

		/// <summary>Bring a game that is paused already in line. A direct call: the game has no
		/// control for these mutes.</summary>
		private static void Apply(bool muted) {
			var game = FfState.Manager;
			var mixers = AudioSettingsManager.Instance;
			if (game == null || !game.paused || mixers == null) return;
			if (FfState.InputStack.Any(state => state is Input_GameOver)) return;
			foreach (var mixer in new[] { AudioSettingsManager.MixerType.Ambient, AudioSettingsManager.MixerType.SFX }) {
				if (muted) mixers.Mute(mixer);
				else mixers.UnMute(mixer);
			}
		}

		private static IEnumerable<CodeInstruction> OurMute(IEnumerable<CodeInstruction> code) {
			int found = 0;
			foreach (var step in code) {
				if (step.Calls(GameMute)) {
					step.opcode = OpCodes.Call;
					step.operand = AccessTools.Method(typeof(SettlementSounds), nameof(Mute));
					found++;
				}
				yield return step;
			}
			if (found != 2) Main.Log?.Error("[settlement sounds] the game's pause mutes " + found + " mixers, not 2");
		}

		private static void Mute(AudioSettingsManager mixers, AudioSettingsManager.MixerType mixer) {
			if (!WhilePaused) mixers.Mute(mixer);
		}

		// False keeps the game from turning its sound off.
		private static bool Focus(bool focus) => focus || !InBackground;
	}
}
