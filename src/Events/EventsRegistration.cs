using FarthestSight.Input;
using FarthestSight.Map;
using FarthestSight.Settings;
using UnityEngine.InputSystem;

namespace FarthestSight.Events {
	/// <summary>The events' entry points, called from <see cref="ModuleMain"/>: the history's keys,
	/// the game's notifications, the per-frame tick, and the undoing of all of it.</summary>
	internal static class EventsRegistration {
		public static void RegisterInput() {
			// The settlement's "anywhere" keys are live under its panels and popups too.
			ModInput.MapAnywhere = () => SettlementMap.Loaded ? InputCategory.SettlementAnywhere : (InputCategory?)null;
			// All through a settlement, under panels and popups too.
			Step("events.line.prev", Key.UpArrow, -1);
			Step("events.line.next", Key.DownArrow, 1);
			// A map key: it moves the map cursor.
			SettlementMap.Keys.Register("events.jump", "events.bind.jump", JumpToEvent).AddBinding(Key.Home, shift: true);
		}

		private static void Step(string key, Key arrow, int by)
			=> ModInput.Register(key, "events.bind.line", InputCategory.SettlementAnywhere, () => {
				var history = GameEvents.History;
				bool reads = history.Step(by);
				if (history.Count == 0) Audio.InterfaceSounds.NothingChanged();
				else if (!reads) Audio.InterfaceSounds.LimitReached();
				Tts.Speak(history.Current ?? Loc.T("events.history.empty"), interrupt: true);
			}).Fixed().AddBinding(arrow, alt: true).Repeating();

		public static void RegisterSettings() {
			var category = new CategorySetting("events", "events.notification", localizationKey: "events.notification");
			Calendar.RegisterSettings(category);
			News.RegisterSettings(category);
			ModSettings.Root.Add(category);
		}

		public static void RegisterScreens() {
			GameEvents.Start();
			Blurbs.Install();
			Objectives.Install();
			News.Install();
		}

		public static void Tick() => GameEvents.Tick();

		public static void Dispose() {
			Blurbs.Dispose();
			Objectives.Dispose();
			News.Dispose();
			GameEvents.Dispose();
			Calendar.Dispose();
		}

		// The map cursor to where the history's line happened, through the scanner's jump so its
		// Backspace brings the cursor back.
		private static void JumpToEvent() {
			var history = GameEvents.History;
			if (history.Count == 0) {
				Audio.InterfaceSounds.NothingChanged();
				Tts.Speak(Loc.T("events.history.empty"), interrupt: true);
				return;
			}
			var place = history.JumpPlace;
			if (place == null) {
				Audio.InterfaceSounds.ActionRefused();
				Tts.Speak(Loc.T("events.history.no_place"), interrupt: true);
				return;
			}
			Map.Scanner.MapScanner.Instance.JumpCursor(new Map.Scanner.ScanPos(place.Value.X, place.Value.Y));
		}
	}
}
