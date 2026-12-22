using System;
using System.Collections.Generic;

namespace FarthestSight.Events.Core {
	/// <summary>
	/// Everything between "the game raised an event" and "a line is spoken". No Unity and no game
	/// types, so the rules are unit tested without the game:
	/// <list type="bullet">
	/// <item>An event whose switch is off is dropped when it is raised.</item>
	/// <item>Lines are gathered for <see cref="BatchSeconds"/> from the first one, so things the game
	/// fires together are ordered and collapsed together.</item>
	/// <item>Identical lines of one event become one line with a count ("Villager died x3"); the
	/// first place among them is kept, and every detail that differs.</item>
	/// <item>Lines are ordered by their event's priority, then by arrival.</item>
	/// <item>A line an event with a repeat time spoke that recently, about the same place, is dropped.</item>
	/// <item>A line of something that goes on (<see cref="EventDef.OngoingSeconds"/>) is spoken once in
	/// that time; between, it only renews its line in the history. It is spoken with its detail, how it
	/// stands; when it was spoken not long before, the detail alone. The same words of one event are
	/// spoken once in that time, even about another thing.</item>
	/// </list>
	/// Speech and the history are the two callbacks. The pipeline never interrupts: that is the
	/// caller's speech function, which queues.
	/// </summary>
	public sealed class EventPipeline {
		/// <summary>How long lines are gathered before they are spoken, in seconds.</summary>
		public const double BatchSeconds = 0.25;

		private readonly List<EventLine> _pending = new List<EventLine>();
		private readonly Dictionary<string, double> _spokenAt = new Dictionary<string, double>();
		private double _batchStart;

		/// <summary>The event's switch. Asked when a line is raised.</summary>
		public Func<EventDef, bool> Enabled { get; set; } = _ => true;

		/// <summary>The text of a line that stands for several: text and count.</summary>
		public Func<string, int, string> Repeated { get; set; } = (text, count) => text + " x" + count;

		/// <summary>Speak one line. Must queue, never interrupt.</summary>
		public Action<string> Speak { get; set; }

		/// <summary>Keep one line in the history: its final text and its place.</summary>
		public Action<string, EventPlace?> Record { get; set; }

		/// <summary>Bring the kept line that began with this text up to date: that text, the new line
		/// and its place. Its place in the history stays.</summary>
		public Action<string, string, EventPlace?> Renew { get; set; }

		public int PendingCount => _pending.Count;

		/// <summary>Take a line. <paramref name="now"/> is any clock in seconds that does not stop
		/// with the game's pause. False when the line was dropped (its switch is off).</summary>
		public bool Raise(EventLine line, double now) {
			if (line == null || line.Event == null || string.IsNullOrEmpty(line.Text)) return false;
			if (!Enabled(line.Event)) return false;
			if (_pending.Count == 0) _batchStart = now;
			_pending.Add(line);
			return true;
		}

		/// <summary>Speak what has waited long enough. Call every frame.</summary>
		public void Tick(double now) {
			if (_pending.Count == 0 || now - _batchStart < BatchSeconds) return;
			Flush(now);
		}

		/// <summary>Speak everything that is waiting, now.</summary>
		public void Flush(double now) {
			if (_pending.Count == 0) return;
			var lines = Collapse(_pending);
			_pending.Clear();
			// A stable sort: List.Sort is not, so order by priority and then by position.
			var order = new List<int>(lines.Count);
			for (int i = 0; i < lines.Count; i++) order.Add(i);
			order.Sort((a, b) => {
				int byPriority = lines[a].Event.Priority.CompareTo(lines[b].Event.Priority);
				return byPriority != 0 ? byPriority : a.CompareTo(b);
			});
			Forget(now);
			foreach (int index in order) {
				var line = lines[index];
				if (TooSoon(line, now)) continue;
				bool ongoing = line.Event.OngoingSeconds > 0;
				string text = line.Count > 1 && !ongoing ? Repeated(line.Text, line.Count) : line.Text;
				string kept = string.IsNullOrEmpty(line.Detail) ? text : Sentences(text, line.Detail);
				string said = text;
				if (ongoing) {
					bool known = _spokenAt.TryGetValue(Going(line), out double at);
					if (known && now - at < line.Event.OngoingSeconds) {
						if (!line.Unrecorded) Renew?.Invoke(text, kept, line.Place);
						continue;
					}
					_spokenAt[Going(line)] = now;
					said = known && now - at < 2 * line.Event.OngoingSeconds && !string.IsNullOrEmpty(line.Detail) ? line.Detail : kept;
					// The same words are said once in that time, whatever they are about: the game
					// starts a fight's notification over when it runs out, as a new one.
					string words = line.Event.Key + "\nsaid\n" + said;
					if (_spokenAt.TryGetValue(words, out double saidAt) && now - saidAt < line.Event.OngoingSeconds) {
						if (!line.Unrecorded) Record?.Invoke(kept, line.Place);
						continue;
					}
					if (!line.Silent) _spokenAt[words] = now;
				}
				if (!line.Unrecorded) Record?.Invoke(kept, line.Place);
				if (!line.Silent) Speak?.Invoke(said);
			}
		}

		// The text, then its detail as a sentence after it: no full stop after one that has its own.
		private static string Sentences(string text, string detail) {
			char last = text.Length > 0 ? text[text.Length - 1] : ' ';
			return text + (last == '.' || last == '!' || last == '?' ? " " : ". ") + detail;
		}

		/// <summary>Drop what is waiting to be spoken, unspoken and unkept.</summary>
		public void DropPending() => _pending.Clear();

		/// <summary>Drop what is waiting and what was remembered (the settlement is gone).</summary>
		public void Clear() {
			_pending.Clear();
			_spokenAt.Clear();
		}

		// Identical lines of one event, spoken and kept the same way, become the first of them.
		private static List<EventLine> Collapse(List<EventLine> pending) {
			var result = new List<EventLine>(pending.Count);
			var seen = new Dictionary<string, EventLine>();
			var details = new Dictionary<string, HashSet<string>>();
			foreach (var line in pending) {
				string key = line.Event.Key + "\n" + (line.Silent ? "s" : "") + (line.Unrecorded ? "u" : "") + "\n" + line.Text + "\n" + line.Subject;
				if (seen.TryGetValue(key, out var first)) {
					first.Count += line.Count;
					// Of something that goes on, the last raise is how it stands.
					bool newer = line.Event.OngoingSeconds > 0;
					if (first.Place == null || newer && line.Place != null) first.Place = line.Place;
					if (string.IsNullOrEmpty(first.Detail) || newer && !string.IsNullOrEmpty(line.Detail)) first.Detail = line.Detail;
					// Each its own thing: the history keeps what each says (who died).
					else if (!newer && !string.IsNullOrEmpty(line.Detail) && !details[key].Contains(line.Detail)) first.Detail = Sentences(first.Detail, line.Detail);
					if (!string.IsNullOrEmpty(line.Detail)) details[key].Add(line.Detail);
					continue;
				}
				seen[key] = line;
				details[key] = new HashSet<string> { line.Detail };
				result.Add(line);
			}
			return result;
		}

		// What goes on is one thing wherever it is: a fight moves.
		private static string Going(EventLine line) => line.Event.Key + "\n" + line.Text + "\n" + line.Subject;

		private bool TooSoon(EventLine line, double now) {
			double window = line.Event.RepeatSeconds;
			if (window <= 0) return false;
			// Per place: two camps of one kind running dry are two things, with the same text.
			string key = line.Event.Key + "\n" + line.Text + "\n" + line.Place;
			if (_spokenAt.TryGetValue(key, out double at) && now - at < window) return true;
			_spokenAt[key] = now;
			return false;
		}

		// Remembered lines are only needed for as long as the longest repeat time; an hour is
		// longer than any, and keeps the table from growing for a whole session.
		private void Forget(double now) {
			if (_spokenAt.Count < 256) return;
			var old = new List<string>();
			foreach (var pair in _spokenAt)
				if (now - pair.Value > 3600) old.Add(pair.Key);
			foreach (string key in old) _spokenAt.Remove(key);
		}
	}
}
