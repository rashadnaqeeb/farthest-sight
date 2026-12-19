using System;
using System.Collections.Generic;
using System.IO;
using FarthestSight.Audio;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// A short sound for the cell the cursor lands on: what stands on it if anything, else the
	/// ground or the water. Fog has its own sound. On by default; the map settings switch it off
	/// and set its volume.
	///
	/// The sounds are WAV files in assets/sounds/footsteps, read on first use and kept, and played
	/// through Loadstar's output (<see cref="Cues"/>): Unity's mixer is tens of milliseconds late.
	/// When Loadstar has no output they play through an audio source of the mod's own, also while
	/// the game is paused. Each step cuts off the last. Credits are in licenses/SOUNDS.txt.
	/// </summary>
	internal static class Footsteps {
		private const string ObjectName = "FarthestSight.Footsteps";

		private static readonly HashSet<string> _missing = new HashSet<string>();
		private static GameObject _object;
		private static AudioSource _source;
		private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

#if DEBUG
		/// <summary>The sound last played, for the dev server (the tester cannot hear).</summary>
		public static string LastPlayed { get; private set; }
#endif

		/// <summary>The sound of a cell. Null with no cell.</summary>
		public static string Of(Cell cell) {
			if (cell == null) return null;
			if (!cell.Explored) return "fog";
			// Land no one can walk on: the warning thud in place of a footstep.
			if (MapSettings.Warnings && !cell.Walkable && !cell.IsWater) return "impassable";
			foreach (var building in cell.Buildings) {
				if (building is BridgeBuilding) return "bridge";
				if (building is SplineRoadBuilding) return "road";
				return "building";
			}
			if (cell.Road != null) return "road";
			if (cell.Sites.Count > 0) return "construction-site";
			if (cell.Den != null) return "nest";
			if (cell.Tree != null) return "tree-wood";
			foreach (var thing in cell.Things) {
				switch (thing) {
					case StoneResource _: return "tree-stone";
					case StonePitResource _:
					case SandPitResource _:
					case ClayPitResource _: return "clay";
					case ForageableResource forage: return forage.CompareTag("ForagingResource") ? "nest" : "bush";
				}
			}
			switch (cell.Ground) {
				case Ground.Water: return "water";
				case Ground.ShallowWater: return "shallow-water";
				case Ground.River: return "river";
				case Ground.Sand: return "sand";
				case Ground.Rock: return "stone";
				default: return "grass";
			}
		}

		/// <summary>The step onto a cell.</summary>
		public static void Step(Cell cell) {
			if (!MapSettings.Footsteps || cell == null) return;
			try {
				Play(Of(cell));
			} catch (Exception e) {
				LogOnce.Error("[footsteps]", e);
			}
		}

		/// <summary>The bump at the edge of the map.</summary>
		public static void Edge() {
			if (!MapSettings.Footsteps) return;
			try {
				Play("impassable");
			} catch (Exception e) {
				LogOnce.Error("[footsteps]", e);
			}
		}

		private static void Play(string sound) {
			if (sound == null) return;
			float gain = MapSettings.FootstepVolume / 50f;
#if DEBUG
			LastPlayed = sound;
#endif
			if (Cues.Available) {
				Cues.Fire(Cues.Footstep, Buffer(sound), gain, 1f, 0f);
				return;
			}
			if (_source == null) Create();
			_source.Stop();
			// The source's own volume stops at 1; a one-shot's scale goes past it, so the slider's
			// top half can make the sounds louder than the files.
			_source.volume = 1f;
			var clip = Clip(sound);
			if (clip != null) _source.PlayOneShot(clip, gain);
		}

		private static AudioClip Clip(string name) {
			if (_clips.TryGetValue(name, out var clip)) return clip;
			var wav = Read(name);
			if (wav == null) return null;
			clip = AudioClip.Create(ObjectName + "." + name, wav.Frames, wav.Channels, wav.SampleRate, false);
			clip.SetData(wav.Samples, 0);
			_clips[name] = clip;
			return clip;
		}

		private static void Create() {
			// A copy left behind by a module that was not disposed cleanly.
			var stale = GameObject.Find(ObjectName);
			if (stale != null) UnityEngine.Object.Destroy(stale);
			_object = new GameObject(ObjectName);
			UnityEngine.Object.DontDestroyOnLoad(_object);
			_source = _object.AddComponent<AudioSource>();
			_source.playOnAwake = false;
			_source.loop = false;
			_source.spatialBlend = 0f;
			_source.ignoreListenerPause = true; // also heard while the game is paused
			_source.bypassEffects = true;
			_source.bypassReverbZones = true;
		}

		private static uint? Buffer(string name) => Cues.Buffer("footsteps/" + name, () => {
			var wav = Read(name);
			return wav == null ? (null, 1, 1) : (wav.Samples, wav.Channels, wav.SampleRate);
		});

		// Read once; a file that is missing or unreadable is reported once and then stays silent.
		private static WavFile Read(string name) {
			if (_missing.Contains(name)) return null;
			try {
				string path = Path.Combine(Main.ModDir, "assets", "sounds", "footsteps", name + ".wav");
				return WavFile.Parse(File.ReadAllBytes(path));
			} catch (Exception e) {
				_missing.Add(name);
				Main.Log?.Error("[footsteps] " + name + ".wav: " + e.Message);
				return null;
			}
		}

		public static void Reset() {
			if (_object != null) UnityEngine.Object.Destroy(_object);
			foreach (var clip in _clips.Values)
				if (clip != null) UnityEngine.Object.Destroy(clip);
			_clips.Clear();
			_object = null;
			_source = null;
			_missing.Clear();
#if DEBUG
			LastPlayed = null;
#endif
		}
	}
}
