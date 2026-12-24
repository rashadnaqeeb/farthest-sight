using System;
using UnityEngine;

namespace FarthestSight.Audio {
	/// <summary>
	/// The mod's own UI and action sounds live in
	/// assets/sounds/interface. Credits are in licenses/SOUNDS.txt. Which of them is played for
	/// what was decided with the owner: docs/research/ui-sounds.md, "Playback decisions".
	///
	/// Each method offers its sound; <see cref="SoundChoice"/> picks the one that says most, and
	/// <see cref="Tick"/> plays it.
	/// </summary>
	internal static class InterfaceSounds {
		private static readonly WavSounds _sounds = new WavSounds("interface", Cues.Interface, "FarthestSight.InterfaceSounds");

#if DEBUG
		/// <summary>The sound last played, for the dev server (the rig cannot hear).</summary>
		public static string LastPlayed => _sounds.LastPlayed;

#if DEBUG
		/// <summary>The sounds played since this was last asked, each with its frame: for the rig, which
		/// has no audio device, to see that a key brought one.</summary>
		public static string TakePlayed() {
			string played = string.Join(", ", _played);
			_played.Clear();
			return played;
		}

		private static readonly System.Collections.Generic.List<string> _played = new System.Collections.Generic.List<string>();
#endif
#endif

		private static readonly SoundChoice _choice = new SoundChoice();

		private static void Offer(SoundRank rank, string sound, bool atOnce = false) => _choice.Offer(rank, sound, Time.frameCount, atOnce);

		/// <summary>The game has just answered the player with a sound of its own: nothing but a
		/// result is played over it.</summary>
		public static void GameSounded() => _choice.Heard(Time.frameCount);

		// ---- controls ----

		/// <summary>The move went round from one end of a list to the other.</summary>
		public static void Wrap() => LimitReached();

		public static void ButtonPress() => Offer(SoundRank.Control, "button-press");
		public static void SwitchOn() => Offer(SoundRank.Control, "switch-on");
		public static void SwitchOff() => Offer(SoundRank.Control, "switch-off");
		public static void Increase() => Offer(SoundRank.Control, "increase", atOnce: true);
		public static void Decrease() => Offer(SoundRank.Control, "decrease", atOnce: true);
		public static void LimitReached() => Offer(SoundRank.Result, "limit-reached");

		// ---- windows ----

		public static void ChangeSection() => Offer(SoundRank.Section, "change-section");
		public static void OpenPanel() => Offer(SoundRank.Window, "open-panel");
		public static void CloseWindow() => Offer(SoundRank.Window, "close-window");

		// ---- outcomes ----

		public static void NothingChanged() => Offer(SoundRank.Result, "nothing-changed");
		public static void ActionRefused() => Offer(SoundRank.Result, "action-refused");
		public static void PartialResult() => Offer(SoundRank.Result, "partial-result");

		// ---- tools ----

		public static void TakeUpTool() => Offer(SoundRank.Tool, "take-up-tool");
		public static void PutAwayTool() => Offer(SoundRank.Tool, "put-away-tool");
		public static void SetCorner() => Offer(SoundRank.Result, "set-corner");
		public static void MarkHarvest() => Offer(SoundRank.Result, "mark-harvest");
		public static void RemoveMarks() => Offer(SoundRank.Result, "remove-marks");
		public static void Clear() => Offer(SoundRank.Result, "clear");
		public static void Rotate() => Offer(SoundRank.Result, "rotate");

		// ---- orders to the settlement ----

		public static void PlaceFlag() => Offer(SoundRank.Result, "place-flag");
		public static void WorkSoil() => Offer(SoundRank.Result, "work-soil");
		public static void ConstructionOrder() => Offer(SoundRank.Result, "construction-order");
		public static void Salvage() => Offer(SoundRank.Result, "salvage");
		public static void Plant() => Offer(SoundRank.Result, "plant");
		public static void TradeComplete() => Offer(SoundRank.Result, "trade-complete");
		public static void TransferGoods() => Offer(SoundRank.Result, "transfer-goods");

		/// <summary>Something placed that the game may place without a sound: heard only if it does.</summary>
		public static void Placed(bool plant) => Offer(SoundRank.Control, plant ? "plant" : "button-press");

		// ---- time and units ----

		public static void Pause() => Offer(SoundRank.Result, "pause");
		public static void Resume() => Offer(SoundRank.Result, "resume");

		/// <summary>An order taken, unless a voice or a charge of the game's has just answered it.</summary>
		public static void IssueOrder() {
			if (!_choice.IsAnswered(SoundRank.Tool, Time.frameCount)) Offer(SoundRank.Result, "issue-order");
		}

		/// <summary>Once a frame, after everything the frame did: play the sound chosen.</summary>
		public static void Tick() {
			string sound = _choice.Take(Time.frameCount);
			if (sound == null) return;
#if DEBUG
			if (_played.Count < 200) _played.Add(sound + " " + Time.frameCount);
#endif
			try {
				_sounds.Play(sound, 1f);
			} catch (Exception e) {
				LogOnce.Error("[interface sounds]", e);
			}
		}

		public static void Reset() {
			_choice.Reset();
			_sounds.Reset();
		}
	}
}
