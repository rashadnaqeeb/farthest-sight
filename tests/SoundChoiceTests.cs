using FarthestSight.Audio;
using Xunit;

namespace FarthestSight.Tests {
	/// <summary>One sound for one key: which of those a key brings is heard.</summary>
	public class SoundChoiceTests {
		private readonly SoundChoice _choice = new SoundChoice();

		// What is heard over some frames, joined.
		private string Heard(int from, int to) {
			string all = "";
			for (int frame = from; frame <= to; frame++) {
				string sound = _choice.Take(frame);
				if (sound != null) all += (all.Length > 0 ? " " : "") + sound;
			}
			return all;
		}

		[Fact]
		public void A_button_alone_is_heard_after_its_wait() {
			_choice.Offer(SoundRank.Control, "button", 10);
			Assert.Equal("", Heard(10, 11));
			Assert.Equal("button", Heard(12, 30));
		}

		[Fact]
		public void The_window_a_button_opens_is_heard_instead() {
			_choice.Offer(SoundRank.Control, "button", 10);
			Assert.Null(_choice.Take(10));
			_choice.Offer(SoundRank.Window, "open", 11);
			Assert.Equal("open", Heard(11, 30));
		}

		[Fact]
		public void A_result_is_heard_at_once_and_drops_what_says_less() {
			_choice.Offer(SoundRank.Control, "button", 10);
			_choice.Offer(SoundRank.Result, "salvage", 10);
			Assert.Equal("salvage", _choice.Take(10));
			_choice.Offer(SoundRank.Window, "close", 13);
			_choice.Offer(SoundRank.Tool, "away", 13);
			Assert.Equal("", Heard(13, 30));
		}

		[Fact]
		public void The_last_result_of_a_frame_is_heard() {
			_choice.Offer(SoundRank.Result, "refused", 10);
			_choice.Offer(SoundRank.Result, "clear", 10);
			Assert.Equal("clear", Heard(10, 30));
		}

		[Fact]
		public void A_step_is_heard_at_once_and_each_repeat_too() {
			for (int frame = 10; frame < 16; frame += 2) {
				_choice.Offer(SoundRank.Control, "up", frame, atOnce: true);
				Assert.Equal("up", _choice.Take(frame));
			}
		}

		[Fact]
		public void A_page_turned_is_heard_once_though_the_tab_and_the_screen_both_say_so() {
			_choice.Offer(SoundRank.Section, "section", 10);
			Assert.Equal("section", Heard(10, 11));
			_choice.Offer(SoundRank.Section, "section", 13);
			Assert.Equal("", Heard(13, 30));
		}

		[Fact]
		public void A_window_opening_on_a_page_is_a_window_opening() {
			_choice.Offer(SoundRank.Window, "open", 10);
			_choice.Offer(SoundRank.Section, "section", 11);
			Assert.Equal("open", Heard(11, 30));
		}

		[Fact]
		public void The_games_own_sound_stands_for_all_but_a_result() {
			_choice.Offer(SoundRank.Control, "button", 10);
			_choice.Heard(10);
			_choice.Offer(SoundRank.Window, "open", 14);
			Assert.Equal("", Heard(10, 30));
			_choice.Heard(40);
			Assert.True(_choice.IsAnswered(SoundRank.Tool, 41));
			_choice.Offer(SoundRank.Result, "refused", 41);
			Assert.Equal("refused", Heard(41, 60));
		}

		[Fact]
		public void The_next_key_is_heard_again() {
			_choice.Heard(10);
			int later = 10 + SoundChoice.AfterGame + 1;
			_choice.Offer(SoundRank.Control, "button", later);
			Assert.Equal("button", Heard(later, later + 5));
		}
	}
}
