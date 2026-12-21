using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FarthestSight.Audio {
	/// <summary>
	/// The mod's own sounds in one folder of assets/sounds: WAV files read on first use and kept,
	/// played through Loadstar's output (<see cref="Cues"/>) on one cue id, so each sound cuts off
	/// the last. When Loadstar has no output they play through an audio source of the mod's own,
	/// also while the game is paused. Credits are in licenses/SOUNDS.txt.
	/// </summary>
	internal sealed class WavSounds {
		private readonly string _folder;
		private readonly ulong _cue;
		private readonly string _objectName;
		private readonly HashSet<string> _missing = new HashSet<string>();
		private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
		private GameObject _object;
		private AudioSource _source;

		public WavSounds(string folder, ulong cue, string objectName) {
			_folder = folder;
			_cue = cue;
			_objectName = objectName;
		}

#if DEBUG
		/// <summary>The sound last played, for the dev server (the rig cannot hear).</summary>
		public string LastPlayed { get; private set; }
#endif

		/// <summary>Play <paramref name="sound"/>.wav at <paramref name="gain"/> (1 as recorded).</summary>
		public void Play(string sound, float gain) {
			if (sound == null) return;
#if DEBUG
			LastPlayed = sound;
#endif
			if (Cues.Available) {
				Cues.Fire(_cue, Buffer(sound), gain, 1f, 0f);
				return;
			}
			if (_source == null) Create();
			_source.Stop();
			// The source's own volume stops at 1; a one-shot's scale goes past it.
			_source.volume = 1f;
			var clip = Clip(sound);
			if (clip != null) _source.PlayOneShot(clip, gain);
		}

		/// <summary>Cut off the sound last played, if it still plays.</summary>
		public void Stop() {
#if DEBUG
			LastPlayed = null;
#endif
			if (Cues.Available) Cues.Stop(_cue);
			else if (_source != null) _source.Stop();
		}

		private AudioClip Clip(string name) {
			if (_clips.TryGetValue(name, out var clip)) return clip;
			var wav = Read(name);
			if (wav == null) return null;
			clip = AudioClip.Create(_objectName + "." + name, wav.Frames, wav.Channels, wav.SampleRate, false);
			clip.SetData(wav.Samples, 0);
			_clips[name] = clip;
			return clip;
		}

		private void Create() {
			// A copy left behind by a module that was not disposed cleanly.
			var stale = GameObject.Find(_objectName);
			if (stale != null) UnityEngine.Object.Destroy(stale);
			_object = new GameObject(_objectName);
			UnityEngine.Object.DontDestroyOnLoad(_object);
			_source = _object.AddComponent<AudioSource>();
			_source.playOnAwake = false;
			_source.loop = false;
			_source.spatialBlend = 0f;
			_source.ignoreListenerPause = true; // also heard while the game is paused
			_source.bypassEffects = true;
			_source.bypassReverbZones = true;
		}

		private uint? Buffer(string name) => Cues.Buffer(_folder + "/" + name, () => {
			var wav = Read(name);
			return wav == null ? (null, 1, 1) : (wav.Samples, wav.Channels, wav.SampleRate);
		});

		// Read once; a file that is missing or unreadable is reported once and then stays silent.
		private WavFile Read(string name) {
			if (_missing.Contains(name)) return null;
			try {
				string path = Path.Combine(Main.ModDir, "assets", "sounds", _folder, name + ".wav");
				return WavFile.Parse(File.ReadAllBytes(path));
			} catch (Exception e) {
				_missing.Add(name);
				Main.Log?.Error("[sounds] " + _folder + "/" + name + ".wav: " + e.Message);
				return null;
			}
		}

		public void Reset() {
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
