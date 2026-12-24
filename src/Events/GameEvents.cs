using System.Collections.Generic;
using FarthestSight.Events.Core;
using UnityEngine;

namespace FarthestSight.Events {
	/// <summary>
	/// What the game tells the player while a settlement runs, on its way to speech and to the
	/// history (the Against the Storm mod's design, <c>docs/devlog.md</c>, phase 5):
	/// - every line is spoken queued, never cutting off what is being said;
	/// - lines that come together are said together, identical ones once with a count;
	/// - every spoken line is kept, the last 200, with the cell it happened at when it has one
	///   (Alt+Up and Alt+Down step through them; Shift+Home moves the map cursor there);
	/// - nothing is said in the first seconds after a settlement loads: the game replays its
	///   standing alerts then, and they are said afterwards as one line, "Alerts: ...".
	///
	/// The game's notifications are spoken whenever the game shows them: its own switches decide
	/// that (<see cref="Blurbs"/>). The mod's own announcements
	/// have switches in its settings (<see cref="Calendar"/>, <see cref="News"/>), all but raids (<see cref="Raids"/>).
	/// </summary>
	internal static class GameEvents {
		// Quiet after a settlement loads, then the alerts gathered meanwhile, as one line.
		private const double QuietSeconds = 3;

		/// <summary>The game's notification feed, spoken as the game shows it.</summary>
		internal static readonly EventDef Notification = new EventDef("notification", "game", "events.notification");

		/// <summary>A fight: the game raises its notification again with every blow, about once a
		/// second in a raid. Said once in half a minute while it goes on, each time with how it stands.</summary>
		internal static readonly EventDef Fight = new EventDef("fight", "game", "events.notification", priority: -5, ongoingSeconds: 30);

		/// <summary>The game's warning that raiders prepare: said before anything with it.</summary>
		internal static readonly EventDef Raid = new EventDef("raid", "game", "events.notification", priority: -10);

		/// <summary>The game's short message after an action ("Not enough gold"). Said once even
		/// when the player repeats the action, as the game shows it once.</summary>
		internal static readonly EventDef Feedback = new EventDef("feedback", "game", "events.notification", repeatSeconds: 2);

		/// <summary>The game's hints at the side of the screen ("Your villagers need firewood").</summary>
		internal static readonly EventDef Hint = new EventDef("hint", "game", "events.notification");

		/// <summary>The guided start's objectives: a task done, a new objective.</summary>
		internal static readonly EventDef Objective = new EventDef("objective", "game", "events.notification");

		private static readonly EventPipeline _pipeline = new EventPipeline();
		private static int _settlement;
		private static double _loadedAt = -1;
		private static readonly List<string> _standing = new List<string>();

		/// <summary>The spoken events of this settlement.</summary>
		internal static readonly EventHistory History = new EventHistory();

		private static double Now => Time.realtimeSinceStartup;

		internal static void Start() {
			_pipeline.Enabled = def => Calendar.Enabled(def) && News.Enabled(def);
			_pipeline.Speak = text => Tts.Speak(text, interrupt: false);
			_pipeline.Record = (text, place) => History.Append(TextUtil.StripRichText(text), place);
			_pipeline.Renew = (start, text, place) => History.Renew(TextUtil.StripRichText(start), TextUtil.StripRichText(text), place);
			_pipeline.Repeated = (text, count) => Loc.T("events.repeated", new { text, count });
		}

		/// <summary>Whether the settlement has only just loaded: lines now are its standing alerts.</summary>
		internal static bool Quiet => _loadedAt < 0 || Now - _loadedAt < QuietSeconds;

		/// <summary>Take a line from the game. <paramref name="detail"/> is kept in the history after
		/// it, unspoken. A <paramref name="silent"/> line goes to the history only: something on the
		/// screen says it already. The <paramref name="subject"/> tells apart things that go on at once
		/// under the same text.</summary>
		internal static void Raise(EventDef def, string text, string detail, EventPlace? place, bool silent = false, string subject = null) {
			if (string.IsNullOrWhiteSpace(text)) return;
			text = TextUtil.StripRichText(text).Trim();
			if (Quiet) {
				if (!_standing.Contains(text)) _standing.Add(text);
				_pipeline.Raise(new EventLine(def, text) { Detail = detail, Place = place, Silent = true }, Now);
				return;
			}
			_pipeline.Raise(new EventLine(def, text) { Detail = detail, Place = place, Silent = silent, Subject = subject }, Now);
		}

		internal static void Tick() {
			var game = FarthestSight.Game.FfState.Manager;
			int id = game != null && Map.SettlementMap.Loaded ? game.GetInstanceID() : 0;
			if (id != _settlement) {
				// A settlement opened or closed: everything starts over.
				_settlement = id;
				_pipeline.Clear();
				History.Reset();
				_standing.Clear();
				Calendar.Reset();
				Raids.Reset();
				News.Reset();
				_loadedAt = id != 0 ? Now : -1;
			}
			News.Tick(_settlement != 0);
			if (_settlement == 0) return;
			Calendar.Tick(Quiet);
			Raids.Tick();
			if (_standing.Count > 0 && !Quiet) {
				var line = new EventLine(Notification, Loc.T("events.standing", new { alerts = string.Join(", ", _standing) })) { Unrecorded = true };
				_standing.Clear();
				_pipeline.Raise(line, Now);
			}
			_pipeline.Tick(Now);
		}

		internal static void Dispose() {
			_pipeline.Clear();
			History.Reset();
			_standing.Clear();
			_settlement = 0;
			_loadedAt = -1;
			Raids.Reset();
		}
	}
}
