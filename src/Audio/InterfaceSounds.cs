using System;

namespace FarthestSight.Audio {
	/// <summary>
	/// The mod's own UI and action sounds live in
	/// assets/sounds/interface. Credits are in licenses/SOUNDS.txt.
	/// </summary>
	internal static class InterfaceSounds {
		private static readonly WavSounds _sounds = new WavSounds("interface", Cues.Interface, "FarthestSight.InterfaceSounds");

#if DEBUG
		/// <summary>The sound last played, for the dev server (the rig cannot hear).</summary>
		public static string LastPlayed => _sounds.LastPlayed;
#endif

		/// <summary>The move went round from one end of a list to the other.</summary>
		public static void Wrap() => LimitReached();

		public static void ButtonPress() => Play("button-press");
		public static void SwitchOn() => Play("switch-on");
		public static void SwitchOff() => Play("switch-off");
		public static void Increase() => Play("increase");
		public static void Decrease() => Play("decrease");
		public static void LimitReached() => Play("limit-reached");

		public static void ChangeSection() => Play("change-section");
		public static void OpenPanel() => Play("open-panel");
		public static void CloseWindow() => Play("close-window");

		public static void NothingChanged() => Play("nothing-changed");
		public static void ActionRefused() => Play("action-refused");
		public static void PartialResult() => Play("partial-result");

		public static void TakeUpTool() => Play("take-up-tool");
		public static void PutAwayTool() => Play("put-away-tool");
		public static void SetCorner() => Play("set-corner");
		public static void MarkHarvest() => Play("mark-harvest");
		public static void RemoveMarks() => Play("remove-marks");
		public static void Clear() => Play("clear");
		public static void Rotate() => Play("rotate");

		public static void PlaceFlag() => Play("place-flag");
		public static void WorkSoil() => Play("work-soil");
		public static void ConstructionOrder() => Play("construction-order");
		public static void Salvage() => Play("salvage");
		public static void Plant() => Play("plant");
		public static void TradeComplete() => Play("trade-complete");
		public static void TransferGoods() => Play("transfer-goods");

		public static void Pause() => Play("pause");
		public static void Resume() => Play("resume");

		public static void IssueOrder() => Play("issue-order");

		private static void Play(string sound) {
			try {
				_sounds.Play(sound, 1f);
			} catch (Exception e) {
				LogOnce.Error("[interface sounds]", e);
			}
		}

		public static void Reset() => _sounds.Reset();
	}
}
