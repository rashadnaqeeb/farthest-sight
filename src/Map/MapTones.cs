using System;
using System.Collections.Generic;
using FarthestSight.Audio;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The cursor's tones beside its footsteps: the height tone, and the warning for steep ground.
	/// (Unwalkable land has the thud in place of its footstep, <see cref="Footsteps"/>; deep water
	/// has a footstep of its own.)
	///
	/// The height tone is the Songs of Conquest mod's glide: a step to higher ground glides up,
	/// to lower ground down, a semitone for each metre of difference, at most an octave. Level
	/// ground, and a jump rather than a step, play nothing. The steep warning is a short low buzz.
	/// Both are made here, in code, and laid a tenth of a second after the footstep (a lead of
	/// silence in the sound), so the footstep is heard first.
	///
	/// Played through Loadstar's output like the footsteps, else an audio source of the mod's own,
	/// destroyed in <see cref="Dispose"/>. Each has its own setting; the footsteps' volume is theirs.
	/// </summary>
	internal static class MapTones {
		private const string ObjectName = "FarthestSight.MapTones";
		private const int SampleRate = 44100;
		private const float Lead = 0.1f;        // after the footstep
		private const float AfterBuzz = 0.23f;  // the glide after the steep buzz, when both play
		private const int MaxSemitones = 12;

		private static GameObject _object;
		private static AudioSource _height, _warning, _ruler;
		private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

#if DEBUG
		/// <summary>The tones of the last move, for the dev server (the tester cannot hear).</summary>
		public static string LastPlayed { get; private set; }
		private static int _lastFrame;
#endif

		/// <summary>A step of one cell (or one block) from <paramref name="from"/> to
		/// <paramref name="to"/>: the glide for the change in height.</summary>
		public static void Step(Cell from, Cell to) {
			if (!MapSettings.HeightTone || from == null || to == null || !from.Explored || !to.Explored) return;
			try {
				int semitones = Mathf.Clamp(Mathf.RoundToInt(to.Height - from.Height), -MaxSemitones, MaxSemitones);
				if (semitones == 0) return;
				bool late = MapSettings.Warnings && !to.IsWater && to.Steep;
				float lead = late ? AfterBuzz : Lead;
				Play(Cues.HeightTone, "height/" + semitones + (late ? "/late" : ""), () => Glide(semitones, lead), 0.4f, ref _height);
			} catch (Exception e) {
				LogOnce.Error("[tones] height", e);
			}
		}

		/// <summary>Landing on a cell, by any means: the warning for steep ground.</summary>
		public static void Land(Cell cell) {
			if (!MapSettings.Warnings || cell == null || !cell.Explored || cell.IsWater) return;
			try {
				if (cell.Steep) Play(Cues.Warning, "steep", Buzz, 0.35f, ref _warning);
			} catch (Exception e) {
				LogOnce.Error("[tones] warning", e);
			}
		}

		/// <summary>The ruler's click for where the cursor lies to it (<see cref="Map.Ruler.Zone"/>):
		/// with the footstep, not after it, so it stays clear of the height tone.</summary>
		public static void Ruler(int zone) {
			if (zone <= 0) return;
			try {
				switch (zone) {
					case 1: Play(Cues.Ruler, "ruler/near", () => Click(520f, 1), 1.4f, ref _ruler); break;
					case 2: Play(Cues.Ruler, "ruler/line", () => Click(2300f, 1), 1f, ref _ruler); break;
					default: Play(Cues.Ruler, "ruler/cross", () => Click(2300f, 2), 1f, ref _ruler); break;
				}
			} catch (Exception e) {
				LogOnce.Error("[tones] ruler", e);
			}
		}

		private static void Play(ulong id, string key, Func<float[]> make, float level, ref AudioSource source) {
			float gain = level * MapSettings.FootstepVolume / 50f;
#if DEBUG
			LastPlayed = Time.frameCount == _lastFrame && LastPlayed != null ? LastPlayed + " + " + key : key;
			_lastFrame = Time.frameCount;
#endif
			if (Cues.Available) {
				Cues.Fire(id, Cues.Buffer("tones/" + key, () => (make(), 1, SampleRate)), gain, 1f, 0f);
				return;
			}
			if (source == null) source = Create();
			if (!_clips.TryGetValue(key, out var clip)) {
				var samples = make();
				clip = AudioClip.Create(ObjectName + "." + key, samples.Length, 1, SampleRate, false);
				clip.SetData(samples, 0);
				_clips[key] = clip;
			}
			source.Stop();
			source.volume = 1f;
			source.PlayOneShot(clip, gain);
		}

		private static AudioSource Create() {
			if (_object == null) {
				var stale = GameObject.Find(ObjectName);
				if (stale != null) UnityEngine.Object.Destroy(stale);
				_object = new GameObject(ObjectName);
				UnityEngine.Object.DontDestroyOnLoad(_object);
			}
			var source = _object.AddComponent<AudioSource>();
			source.playOnAwake = false;
			source.loop = false;
			source.spatialBlend = 0f;
			source.ignoreListenerPause = true;
			source.bypassEffects = true;
			source.bypassReverbZones = true;
			return source;
		}

		// 250 ms from C5 gliding by the steps, easing out and fading: a sine with two quiet
		// harmonics, 8 ms in and 50 ms out (soc-access, GlideGrain).
		private static float[] Glide(int semitones, float leadSeconds) {
			const float seconds = 0.25f, attack = 0.008f, release = 0.05f, start = 523.25f;
			float end = start * Mathf.Pow(2f, semitones / 12f);
			int lead = (int)(SampleRate * leadSeconds), count = (int)(SampleRate * seconds);
			var samples = new float[lead + count];
			double phase = 0;
			for (int i = 0; i < count; i++) {
				float p = (float)i / count;
				float eased = 1f - (1f - p) * (1f - p);
				float frequency = Mathf.Lerp(start, end, eased);
				phase += 2 * Math.PI * frequency / SampleRate;
				float wave = (float)(Math.Sin(phase) + 0.25 * Math.Sin(2 * phase) + 0.08 * Math.Sin(3 * phase)) / 1.33f;
				float envelope = Mathf.Exp(-2.2f * p) * Edge(i, count, attack, release);
				samples[lead + i] = wave * envelope;
			}
			return samples;
		}

		// 90 ms of a low buzz: 140 Hz with odd harmonics, square-ish, 5 ms in and 20 ms out.
		private static float[] Buzz() {
			const float seconds = 0.09f, frequency = 140f;
			int lead = (int)(SampleRate * Lead), count = (int)(SampleRate * seconds);
			var samples = new float[lead + count];
			for (int i = 0; i < count; i++) {
				double t = (double)i / SampleRate;
				double w = 2 * Math.PI * frequency * t;
				float wave = (float)(Math.Sin(w) + Math.Sin(3 * w) / 3 + Math.Sin(5 * w) / 5) / 1.53f;
				samples[lead + i] = wave * Edge(i, count, 0.005f, 0.02f);
			}
			return samples;
		}

		// Clicks 80 ms apart: a struck note that dies in some 30 ms, with an overtone out of tune
		// with it, as wood has, that dies sooner. A little louder than the footsteps, which play with it.
		private static float[] Click(float frequency, int times) {
			const float seconds = 0.05f, apart = 0.08f;
			int count = (int)(SampleRate * seconds), step = (int)(SampleRate * apart);
			var samples = new float[step * (times - 1) + count];
			for (int click = 0; click < times; click++)
				for (int i = 0; i < count; i++) {
					double t = (double)i / SampleRate, w = 2 * Math.PI * frequency * t;
					double wave = Math.Sin(w) * Math.Exp(-110 * t) + 0.5 * Math.Sin(2.7 * w) * Math.Exp(-260 * t);
					samples[click * step + i] = (float)wave * 0.75f * Edge(i, count, 0.0005f, 0.01f);
				}
			return samples;
		}

		private static float Edge(int i, int count, float attack, float release) {
			int a = Math.Max(1, (int)(SampleRate * attack)), r = Math.Max(1, (int)(SampleRate * release));
			if (i < a) return (float)i / a;
			if (i >= count - r) return (float)(count - 1 - i) / r;
			return 1f;
		}

		internal static void Dispose() {
			foreach (var clip in _clips.Values) if (clip != null) UnityEngine.Object.Destroy(clip);
			_clips.Clear();
			if (_object != null) UnityEngine.Object.Destroy(_object);
			_object = null;
			_height = null;
			_warning = null;
			_ruler = null;
		}
	}
}
