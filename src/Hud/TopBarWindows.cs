using System;
using FarthestSight.Screens;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using HarmonyLib;
using UnityEngine;

namespace FarthestSight.Hud {
	/// <summary>
	/// The small windows the game shows while the mouse rests on a top bar value: food stores by
	/// kind, the sick and bedridden, knowledge, happiness. Space on the value's HUD line opens it as
	/// the mouse resting there does (<c>UITopBar</c>'s pointer enter); the generic reader reads it,
	/// and Escape does what the mouse leaving does.
	/// </summary>
	internal sealed class TopBarWindowScreen: ViewScreen<UIWindow> {
		/// <summary>The four windows: the top bar's field for each, and its pointer handlers.</summary>
		internal enum Kind { Food, Health, Knowledge, Happiness }

		private static Kind? _kind;      // the window the player asked for, until closed
		private static bool _wasOpen;    // that window has been seen open since it was asked for
		private static string _title;

		private static UITopBar Bar => TopBar.Bar;

		private static string Field(Kind kind) {
			switch (kind) {
				case Kind.Food: return "foodWindow";
				case Kind.Health: return "townHealthWindow";
				case Kind.Knowledge: return "kpWindow";
				default: return "happinessWindow";
			}
		}

		/// <summary>Space on a top bar line: the mouse arriving on its value. The line's own words
		/// name the window.</summary>
		internal static Action Opener(Kind kind, Func<string> title, Component owner = null) => () => {
			var bar = Bar;
			if (bar == null) return;
			_kind = kind;
			_wasOpen = false;
			_title = title?.Invoke();
			// The mod's pointer rests on the value while focus is on its line: leaving the line for
			// the window must not take it away, or the game closes the window again.
			if (owner != null) FocusShow.Hold(owner, () => _kind == kind);
			// What the game's pointer enter does once its short wait is over (UITopBar.ShowFoodWindow
			// and the rest). Without the wait: the mod's own hover of the line would cancel it.
			switch (kind) {
				case Kind.Food: bar.showingFoodWindow = true; bar.foodWindow.Open(); break;
				case Kind.Health:
					bar.showingTownHealthWindow = true;
					(bar.townHealthWindow as UITownHealthQuickView)?.UpdateStats();
					bar.townHealthWindow.Open();
					break;
				case Kind.Knowledge: bar.showingKpWindow = true; bar.kpWindow.Open(); break;
				default: bar.showingHappinessWindow = true; bar.happinessWindow.Open(); break;
			}
		};

		public override string Key => "hud.topbar.window";
		public override int Layer => Layers.Panel + 5;

		protected override UIWindow Locate() => null;

		protected override UIWindow Resolve() {
			if (_kind == null) return null;
			var bar = Bar;
			var window = bar != null ? Traverse.Create(bar).Field(Field(_kind.Value)).GetValue() as UIWindow : null;
			if (window == null) return null;
			if (IsShown(window)) _wasOpen = true;
			else if (_wasOpen) {
				// The game closed it (another window on its layer opened): the mouse has left, and
				// the next time the game shows it on a hover is not the player's asking.
				Leave(window);
				return null;
			}
			return window;
		}

		protected override bool IsShown(UIWindow view) => view.isOpen && view.gameObject.activeInHierarchy;

		protected override string Title(UIWindow view) => _title;

		protected override void Build(GraphBuilder b, UIWindow view) {
			b.BeginStop("window");
			var reader = new ViewReader(b);
			// The window's title repeats the screen's name, which is the line it was opened from.
			foreach (var text in view.GetComponentsInChildren<TMPro.TMP_Text>(false))
				if (text.name == "Food Stores Title Text" || text.name == "KP Title Text" || text.name == "Happiness Title") reader.Skip(text);
			reader.Headings(text => text.name == "Category Title");
			// The diseases about, and those that threaten: headings over the lines after them.
			bool headed = false;
			foreach (var text in view.GetComponentsInChildren<TMPro.TMP_Text>(false)) {
				if (text.name != "Active Diseases Title" && text.name != "Disease Risks Title") continue;
				reader.At(text, () => {
					if (headed) b.PopContext();
					headed = true;
					b.SetRegion(text.name).PushContext(UiText.Of(text), positions: false);
				});
			}
			reader.Read(view.transform);
			if (headed) b.PopContext().SetRegion(null);
		}

		// The mouse leaving.
		protected override void Close(UIWindow view) => Leave(view);

		private static void Leave(UIWindow view) {
			var kind = _kind;
			_kind = null;
			_wasOpen = false;
			var bar = Bar;
			if (bar == null || kind == null) { view.Close(); return; }
			switch (kind.Value) {
				case Kind.Food: bar.OnFoodPointerExit(); break;
				case Kind.Health: bar.OnTownHealthPointerExit(); break;
				case Kind.Knowledge: bar.OnKpPointerExit(); break;
				default: bar.OnHappinessPointerExit(); break;
			}
		}
	}
}
