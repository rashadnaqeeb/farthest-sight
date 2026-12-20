using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace FarthestSight.Tests {
	/// <summary>The mod's sounds and the code that names them agree: every file is played for
	/// something, and every sound the code names has a file. The code reads game types, so it is
	/// checked as text. Each case is a folder of assets/sounds and the file that plays it.</summary>
	public class SoundFilesTests {
		public static TheoryData<string, string> Folders => new TheoryData<string, string> {
			{ "footsteps", "src/Map/Footsteps.cs" },
			{ "interface", "src/Audio/InterfaceSounds.cs" },
		};

		private static string Repo([CallerFilePath] string here = "") => Path.GetDirectoryName(Path.GetDirectoryName(here));

		private static string[] Files(string folder) =>
			Directory.GetFiles(Path.Combine(Repo(), "assets", "sounds", folder), "*.wav")
				.Select(Path.GetFileNameWithoutExtension).OrderBy(n => n).ToArray();

		private static string[] Named(string folder, string source) {
			string code = File.ReadAllText(Path.Combine(Repo(), source));
			// Every lowercase word in quotes is a sound, but for the folder the sounds live in.
			var skip = new[] { "assets", "sounds", folder };
			return Regex.Matches(code, "\"([a-z-]+)\"").Cast<Match>()
				.Select(m => m.Groups[1].Value).Where(n => !skip.Contains(n)).Distinct().OrderBy(n => n).ToArray();
		}

		[Theory, MemberData(nameof(Folders))]
		public void EveryFileIsPlayed(string folder, string source) {
			var named = Named(folder, source);
			Assert.Empty(Files(folder).Where(f => !named.Contains(f)));
		}

		[Theory, MemberData(nameof(Folders))]
		public void EverySoundHasAFile(string folder, string source) {
			var files = Files(folder);
			Assert.Empty(Named(folder, source).Where(n => !files.Contains(n)));
		}

		[Theory, MemberData(nameof(Folders))]
		public void EveryFileIsCredited(string folder, string source) {
			string credits = File.ReadAllText(Path.Combine(Repo(), "licenses", "SOUNDS.txt"));
			Assert.Empty(Files(folder).Where(f => !credits.Contains(f + ".wav:")));
		}
	}
}
