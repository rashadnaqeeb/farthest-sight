using System;
using System.Diagnostics;
using FarthestSight.Screens;

namespace FarthestSight {
	/// <summary>
	/// Logs frames that took long, so a player's report of lag can be told apart: a garbage
	/// collection, the mod's own work, or the game's. Each frame the module's tick is timed; when
	/// a frame took over <see cref="Threshold"/> seconds, the next frame notes it. Notes are
	/// gathered and written as one line at most every few seconds: the worst frame, how many
	/// there were, how many had a collection, the most the mod took in one of them, and the
	/// screen. Loading screens make long frames too; those are just counted with the rest.
	///
	/// The mod's larger pieces of work, a key's action and a screen's build, are timed one by one
	/// (<see cref="Start"/> and <see cref="End"/>): a hitch line names the slowest of the frame it
	/// reports, and one that took over <see cref="SlowPiece"/> is logged by itself, hitch or not.
	/// </summary>
	internal static class Hitches {
		private const float Threshold = 0.1f;    // seconds: a stall the player feels, above the rig's 30 a second cap
		private const float WriteEvery = 5f;     // seconds between lines
		private const int MaxLines = 300;        // per session: never a log that grows all night
		private const double SlowPiece = 50;     // milliseconds: one piece of the mod's work the player feels

		private static readonly Stopwatch _tick = new Stopwatch();
		private static double _lastTickMs;
		private static int _lastCollections = -1;

		private static int _count, _withCollection, _lines;
		private static float _worst, _writeAt;
		private static double _worstTickMs;
		private static string _screen;

		// The slowest piece of the mod's work since the last frame began, and the slowest in the
		// frames a line is being gathered for.
		private static string _pieceWhat, _worstPieceWhat;
		private static double _pieceMs, _worstPieceMs;
		private static int _slowLines;

		/// <summary>Begin timing one piece of the mod's work.</summary>
		internal static long Start() => Stopwatch.GetTimestamp();

		/// <summary>End timing a piece begun with <see cref="Start"/>: <paramref name="kind"/> and
		/// <paramref name="name"/> say what it was ("key", the action; "build", the screen). Gives
		/// the time it took, in milliseconds.</summary>
		internal static double End(string kind, string name, long start) {
			double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
			if (ms > _pieceMs) {
				_pieceMs = ms;
				_pieceWhat = kind + " " + name;
			}
			if (ms >= SlowPiece && _slowLines < MaxLines) {
				_slowLines++;
				Main.Log?.Log(string.Format("[slow] {0} {1} took {2:0} ms", kind, name, ms));
			}
#if DEBUG
			Dev.PieceTimes.Add(kind, name, ms);
#endif
			return ms;
		}

		/// <summary>First in the module's tick.</summary>
		public static void FrameStart() {
			int collections = GC.CollectionCount(0);
			float frame = UnityEngine.Time.unscaledDeltaTime;
			bool collected = _lastCollections >= 0 && collections != _lastCollections;
			_lastCollections = collections;
			if (frame > Threshold && _lines < MaxLines) {
				_count++;
				if (collected) _withCollection++;
				if (frame > _worst) {
					_worst = frame;
					_screen = ScreenManager.Current?.Key;
				}
				if (_lastTickMs > _worstTickMs) _worstTickMs = _lastTickMs;
				if (_pieceMs > _worstPieceMs) {
					_worstPieceMs = _pieceMs;
					_worstPieceWhat = _pieceWhat;
				}
			}
			_pieceMs = 0;
			_pieceWhat = null;
			float now = UnityEngine.Time.unscaledTime;
			if (_count > 0 && now >= _writeAt) {
				_lines++;
				Main.Log?.Log(string.Format("[hitch] worst {0:0} ms, {1} frame(s) over {2:0} ms, {3} with a garbage collection, the mod took up to {4:0.0} ms{5}, screen {6}",
					_worst * 1000f, _count, Threshold * 1000f, _withCollection, _worstTickMs,
					_worstPieceWhat != null ? string.Format(" ({0}, {1:0.0} ms)", _worstPieceWhat, _worstPieceMs) : "", _screen ?? "none"));
				_count = _withCollection = 0;
				_worst = 0f;
				_worstTickMs = 0;
				_worstPieceMs = 0;
				_worstPieceWhat = null;
				_screen = null;
				_writeAt = now + WriteEvery;
			}
			_tick.Restart();
		}

		/// <summary>Last in the module's tick.</summary>
		public static void FrameEnd() {
			_tick.Stop();
			_lastTickMs = _tick.Elapsed.TotalMilliseconds;
		}
	}
}
