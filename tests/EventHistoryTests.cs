using System;
using FarthestSight.Events.Core;
using Xunit;

namespace FarthestSight.Tests {
	/// <summary>The history: where the player is as events arrive and as they step, the places it
	/// keeps, and its cap.</summary>
	public class EventHistoryTests {
		private readonly EventHistory _history = new EventHistory();

		private string Back() { _history.Step(-1); return _history.Current; }
		private string On() { _history.Step(1); return _history.Current; }

		[Fact]
		public void The_first_step_either_way_reads_the_newest_event() {
			_history.Append("one", null);
			_history.Append("two", null);
			Assert.Equal("two", Back());
			Assert.Equal("one", Back());
			_history.Append("three", null);
			Assert.Equal("three", On());
			Assert.Equal("two", Back());
		}

		[Fact]
		public void Stepping_past_either_end_stays_on_the_last_line_that_way() {
			_history.Append("one", null);
			_history.Append("two", null);
			Assert.Equal("two", Back());
			Assert.Equal("two", On());
			Assert.Equal("one", Back());
			Assert.Equal("one", Back());
		}

		[Fact]
		public void The_jump_goes_to_the_line_stepped_to_until_a_new_event_comes() {
			_history.Append("glade", new EventPlace(5, 5));
			_history.Append("fire", new EventPlace(2, 2));
			_history.Append("season", null);
			Assert.Equal(new EventPlace(2, 2), _history.JumpPlace); // the newest with a place
			Back();
			Assert.Null(_history.JumpPlace); // "season"
			Back();
			Back();
			Assert.Equal(new EventPlace(5, 5), _history.JumpPlace);
			Assert.Equal(new EventPlace(5, 5), _history.JumpPlace);
			_history.Append("idle", new EventPlace(7, 7));
			Assert.Equal(new EventPlace(7, 7), _history.JumpPlace);
		}

		[Fact]
		public void An_empty_history_has_no_line_and_no_place() {
			Assert.Null(Back());
			Assert.Null(_history.JumpPlace);
		}

		[Fact]
		public void Only_the_newest_lines_are_kept() {
			for (int i = 0; i <= EventHistory.Capacity; i++) _history.Append("line " + i, new EventPlace(i, 0));
			Assert.Equal(EventHistory.Capacity, _history.Count);
			for (int i = 0; i < EventHistory.Capacity + 5; i++) Back();
			Assert.Equal("line 1", _history.Current);
			Assert.Equal(new EventPlace(1, 0), _history.JumpPlace);
		}

		[Fact]
		public void Reset_empties_it_and_starts_over() {
			_history.Append("one", new EventPlace(1, 1));
			Back();
			_history.Reset();
			Assert.Null(_history.JumpPlace);
			_history.Append("two", null);
			Assert.Equal("two", Back());
		}
	}

	/// <summary>The events' switches in the settings tree.</summary>
}
