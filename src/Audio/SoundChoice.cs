namespace FarthestSight.Audio {
	/// <summary>What a sound answers, from the least said about the key to the most. The higher
	/// one is heard when a key brings several.</summary>
	internal enum SoundRank {
		/// <summary>The control itself: a button, a switch, a step.</summary>
		Control,
		/// <summary>A page turned. Said by the tab pressed and again by the screen it turned, and part of
		/// a window's opening: one sound.</summary>
		Section,
		/// <summary>A window opened or closed.</summary>
		Window,
		/// <summary>A map tool taken up or put away.</summary>
		Tool,
		/// <summary>What came of it: marked, refused, sold.</summary>
		Result,
	}

	/// <summary>
	/// One sound for one key. A key often does several things over a few frames: the button is
	/// pressed, the window it opens is there a frame later, and the tool a frame after that. Each
	/// offers its sound here; one that says less waits a moment for one that says more, and what
	/// says less than a sound just heard is dropped. The game's own sounds count as heard
	/// (<see cref="Heard"/>): they stand for everything but a result.
	///
	/// Pure, so the tests can run it: the frame is passed in.
	/// </summary>
	internal sealed class SoundChoice {
		// How long a heard sound stands for the lesser ones that come after it, in frames. The
		// game's longer: the panel of a thing just selected takes a few frames to come up.
		internal const int AfterOwn = 6, AfterGame = 8;

		private string _pending;
		private SoundRank _rank;
		private int _due;

		private SoundRank _below;    // what ranks below this is answered already...
		private int _until = -1;     // ...up to this frame

		/// <summary>How long a sound of a rank waits for a better one.</summary>
		private static int Wait(SoundRank rank) =>
			rank == SoundRank.Control ? 2 : rank == SoundRank.Result ? 0 : 1;

		/// <summary>Offer a sound. <paramref name="atOnce"/>: it need not wait (a step of a value,
		/// which opens nothing).</summary>
		public void Offer(SoundRank rank, string sound, int frame, bool atOnce = false) {
			if (frame <= _until && rank < _below) return;
			int due = frame + (atOnce ? 0 : Wait(rank));
			if (_pending != null) {
				if (rank < _rank) return;
				if (due > _due) due = _due;
			}
			_pending = sound;
			_rank = rank;
			_due = due;
		}

		/// <summary>The game has just made a sound of its own for this.</summary>
		public void Heard(int frame) {
			if (_pending != null && _rank < SoundRank.Result) _pending = null;
			Answered(SoundRank.Result, frame + AfterGame);
		}

		/// <summary>Whether the game's own sound, or a better one of the mod's, stands for this
		/// rank now.</summary>
		public bool IsAnswered(SoundRank rank, int frame) => frame <= _until && rank < _below;

		/// <summary>Once a frame: the sound to play now, or null.</summary>
		public string Take(int frame) {
			if (_pending == null || frame < _due) return null;
			string sound = _pending;
			_pending = null;
			Answered(_rank == SoundRank.Section ? SoundRank.Window : _rank, frame + AfterOwn);
			return sound;
		}

		private void Answered(SoundRank below, int until) {
			if (_until >= until && _below > below) return;
			_below = below;
			_until = until;
		}

		public void Reset() {
			_pending = null;
			_until = -1;
		}
	}
}
