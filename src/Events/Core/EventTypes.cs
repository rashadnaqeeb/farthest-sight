using System;

namespace FarthestSight.Events.Core {
	/// <summary>A cell of the settlement map an event happened at: x and y on the mod's
	/// grid (MapGrid). Plain numbers, so the event core needs no Unity type.</summary>
	public readonly struct EventPlace: IEquatable<EventPlace> {
		public readonly int X;
		public readonly int Y;

		public EventPlace(int x, int y) { X = x; Y = y; }

		public bool Equals(EventPlace other) => X == other.X && Y == other.Y;
		public override bool Equals(object obj) => obj is EventPlace other && Equals(other);
		public override int GetHashCode() => X * 397 ^ Y;
		public override string ToString() => X + ", " + Y;
	}

	/// <summary>
	/// One kind of game event the mod announces: its name, where its switch sits in the settings,
	/// and how the pipeline treats it.
	/// </summary>
	public sealed class EventDef {
		/// <summary>The event's name. It is the last part of the saved settings path
		/// (<c>events.&lt;key&gt;</c>), so it does not change once released.</summary>
		public string Key { get; }

		/// <summary>The settings group the switch is listed under.</summary>
		public string Group { get; }

		/// <summary>The string-table key of the switch's name.</summary>
		public string LabelKey { get; }

		/// <summary>Whether the event is announced until the player says otherwise.</summary>
		public bool DefaultOn { get; }

		/// <summary>Order among lines spoken together: lower first. Lines of equal priority keep the
		/// order the game raised them in.</summary>
		public int Priority { get; }

		/// <summary>A line with the same text as one this event spoke less than this many seconds
		/// ago is dropped. Zero repeats freely. For sources that flicker (an alert that goes and
		/// comes back).</summary>
		public double RepeatSeconds { get; }

		/// <summary>For something that goes on, raised over and over while it does (a fight): a line
		/// with the same text as one spoken less than this many seconds ago is not spoken, and brings
		/// that one's line in the history up to date. It has no count: the raises are one thing. Its
		/// detail is spoken with it. Zero for events that are each their own.</summary>
		public double OngoingSeconds { get; }

		public EventDef(string key, string group, string labelKey, bool defaultOn = true, int priority = 0, double repeatSeconds = 0, double ongoingSeconds = 0) {
			Key = key;
			Group = group;
			LabelKey = labelKey;
			DefaultOn = defaultOn;
			Priority = priority;
			RepeatSeconds = repeatSeconds;
			OngoingSeconds = ongoingSeconds;
		}
	}

	/// <summary>One thing that happened, on its way to speech and to the history.</summary>
	public sealed class EventLine {
		public EventDef Event { get; }

		/// <summary>The spoken text, already localized. It can still be changed while the line
		/// waits to be spoken (the game's "paused" notice wrapped around it).</summary>
		public string Text { get; set; }

		/// <summary>More about it, kept in the history after the text and not spoken when it
		/// happens (a news item's tooltip), but for something that goes on.</summary>
		public string Detail { get; set; }

		/// <summary>Which one it is, when several with the same text can go on at once (two raids).</summary>
		public string Subject { get; set; }

		/// <summary>Where it happened, when it has a place.</summary>
		public EventPlace? Place { get; set; }

		/// <summary>Kept in the history without being spoken.</summary>
		public bool Silent { get; set; }

		/// <summary>Spoken without being kept in the history (a summary of lines that are kept one
		/// by one).</summary>
		public bool Unrecorded { get; set; }

		/// <summary>How many identical lines this one stands for.</summary>
		public int Count { get; internal set; } = 1;

		public EventLine(EventDef def, string text) {
			Event = def;
			Text = text;
		}
	}
}
