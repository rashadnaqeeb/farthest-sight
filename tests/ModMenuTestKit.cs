using System;
using System.Collections.Generic;
using System.Linq;
using FarthestSight.Settings;
using FarthestSight.UI.Graph;

// Stand-ins for what the mod menu's sources reach outside the base library. Each records what the
// real one would have done; none has behaviour of its own.

namespace FarthestSight {
	public sealed class TestLog {
		public void Log(string message) { }
		public void Warning(string message) { }
		public void Error(string message) { }
	}

	public static class Main {
		public static TestLog Log = new TestLog();
	}

	public static class Loc {
		/// <summary>The key, then the values: "mod.value.inherited(5)".</summary>
		public static string T(string key, object args = null)
			=> args == null ? key : key + "(" + string.Join(" ", args.GetType().GetProperties().Select(p => p.GetValue(args))) + ")";
	}

	public static class Tts {
		public static readonly List<string> Spoken = new List<string>();
		public static void Speak(string text, bool interrupt = false) => Spoken.Add((interrupt ? "! " : "") + text);
	}
}

namespace FarthestSight.Localization {
	public static class LocTables {
		public static string TableOf(string key) => null;
		public static string GetOrDefault(string table, string key, string fallback) => key == "known.key" ? "A known string" : fallback;
	}
}

namespace FarthestSight.Settings {
	public sealed class BindingSetting: Setting {
		public BindingSetting(string key) : base(key, key) { }
		public override object BoxedValue => null;
		public override bool IsDefault => true;
		public override void LoadValue(object value) { }
	}
}

namespace FarthestSight.Screens {
	public static class ChoiceSubmenuScreen {
		public static List<string> Options;
		public static int Current;
		public static Action<int> Select;
		public static void Open(string title, List<string> options, int current, Action<int> select) {
			Options = options;
			Current = current;
			Select = select;
		}
	}

	public sealed class TestHost {
		public Mod.ModScreen Child;
		public void PushChild(Mod.ModScreen child) => Child = child;
	}

	public static class ScreenManager {
		public static TestHost Current = new TestHost();
	}
}

namespace FarthestSight.Screens.Mod {
	public abstract class ModScreen {
		public abstract string Key { get; }
		public abstract string ScreenName { get; }
		public virtual void Build(GraphBuilder b) { }
		protected void Close() => ScreenManager.Current.Child = null;
	}

	public static class KeyRebinding {
		public static void TakeBack(IEnumerable<BindingSetting> reset) { }
	}

	public static class KeyBindingNodes {
		public static NodeVtable Row(BindingSetting setting) => null;
	}
}
