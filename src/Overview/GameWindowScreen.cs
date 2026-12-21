using System;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Overview {
	/// <summary>
	/// One of the game's plain windows that the window manager keeps (the list of
	/// tutorials, the choice of a barn): its name, then everything in it read in order by the generic reader.
	/// Escape presses its close button.
	/// </summary>
	public sealed class GameWindowScreen<T>: ViewScreen<T> where T : UIWindow {
		private readonly string _key;
		private readonly Func<UIWindowManager, T> _window;
		private readonly Func<T, string> _title;
		private readonly Action<ViewReader, GraphBuilder, T> _steer;

		public GameWindowScreen(string key, Func<UIWindowManager, T> window, Func<T, string> title, Action<ViewReader, GraphBuilder, T> steer = null) {
			_key = key;
			_window = window;
			_title = title;
			_steer = steer;
		}

		public override string Key => "window." + _key;
		public override int Layer => Layers.Panel + 30;

		protected override T Locate() {
			if (FfState.Scene != FfState.GameScene) return null;
			var manager = FfState.Manager?.uiManager?.windowManager;
			return manager != null ? _window(manager) : null;
		}

		protected override bool IsShown(T view) => view.isOpen && view.gameObject.activeInHierarchy;

		protected override string Title(T view) => _title(view);

		protected override Component CloseControl(T view) {
			foreach (var button in view.GetComponentsInChildren<Button>(false))
				if (button.name.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0) return button;
			return null;
		}

		protected override void Build(GraphBuilder b, T view) {
			b.BeginStop(_key);
			var reader = new ViewReader(b);
			var close = CloseControl(view);
			if (close != null) reader.Skip(close);
			_steer?.Invoke(reader, b, view);
			reader.Read(view.transform);
		}
	}
}
