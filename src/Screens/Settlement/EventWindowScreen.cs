using System;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using TMPro;
using UnityEngine;

namespace FarthestSight.Screens.Settlement {
	/// <summary>
	/// One of the game's event windows, which the window manager keeps one of each: immigrants at
	/// the gate, a ransom demand, a relic dug up, raiders defeated, salvage found, a raid warning.
	/// Each has a title and a text, then its buttons and whatever else the game put in it (the loot
	/// of a defeated party). The title is the screen's name; the rest is read in order.
	///
	/// Escape presses the window's one acknowledging button (OK). A window that asks a question has
	/// none: the player answers it.
	/// </summary>
	public sealed class EventWindowScreen<T>: ViewScreen<T> where T : UIWindow {
		private readonly string _key;
		private readonly Func<UIWindowManager, T> _window;
		private readonly Func<T, TMP_Text> _title;
		private readonly Func<T, Component> _ok;
		private readonly Action<ViewReader, GraphBuilder, T> _read;
		private readonly int _settle;
		private int _openedAt = -1;

		/// <param name="settle">Frames to wait after the window opens before it is read: for a
		/// window whose text the game corrects on its first update after opening.</param>
		public EventWindowScreen(string key, Func<UIWindowManager, T> window, Func<T, TMP_Text> title, Func<T, Component> ok = null,
			Action<ViewReader, GraphBuilder, T> read = null, int settle = 0) {
			_key = key;
			_window = window;
			_title = title;
			_ok = ok;
			_read = read ?? ((reader, b, view) => reader.Read(view.transform));
			_settle = settle;
		}

		public override string Key => "settlement.event." + _key;
		public override int Layer => Layers.Popup - 10; // under the game's menu, which can open over it

		protected override T Locate() {
			if (Game.FfState.Scene != Game.FfState.GameScene) return null;
			var manager = Game.FfState.Manager?.uiManager?.windowManager;
			return manager != null ? _window(manager) : null;
		}

		protected override bool IsShown(T view) {
			if (!view.isOpen || !view.gameObject.activeInHierarchy) {
				_openedAt = -1;
				return false;
			}
			if (_openedAt < 0) _openedAt = Time.frameCount;
			return Time.frameCount - _openedAt >= _settle;
		}

		protected override string Title(T view) => UiText.Of(_title(view));

		protected override Component CloseControl(T view) => _ok?.Invoke(view);

		// The OK button is one of the window's own buttons, read in its place.
		protected override bool ClosesApart(T view, Component close) => false;

		protected override void Build(GraphBuilder b, T view) {
			b.BeginStop(_key);
			var reader = new ViewReader(b).Skip(_title(view));
			_read(reader, b, view);
		}
	}
}
