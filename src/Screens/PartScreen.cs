using System;
using System.Collections.Generic;
using FarthestSight.UI;
using FarthestSight.UI.Graph;

namespace FarthestSight.Screens {
	/// <summary>
	/// A part of the game's interface read on its own, as a CHILD SCREEN of the one that opened it
	/// (<see cref="Screen.PushChild"/>): a box tool's filters, the combat settings popup. It has the
	/// keyboard while open. Escape closes it; it closes itself when the game's part goes away.
	/// </summary>
	public sealed class PartScreen: Screen {
		private readonly string _title;
		private readonly Func<bool> _shown;
		private readonly Action<GraphBuilder> _build;
		private readonly Action _onClose;

		private PartScreen(string title, Func<bool> shown, Action<GraphBuilder> build, Action onClose) {
			_title = title;
			_shown = shown;
			_build = build;
			_onClose = onClose;
		}

		/// <summary>Open the part over the focused screen. <paramref name="shown"/> says whether the
		/// game still shows it, <paramref name="build"/> declares it fresh on every render, and
		/// <paramref name="onClose"/>, when given, puts the game's part away after Escape.</summary>
		public static void Open(string title, Func<bool> shown, Action<GraphBuilder> build, Action onClose = null) =>
			ScreenManager.Current?.PushChild(new PartScreen(title, shown, build, onClose));

		public override string Key => "overlay.part";
		public override string ScreenName => _title;
		public override bool IsActive() => false; // never polled: only ever a child screen

		public override IEnumerable<ElementAction> GetActions() {
			yield return new ElementAction(ActionIds.Back, () => {
				ParentScreen?.RemoveChild(this);
				_onClose?.Invoke();
			});
		}

		public override void Build(GraphBuilder b) {
			if (_shown()) _build(b);
		}

		public override void OnUpdate() {
			if (!_shown()) ParentScreen?.RemoveChild(this);
		}
	}
}
