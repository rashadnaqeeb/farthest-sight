using System;
using System.IO;
using FarthestSight.Input;
using FarthestSight.Modularity;
using FarthestSight.Screens;

namespace FarthestSight {
	/// <summary>
	/// The module entry: the host creates it, calls Load once, Tick every frame, and Dispose before a
	/// reload swaps in the next generation. Load may also run again on this same assembly after
	/// Dispose (the loader rolls back to the old generation when a new build fails to start), so
	/// Dispose undoes every hook into the game and the host. A few caches of views are not emptied
	/// there: each checks that its object is still alive, and the maps reset theirs at the next Load.
	///
	/// Each area registers through its own class, beside its code.
	/// </summary>
	public sealed class ModuleMain: IModModule {
		// Focus mode engages on the first frame it can (the game's input may not exist at load).
		private static bool _bootFocusPending;
#if DEBUG
		// True once this assembly's Load has completed at least once.
		private static bool _startedBefore;
#endif

		/// <summary>Where the mod's settings.json lives: a deploy never writes there.</summary>
		private static string SettingsDir => Path.Combine(Main.ModDir, "settings");

		/// <summary>The game builds the mod was made against. On any other the mod says so once and
		/// stays off: a game update can move what the mod reads, and a wrong reading is worse than none.</summary>
		private static readonly string[] KnownGameVersions = { "v1.1.2a (Mono)" };

		// True when the game is a build the mod does not know: only speech runs.
		private static bool _refused;

		public void Load() {
			// Exceptions propagate on purpose: the loader disposes a module whose Load threw and keeps
			// the previous generation running.
			_refused = Array.IndexOf(KnownGameVersions, UnityEngine.Application.version) < 0;
			_bootFocusPending = !_refused;

			// 1. Strings first: everything after may resolve a label.
			Localization.LocTables.Initialize();

			// 2. Input actions. Before settings, so the saved key bindings load onto them. The mod's
			// keys stand down while the player types in a game text field.
			ModInput.TypingInGameField = () => UI.Controls.GameState.TypingInField;
			CoreInput.Register();
			Screens.Mod.ModRegistration.RegisterInput();
			Map.MapRegistration.RegisterInput();
			Combat.CombatRegistration.RegisterInput();
			Events.EventsRegistration.RegisterInput();
			Panels.PanelsRegistration.RegisterInput();

			// 3. The settings tree, then load the saved values over the defaults.
			CoreSettings.Register();
			var speech = Speech.SpeechManager.NewCategory();
			Speech.SpeechManager.RegisterSettings(speech);
			Settings.ModSettings.Root.Add(speech);
			Screens.Mod.ModRegistration.RegisterSettings();
			Map.MapRegistration.RegisterSettings();
			Events.EventsRegistration.RegisterSettings();
			CoreSettings.RegisterBindings(); // after every area's input, so every action gets a row
			Settings.ModSettings.Initialize(SettingsDir);
			Screens.Mod.KeyRebinding.GiveWay();

			// 4. Speech, after settings so the saved speech choices apply.
			Speech.SpeechManager.Initialize();

			// Nothing above touches the game. On a build the mod does not know, it stops here.
			if (_refused) {
				Main.Log.Warning("game version " + UnityEngine.Application.version + " is not one the mod knows ("
					+ string.Join(", ", KnownGameVersions) + "): the mod stays off");
				if (ModuleLoader.Generation == 0)
					Tts.Speak(Loc.T("common.version.unsupported", new { name = Main.Name, version = UnityEngine.Application.version }));
				return;
			}

			// 5. Screens. None is active while the game's loading screen covers everything.
			ScreenManager.Suspended = () => UI.Controls.GameState.Loading;
			Screens.Front.FrontRegistration.RegisterScreens();
			Screens.Start.StartRegistration.RegisterScreens();
			Map.MapRegistration.RegisterScreens();
			Events.EventsRegistration.RegisterScreens();
			Panels.PanelsRegistration.RegisterScreens();
			Screens.Settlement.SettlementRegistration.RegisterScreens();
			Screens.Mod.ModRegistration.RegisterScreens();
			Audio.GameActions.Install();
			Audio.SettlementSounds.Install();
			Main.Log.Log("ScreenManager: " + ScreenManager.Registered.Count + " screens, "
				+ ModInput.Actions.Count + " input actions registered.");

#if DEBUG
			// 6. Dev routes (inert unless the dev server started).
			Dev.DevModuleRoutes.Register();
			Dev.DevGameRoutes.Register();
			// A test hook for the loader's rollback: with this marker in the plugin folder a build
			// that has never started refuses to, as a build with a broken Load would. A generation
			// that has run before still starts, so the rollback to it can be watched.
			if (!_startedBefore && File.Exists(Path.Combine(Main.ModDir, "dev-fail-load")))
				throw new InvalidOperationException("dev-fail-load marker present: failing Load on purpose");
			_startedBefore = true;
#endif
			// The first load of a launch says the mod is there, long before the game's first screen.
			// A reload stays quiet.
			if (ModuleLoader.Generation == 0) Tts.Speak(Loc.T("mod.menu.version", new { name = Main.Name, version = Main.Version }));
			Main.Log.Log("module loaded");
		}

		public void Tick() {
			if (_refused) {
				Stage("speech", Speech.SpeechManager.Flush);
				return;
			}
			if (_bootFocusPending) {
				FocusMode.Set(true);
				// Silent once on: Load has already said the mod is there. Without the host's gate it
				// never comes on, and Set has said why: once is enough.
				if (FocusMode.Active || !InputGate.Installed) _bootFocusPending = false;
			}

			Stage("hitches", Hitches.FrameStart); // first: times the mod's tick, notes a long last frame
			// Each stage is contained: one that throws must not take the others down with it (a bad
			// screen must not silence the keys, and the keys must not stop the screens).
			Stage("localization", Localization.LocTables.Tick); // pick up a game language change
			Stage("focus", FocusMode.Tick);
			Stage("input", ModInput.Tick);
			Stage("loading", Screens.Start.StartRegistration.Tick); // before the screens: the loading line comes first
			Stage("map", Map.MapRegistration.Tick);         // before the screens: a mode the game started is up when the map is read
			Stage("panels", Panels.CellOpen.Tick);
			Stage("combat", Combat.CombatRegistration.Tick);
			Stage("events", Events.EventsRegistration.Tick);
			Stage("screens", ScreenManager.Tick);
			Stage("typeahead", UI.Navigation.TickTypeahead); // typed letters, after dispatch
			Stage("mod", Screens.Mod.ModRegistration.Tick);
			Stage("typed text", TypedText.EndFrame);         // drop characters nothing read this frame
#if DEBUG
			Stage("mute", Speech.SpeechManager.MuteWatch);
			Stage("dev keys", Dev.DevGameRoutes.Tick);       // last: a key queued now is seen by next frame's poll
#endif
			Stage("control sounds", UI.Controls.ControlSounds.Tick);
			Stage("interface sounds", Audio.InterfaceSounds.Tick); // after everything that offers one
			Stage("audio", Audio.Cues.Tick);
			Stage("speech", Speech.SpeechManager.Flush); // last: everything said this frame, as one line
			Stage("hitches end", Hitches.FrameEnd);
		}

		private static void Stage(string what, Action run) {
			try {
#if DEBUG
				if (Dev.AllocMeter.On) {
					if (what == "hitches") Dev.AllocMeter.Frame();
					Dev.AllocMeter.Stage(what, run);
					return;
				}
#endif
				run();
			} catch (Exception e) {
				LogOnce.Error("[tick] " + what, e); // a stage that throws every frame is logged once
			}
		}

		/// <summary>Undo everything Load did, each step guarded so one failure cannot skip the rest,
		/// and leave every static empty so Load can run again.</summary>
		public void Dispose() {
			Step("focus", FocusMode.Reset);
#if DEBUG
			Step("dev routes", Dev.DevModuleRoutes.Unregister);
			Step("dev game routes", Dev.DevGameRoutes.Unregister);
#endif
			Step("mod menu", Screens.Mod.ModRegistration.Dispose);
			Step("start", Screens.Start.StartRegistration.Dispose);
			Step("map", Map.MapRegistration.Dispose);
			Step("panels", Panels.NameEdits.Dispose);
			Step("report", Overview.ReportGraph.Dispose);
			Step("bells", Overview.TownBells.Dispose);
			Step("achievements", Overview.Achievements.Dispose);
			Step("combat", Combat.CombatRegistration.Dispose);
			Step("events", Events.EventsRegistration.Dispose);
			Step("game actions", Audio.GameActions.Dispose);
			Step("settlement sounds", Audio.SettlementSounds.Dispose);
			Step("control sounds", UI.Controls.ControlSounds.Reset);
			Step("interface sounds", Audio.InterfaceSounds.Reset);
			Step("cues", Audio.Cues.Dispose);
			Step("screens", ScreenManager.Reset);
			Step("navigation", UI.Navigation.Reset);
			Step("input", ModInput.Reset);
			Step("settings", Settings.ModSettings.Reset);
			Step("announcer", CoreSettings.Reset);
			Step("speech", Speech.SpeechManager.Shutdown);
			LogOnce.Reset();
		}

		private static void Step(string what, Action undo) {
			try { undo(); } catch (Exception e) { Main.Log?.Error("[dispose] " + what + ": " + e); }
		}
	}
}
