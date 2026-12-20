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
			return bar != null ? Traverse.Create(bar).Field(Field(_kind.Value)).GetValue() as UIWindow : null;
		}

		protected override bool IsShown(UIWindow view) => view.isOpen && view.gameObject.activeInHierarchy;

		protected override string Title(UIWindow view) => _title;

		protected override void Build(GraphBuilder b, UIWindow view) {
			b.BeginStop("window");
			new ViewReader(b).Read(view.transform);
		}

		// The mouse leaving.
		protected override void Close(UIWindow view) {
			var kind = _kind;
			_kind = null;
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
