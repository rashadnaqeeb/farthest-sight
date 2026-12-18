using System;
using System.IO;
using System.Runtime.InteropServices;
using FarthestSight.Modularity;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

[assembly: MelonInfo(typeof(FarthestSight.HostMod), FarthestSight.Main.Name, FarthestSight.Main.Version, "Rashad Naqeeb")]
[assembly: MelonGame("Crate Entertainment", "Farthest Frontier")]

namespace FarthestSight {
	/// <summary>
	/// What the module sees of the host. These statics outlive every module reload.
	/// </summary>
	public static class Main {
		public const string Name = "Farthest Sight";
		public const string Version = "0.1.0";

		public static ModLogger Log;

		/// <summary>The mod's own folder: UserData/FarthestSight beside the game. The module, the
		/// native speech libraries, the string tables, the settings and the dev markers live here.
		/// MelonLoader loads only the host from Mods/.</summary>
		public static string ModDir { get; private set; }

#if DEBUG
		/// <summary>Dev only. While true the speech layer sends nothing to a screen reader or voice;
		/// the dev server's speech tap still records every line. Set from the first frame by the
		/// marker file <c>dev-mute</c> in the mod folder, and by POST /mute.</summary>
		public static bool SpeechMuted;

		/// <summary>Dev only. While true the host holds Unity's master volume at zero.</summary>
		public static bool AudioMuted;

		/// <summary>Dev only. When above zero the host holds the game at this frame rate, with
		/// vsync off: a test rig running in the background should not take the owner's GPU.
		/// Set by the marker file <c>dev-fps</c> (a number) in the mod folder.</summary>
		public static int DevFrameCap;
#endif

		internal static void Init(string modDir, ModLogger log) {
			ModDir = modDir;
			Log = log;
		}
	}

	/// <summary>
	/// The permanent host: the MelonLoader entry. It owns only what can never hot-reload: this
	/// entry, the per-frame <see cref="Ticker"/>, the dev server socket and the
	/// <see cref="ModuleLoader"/>. Every feature lives in the byte-loaded module
	/// (UserData/FarthestSight/module/FarthestSight.Module.dll), which swaps with POST /reload.
	/// Changing host code needs a game restart.
	/// </summary>
	public sealed class HostMod: MelonMod {
		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern bool SetDllDirectory(string lpPathName);

		public override void OnInitializeMelon() {
			var log = new ModLogger(LoggerInstance);
			string modDir = Path.Combine(MelonEnvironment.UserDataDirectory, "FarthestSight");
			Main.Init(modDir, log);

			try {
				Directory.CreateDirectory(modDir);
				// The native speech libraries sit in the mod folder. Put it on the DLL search path
				// before anything P/Invokes them.
				if (!SetDllDirectory(modDir))
					log.Warning("SetDllDirectory failed: " + Marshal.GetLastWin32Error());

#if DEBUG
				// Read before anything can speak or play: a test rig must be silent from the first frame.
				if (File.Exists(Path.Combine(modDir, Dev.DevServer.MuteMarker))) {
					Main.SpeechMuted = true;
					Main.AudioMuted = true;
					AudioListener.volume = 0f;
					log.Log("dev-mute marker found: speech and game audio muted");
				}
				string fpsMarker = Path.Combine(modDir, Dev.DevServer.FpsMarker);
				if (File.Exists(fpsMarker) && int.TryParse(File.ReadAllText(fpsMarker).Trim(), out int cap) && cap > 0) {
					Main.DevFrameCap = cap;
					log.Log("dev-fps marker found: frame rate capped at " + cap);
				}
#endif

				// Before any of the game's code is compiled: see InputGate.
				InputGate.Install(log);
				WineFixes.Install(log);

				// Drive the frame loop from an object of our own that survives scene loads, ordered
				// before the game's scripts, rather than from MelonLoader's OnUpdate.
				var ticker = new GameObject("FarthestSight.Ticker");
				ticker.hideFlags = HideFlags.HideAndDontSave;
				UnityEngine.Object.DontDestroyOnLoad(ticker);
				ticker.AddComponent<Ticker>();

#if DEBUG
				Dev.DevServer.Instance.Start();
#endif

				ModuleLoader.LoadInitial(Path.Combine(modDir, "module", "FarthestSight.Module.dll"));
				log.Log(Main.Name + " " + Main.Version + " host initialized.");
			} catch (Exception e) {
				log.Error("Host initialization failed: " + e);
			}
		}

		public override void OnApplicationQuit() {
			ModuleLoader.Shutdown();
		}

		/// <summary>The per-frame driver. The negative execution order runs it before the game's
		/// scripts each frame, so a key the mod consumes is consumed before the game looks.</summary>
		[DefaultExecutionOrder(-10000)]
		private sealed class Ticker: MonoBehaviour {
#if DEBUG
			private float _volumeBeforeMute = -1f;
#endif

			private void Update() {
#if DEBUG
				if (Main.AudioMuted) {
					if (_volumeBeforeMute < 0f) _volumeBeforeMute = AudioListener.volume > 0f ? AudioListener.volume : 1f;
					AudioListener.volume = 0f;
				} else if (_volumeBeforeMute >= 0f) {
					AudioListener.volume = _volumeBeforeMute;
					_volumeBeforeMute = -1f;
				}
				if (Main.DevFrameCap > 0 && (Application.targetFrameRate != Main.DevFrameCap || QualitySettings.vSyncCount != 0)) {
					QualitySettings.vSyncCount = 0;
					Application.targetFrameRate = Main.DevFrameCap;
				}
				// Apart from the module's tick, so the driver stays usable when no module is loaded.
				try { Dev.DevServer.Instance.Pump(); } catch (Exception e) { Main.Log?.Error("[pump] " + e); }
#endif
				ModuleLoader.Tick();
			}
		}
	}
}
