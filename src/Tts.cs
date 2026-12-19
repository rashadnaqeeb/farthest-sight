namespace FarthestSight {
	/// <summary>
	/// The call-site facade over the speech layer (<see cref="Speech.SpeechManager"/>). Lines go to
	/// the default speech config on the UI queue as output (speech, plus braille where the screen
	/// reader has it). Speech queues by default; pass interrupt only for a line that answers a key
	/// the player just pressed (moving focus, moving a cursor, a command's result). Rich text is
	/// stripped, the dev tap records the line, and mute is honoured, all at the speech layer's
	/// single chokepoint.
	/// </summary>
	public static class Tts {
		/// <summary>The frame of the last line that interrupted: the last answer to a key.</summary>
		public static int LastAnswerFrame { get; private set; } = -1;

		public static void Speak(string text, bool interrupt = false) {
			if (string.IsNullOrEmpty(text)) return;
			if (interrupt) LastAnswerFrame = UnityEngine.Time.frameCount;
			Speech.SpeechManager.Output(text, interrupt);
		}

		public static void Stop() => Speech.SpeechManager.Silence();
	}
}
