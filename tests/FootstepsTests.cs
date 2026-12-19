using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace FarthestSight.Tests {
	/// <summary>The footstep sounds and the code that names them agree: every file is played for
	/// something, and every sound the code names has a file. Footsteps.cs reads game types, so it
	/// is checked as text.</summary>
	public class FootstepsTests {
		private static string Repo([CallerFilePath] string here = "") => Path.GetDirectoryName(Path.GetDirectoryName(here));

		private static string[] Files() =>
			Directory.GetFiles(Path.Combine(Repo(), "assets", "sounds", "footsteps"), "*.wav")
				.Select(Path.GetFileNameWithoutExtension).OrderBy(n => n).ToArray();

		private static string[] Named() {
			string code = File.ReadAllText(Path.Combine(Repo(), "src", "Map", "Footsteps.cs"));
			// Every lowercase word in quotes is a sound, but for the folder the sounds live in.
			var folder = new[] { "assets", "sounds", "footsteps" };
			return Regex.Matches(code, "\"([a-z-]+)\"").Cast<Match>()
				.Select(m => m.Groups[1].Value).Where(n => !folder.Contains(n)).Distinct().OrderBy(n => n).ToArray();
		}

		[Fact]
		public void EveryFileIsPlayed() {
			var named = Named();
			Assert.Empty(Files().Where(f => !named.Contains(f)));
		}

		[Fact]
		public void EverySoundHasAFile() {
			var files = Files();
			Assert.Empty(Named().Where(n => !files.Contains(n)));
		}

		[Fact]
		public void EveryFileIsCredited() {
			string credits = File.ReadAllText(Path.Combine(Repo(), "licenses", "SOUNDS.txt"));
			Assert.Empty(Files().Where(f => !credits.Contains(f + ".wav:")));
		}
	}
}
