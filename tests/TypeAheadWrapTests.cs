using System.Collections.Generic;
using FarthestSight.UI;
using Xunit;

namespace FarthestSight.Tests {
	/// <summary>Stepping through search results says when it goes round, for the wrap sound.</summary>
	public class TypeAheadWrapTests {
		private static readonly string[] Items = { "Farm", "Field Kitchen", "Fishing Hut", "Forager" };

		private static (TypeAheadSearch search, List<int> landed, List<int> wraps) Search(string text) {
			var search = new TypeAheadSearch();
			var landed = new List<int>();
			var wraps = new List<int>();
			search.OnWrapped = () => wraps.Add(landed.Count);
			foreach (char c in text) {
				search.AddChar(c);
				search.Search(Items.Length, i => Items[i], landed.Add);
			}
			return (search, landed, wraps);
		}

		[Fact]
		public void SteppingWithinTheResultsDoesNotWrap() {
			var (search, _, wraps) = Search("f");
			search.NavigateResults(1);
			search.NavigateResults(1);
			Assert.Empty(wraps);
		}

		[Fact]
		public void SteppingPastTheLastResultWraps() {
			var (search, landed, wraps) = Search("f");
			for (int i = 0; i < 3; i++) search.NavigateResults(1);
			Assert.Empty(wraps);
			search.NavigateResults(1);
			Assert.Single(wraps);
			Assert.Equal(0, landed[landed.Count - 1]); // Farm again
		}

		[Fact]
		public void SteppingBackFromTheFirstResultWraps() {
			var (search, landed, wraps) = Search("f");
			search.NavigateResults(-1);
			Assert.Single(wraps);
			Assert.Equal(3, landed[landed.Count - 1]); // Forager
		}

		[Fact]
		public void TheRepeatedLetterWrapsAtTheEnd() {
			var (_, _, wraps) = Search("fffff");
			Assert.Single(wraps);
		}
	}
}
