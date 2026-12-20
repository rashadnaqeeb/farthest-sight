using System;
using System.Collections.Generic;
using FarthestSight.UI.Graph;
using FarthestSight.UI.Tooltips;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.UI.Controls {
	/// <summary>
	/// One line per control: <c>b.Button(popup.confirmButton)</c> adds the node for a live game
	/// control to the screen being built, with its identity taken from the control.
	///
	/// Every method skips a control that is null or that the game is not showing, so a screen lists
	/// all the controls its view has and each appears only while the game shows it. Each returns the
	/// node, so it can be adjusted in the same line:
	/// <c>b.Button(slot.button).WithValue(() => slot.price.text).WithDetails(Details.Of(slot.good))</c>.
	/// (For a skipped control the returned node is a detached one: adjusting it is harmless.)
	/// </summary>
	public static class GraphBuilderControls {
		/// <summary>Whether the game is showing this object now: it is active, and nothing above it
		/// hides it the other two ways Unity offers, a fully transparent CanvasGroup or a
		/// switched-off Canvas.</summary>
		public static bool Shown(Component control) {
			if (control == null || !control.gameObject.activeInHierarchy) return false;
			if (_building > 0) return Hides(control.transform) == 0;
			// A group that ignores its parents' groups is not faded by them: the game fades its
			// whole HUD out under a window that stands apart from it (the game-over window).
			bool groups = true;
			for (Transform t = control.transform; t != null; t = t.parent) {
				var group = groups ? t.GetComponent<CanvasGroup>() : null;
				if (group != null) {
					if (group.alpha <= 0.01f) return false;
					if (group.ignoreParentGroups) groups = false;
				}
				var canvas = t.GetComponent<Canvas>();
				if (canvas != null && !canvas.enabled) return false;
			}
			return true;
		}

		// While a screen declares itself, nothing changes what is shown, and it asks this of every
		// control and text it has: hundreds that share the same few ancestors. So during a build
		// each object is looked at once, and what it and the objects above it hide is kept until
		// the build ends. Outside a build (a line read when it is spoken) every ask climbs afresh.
		private static int _building;
		private static readonly Dictionary<int, byte> _hides = new Dictionary<int, byte>();
		private const byte CanvasOff = 1, Faded = 2;

		/// <summary>A screen starts declaring itself. Pair with <see cref="EndBuild"/>.</summary>
		internal static void BeginBuild() {
			if (_building++ == 0) _hides.Clear();
		}

		internal static void EndBuild() {
			if (_building > 0 && --_building == 0) _hides.Clear();
		}

		// What hides an object, by itself or from above: the same answer as the climb in Shown.
		private static byte Hides(Transform t) {
			if (t == null) return 0;
			int id = t.GetInstanceID();
			if (_hides.TryGetValue(id, out byte state)) return state;
			byte above = Hides(t.parent);
			state = (byte)(above & CanvasOff);
			var canvas = t.GetComponent<Canvas>();
			if (canvas != null && !canvas.enabled) state |= CanvasOff;
			var group = t.GetComponent<CanvasGroup>();
			if (group == null) state |= (byte)(above & Faded);
			else if (group.alpha <= 0.01f) state |= Faded;
			else if (!group.ignoreParentGroups) state |= (byte)(above & Faded);
			_hides[id] = state;
			return state;
		}

		/// <summary>Whether this one object hides itself and everything under it while active.</summary>
		public static bool HiddenHere(Transform t) {
			var group = t.GetComponent<CanvasGroup>();
			if (group != null && group.alpha <= 0.01f) return true;
			var canvas = t.GetComponent<Canvas>();
			return canvas != null && !canvas.enabled;
		}

		/// <summary>Add a node over a live control, under the control's own identity.</summary>
		public static NodeVtable Add(this GraphBuilder b, Component control, Func<NodeVtable> node) {
			if (!Shown(control)) return Detached();
			NodeVtable made;
			try {
				made = node();
			} catch (Exception e) {
				// One control that cannot be made is left out; the rest of the screen still reads.
				GraphErrors.Report("control node threw: " + e.Message);
				return Detached();
			}
			b.AddItem(ControlNodes.Id(control), made);
			return made;
		}

		// A text asked for at declaration time (to skip an empty line), contained like a spoken part.
		private static string TextNow(Func<string> text) {
			try {
				return text();
			} catch (Exception e) {
				GraphErrors.Report("line text threw: " + e.Message);
				return null;
			}
		}

		private static NodeVtable Detached() => new NodeVtable { Announcements = new List<NodeAnnouncement>() };

		/// <summary>See <see cref="ControlNodes.Button"/>.</summary>
		public static NodeVtable Button(this GraphBuilder b, Component button, Func<string> label = null)
			=> b.Add(button, () => ControlNodes.Button(button, label));

		public static NodeVtable Toggle(this GraphBuilder b, Toggle toggle, Func<string> label = null)
			=> b.Add(toggle, () => ControlNodes.Toggle(toggle, label));

		/// <summary>See <see cref="ControlNodes.Toggle(CEToggle, Func{string})"/>.</summary>
		public static NodeVtable Toggle(this GraphBuilder b, CEToggle toggle, Func<string> label = null)
			=> b.Add(toggle, () => ControlNodes.Toggle(toggle, label));

		/// <summary>A button the view treats as a switch; see <see cref="ControlNodes.Toggle(Component, Func{bool}, Func{string})"/>.</summary>
		public static NodeVtable Toggle(this GraphBuilder b, Component button, Func<bool> isOn, Func<string> label = null)
			=> b.Add(button, () => ControlNodes.Toggle(button, isOn, label));

		/// <summary>See <see cref="ControlNodes.Slider"/>.</summary>
		public static NodeVtable Slider(this GraphBuilder b, Slider slider, Func<string> label = null, Func<string> value = null)
			=> b.Add(slider, () => ControlNodes.Slider(slider, label, value));

		/// <summary>See <see cref="ControlNodes.Stepper"/>. The node's identity is the plus button's.</summary>
		public static NodeVtable Stepper(this GraphBuilder b, Func<string> label, Func<string> value, Component minus, Component plus)
			=> b.Add(plus, () => ControlNodes.Stepper(label, value, minus, plus));

		/// <summary>See <see cref="ControlNodes.Dropdown"/>.</summary>
		public static NodeVtable Dropdown(this GraphBuilder b, TMP_Dropdown dropdown, Func<string> label = null)
			=> b.Add(dropdown, () => ControlNodes.Dropdown(dropdown, label));

		/// <summary>See <see cref="ControlNodes.TextField"/>.</summary>
		public static NodeVtable TextField(this GraphBuilder b, TMP_InputField field, Func<string> label = null)
			=> b.Add(field, () => ControlNodes.TextField(field, label));

		public static NodeVtable Tab(this GraphBuilder b, Component button, Func<bool> selected, Func<string> label = null)
			=> b.Add(button, () => ControlNodes.Tab(button, selected, label));

		/// <summary>A line of text that stands for a game object which is not a control (a slot, a
		/// row), under that object's identity, so focus follows the object. Skipped while the
		/// object is hidden or the text empty. Without <paramref name="text"/> it is every shown
		/// text under the object, joined.</summary>
		public static NodeVtable Line(this GraphBuilder b, Component owner, Func<string> text = null) {
			Func<string> said = text ?? (() => Spoken.Texts(owner));
			var node = GraphNodes.Text(said);
			if (Shown(owner) && !string.IsNullOrWhiteSpace(TextNow(said))) b.AddItem(ControlNodes.Id(owner), node);
			return node;
		}

		/// <summary>A window's close button. Most are a cross with no text and no tooltip, which
		/// nothing would name: those read "Close".</summary>
		public static NodeVtable Close(this GraphBuilder b, Component button)
			=> b.Button(button, () => ControlLabels.Of(button) ?? Loc.T("common.action.close"));

		/// <summary>See <see cref="ControlNodes.Choice"/>.</summary>
		public static NodeVtable Choice(this GraphBuilder b, Component button, Func<bool> selected, Func<string> label = null)
			=> b.Add(button, () => ControlNodes.Choice(button, selected, label));

		/// <summary>The identity of a line over one of the game's texts.</summary>
		public static ControlId TextId(Graphic text) => ControlId.Referenced(text, "text:" + text.GetInstanceID());

		/// <summary>A line of the game's own text (TextMeshPro or Unity's), read live. Skipped while
		/// hidden or empty.</summary>
		public static NodeVtable Text(this GraphBuilder b, Graphic text) {
			// A text of markup alone ("<color=#FFF2CE>") or of punctuation alone (the colon the game
			// draws apart from its label) says nothing.
			if (!Shown(text) || !Says(TextUtil.StripRichText(UiText.Of(text)))) return Detached();
			var node = ControlNodes.Text(text);
			b.AddItem(TextId(text), node);
			return node;
		}

		private static bool Says(string text) {
			if (string.IsNullOrEmpty(text)) return false;
			foreach (char c in text)
				if (char.IsLetterOrDigit(c)) return true;
			return false;
		}

		/// <summary>A line of text the screen composes itself (from the game's models or the mod's
		/// strings), read live. <paramref name="key"/> is its identity on this screen. Skipped while
		/// the text is empty.</summary>
		public static NodeVtable Line(this GraphBuilder b, string key, Func<string> text) {
			if (string.IsNullOrWhiteSpace(TextUtil.StripRichText(TextNow(text)))) return Detached();
			var node = GraphNodes.Text(text);
			b.AddItem(ControlId.Structural(key), node);
			return node;
		}
	}
}
