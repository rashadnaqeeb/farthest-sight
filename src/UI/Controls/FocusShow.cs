using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarthestSight.UI.Controls {
	/// <summary>
	/// Shows the game where the mod's focus is, as the mouse resting there would, for a sighted
	/// onlooker: the control's own highlight and hover sound, and its list scrolled so that it can
	/// be seen.
	/// </summary>
	public static class FocusShow {
		private static Component _shown;
		private static Component _held;       // a control the pointer stays on while _holding says so
		private static Func<bool> _holding;

		/// <summary>A move the player made, to this control (null for a line with no game object).
		/// The game's hover sound comes with the pointer arriving on the control (<see cref="On"/>);
		/// nothing more to play here yet.</summary>
		public static void Moved(Component to) { }

		/// <summary>The move went round from one end of a list to the other: the mod's wrap sound,
		/// in place of a hover sound (the game has none).</summary>
		public static void Wrapped() => Audio.InterfaceSounds.Wrap();

		// What the pointer is over now: the control and every object it is in, as Unity hovers them
		// for the mouse (a hover reaches the parents too: the town centre's bell toggles, the season
		// bar and others listen on the group around the control). The control first, then upward.
		private static readonly List<GameObject> _hovered = new List<GameObject>();
		private static readonly List<GameObject> _want = new List<GameObject>();

		/// <summary>The game object focus is on now, or null for none. Called every frame.</summary>
		public static void On(Component control) {
			if (ReferenceEquals(control, _shown)) return;
			_shown = control;
			try {
				_want.Clear();
				if (control != null) Chain(control, _want);
				if (_held != null && !ReferenceEquals(_held, control) && Held(_held)) Chain(_held, _want);
				// Left first, then entered, each from the innermost object out, as Unity does.
				foreach (var left in _hovered)
					if (!_want.Contains(left)) Press.Hover(left, entering: false);
				foreach (var entered in _want)
					if (!_hovered.Contains(entered)) Press.Hover(entered, entering: true, control != null ? control.gameObject : entered);
				_hovered.Clear();
				_hovered.AddRange(_want);
				if (control != null) ScrollTo(control);
			} catch (Exception e) {
				Graph.GraphErrors.Report("showing the focus threw: " + e.Message);
			}
		}

		private static void Chain(Component control, List<GameObject> into) {
			for (var t = control.transform; t != null; t = t.parent)
				if (!into.Contains(t.gameObject)) into.Add(t.gameObject);
		}

		/// <summary>Keep the focus shown on a control while a details page opened from it is open.</summary>
		public static void Pin(Component control, Screens.Screen page) { }

		/// <summary>Keep the pointer on a control after focus leaves it, while
		/// <paramref name="holding"/> says so: a window the game shows only while the mouse rests
		/// there (a top bar value's), opened for the player to read.</summary>
		public static void Hold(Component control, Func<bool> holding) {
			_held = control;
			_holding = holding;
		}

		private static bool Held(Component control) {
			if (!ReferenceEquals(control, _held)) return false;
			if (_holding != null && _holding()) return true;
			_held = null;
			_holding = null;
			return false;
		}

		/// <summary>Show the focus again after something took the pointer away.</summary>
		public static void Again() {
			var shown = _shown;
			_shown = null;
			_hovered.Clear();
			On(shown);
		}

		// Move every list the control is in just far enough that the whole control is inside its window.
		private static void ScrollTo(Component control) {
			var target = control.transform as RectTransform;
			if (target == null) return;
			for (var scroll = control.GetComponentInParent<ScrollRect>(); scroll != null;
				scroll = scroll.transform.parent != null ? scroll.transform.parent.GetComponentInParent<ScrollRect>() : null) {
				if (scroll.content == null || !target.IsChildOf(scroll.content)) continue;
				var window = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
				var item = RectTransformUtility.CalculateRelativeRectTransformBounds(window, target);
				Vector2 shift = Vector2.zero;
				if (scroll.vertical) shift.y = Into(item.min.y, item.max.y, window.rect.yMin, window.rect.yMax, keepMax: true);
				if (scroll.horizontal) shift.x = Into(item.min.x, item.max.x, window.rect.xMin, window.rect.xMax, keepMax: false);
				if (shift == Vector2.zero) continue;
				scroll.StopMovement();
				scroll.content.position += window.TransformVector(shift);
			}
		}

		// How far to move a span so it lies inside a window. One longer than the window shows its
		// start: the top (the larger y), or the left (the smaller x).
		private static float Into(float min, float max, float low, float high, bool keepMax) {
			if (max - min > high - low) return keepMax ? high - max : low - min;
			if (max > high) return high - max;
			return min < low ? low - min : 0f;
		}

		/// <summary>Take the highlight and the tooltip off (module Dispose).</summary>
		public static void Reset() => On(null);
	}
}
