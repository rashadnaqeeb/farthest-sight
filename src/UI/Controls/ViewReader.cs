using System;
using System.Collections.Generic;
using FarthestSight.UI.Graph;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.UI.Controls {
	/// <summary>
	/// Declares what one game view shows, in the order the view holds it: each shown text as a
	/// line, each shown control as its node. It is what a screen uses for a view that is only texts
	/// and plain controls (a message with buttons, a page of settings), so such a screen needs no
	/// line per control. It reads only the view the screen hands it; nothing here goes looking for
	/// interface the screen did not name.
	///
	/// What it does with what it meets, top to bottom:
	/// - a control of a kind <see cref="ControlNodes"/> knows becomes that node;
	/// - a text that is the name of a control (inside or beside it) is spoken with the control and
	///   not again as a line;
	/// - any other shown, non-empty text becomes a line;
	/// - a button with no name at all (no text, no tooltip) is left out, as are scrollbars and
	///   anything hidden, fully transparent or on a switched-off canvas;
	/// - a progress bar (a slider the player cannot move) is not a control: only the text it
	///   carries is read, as a line.
	///
	/// A screen steers it before <see cref="Read"/>:
	/// - <see cref="Skip"/>: leave an object and everything under it out (the screen declares it
	///   itself, elsewhere or differently);
	/// - <see cref="On{T}"/>: when an object carries the game component T (a slot class, a row
	///   class), call the screen instead and do not read inside it;
	/// - <see cref="At"/>: the same for one particular object;
	/// - <see cref="Use"/>: use the screen's own node for one control;
	/// - <see cref="Headings"/>: the view is made of sections, each from a heading to the next.
	/// </summary>
	public sealed class ViewReader {
		private readonly GraphBuilder _b;
		private readonly HashSet<Transform> _skip = new HashSet<Transform>();
		private readonly HashSet<Graphic> _names = new HashSet<Graphic>();
		private readonly Dictionary<Component, NodeVtable> _own = new Dictionary<Component, NodeVtable>();
		private readonly Dictionary<Transform, Action> _at = new Dictionary<Transform, Action>();
		private readonly List<KeyValuePair<Type, Action<Component>>> _handlers = new List<KeyValuePair<Type, Action<Component>>>();

		private readonly Dictionary<Slider, Graphic> _sliderValues = new Dictionary<Slider, Graphic>();
		private bool _rowValues;  // a slider's row shows its value as a text beside the label

		private Func<Graphic, bool> _isHeading;                       // which texts are headings, or null
		private readonly HashSet<Graphic> _headings = new HashSet<Graphic>(); // every heading met, kept or not
		private readonly List<Graphic> _sections = new List<Graphic>();       // the headings with something under them
		private bool _inSection; // a section's group is open

		public ViewReader(GraphBuilder b) {
			_b = b;
		}

		/// <summary>Leave these objects, and everything under them, out. Nulls are ignored.</summary>
		public ViewReader Skip(params Component[] objects) {
			if (objects != null)
				foreach (var o in objects)
					if (o != null) _skip.Add(o.transform);
			return this;
		}

		/// <summary>The same for plain GameObjects.</summary>
		public ViewReader Skip(params GameObject[] objects) {
			if (objects != null)
				foreach (var o in objects)
					if (o != null) _skip.Add(o.transform);
			return this;
		}

		/// <summary>When the reader meets an object with component <typeparamref name="T"/>, it
		/// calls <paramref name="declare"/> (which adds whatever nodes it wants) and does not read
		/// inside that object. Handlers are tried in the order they were added, before the
		/// reader's own.</summary>
		public ViewReader On<T>(Action<T> declare) where T : Component {
			_handlers.Add(new KeyValuePair<Type, Action<Component>>(typeof(T), c => declare((T)c)));
			_handlerFor.Clear();
			return this;
		}

		/// <summary>When the reader reaches this one object, call <paramref name="declare"/> and do
		/// not read inside it (a row the screen wants as one line, say a label and its value).</summary>
		public ViewReader At(Component place, Action declare) {
			if (place != null && declare != null) _at[place.transform] = declare;
			return this;
		}

		/// <summary>Use this node for this control instead of the reader's own.</summary>
		public ViewReader Use(Component control, NodeVtable node) {
			if (control != null && node != null) _own[control] = node;
			return this;
		}

		/// <summary>Whether the screen gave its own node for this control.</summary>
		public bool Uses(Component control) => control != null && _own.ContainsKey(control);

		/// <summary>The view is made of sections, each running from a heading to the next heading,
		/// whatever objects hold them: <paramref name="isHeading"/> says which texts are headings. A
		/// heading with nothing under it says nothing and is left out. With two or more sections,
		/// each is a group, closed until Right opens it; typing still finds what is inside a closed
		/// one. With one, there is nothing to choose between: its heading names everything instead,
		/// and is no line of its own.</summary>
		public ViewReader Headings(Func<Graphic, bool> isHeading) {
			_isHeading = isHeading;
			return this;
		}

		/// <summary>The view's sliders sit in rows of a label, a value text and the slider: the value
		/// text is spoken as the slider's value ("10 Minutes"), not the slider's number.</summary>
		public ViewReader RowValues() {
			_rowValues = true;
			return this;
		}

		/// <summary>Declare everything shown under <paramref name="root"/>.</summary>
		public void Read(Transform root) {
			if (root == null || !root.gameObject.activeInHierarchy) return;
			CollectNames(root);
			if (_isHeading != null) FindSections(root);
			bool named = _sections.Count == 1;
			if (named) _b.PushList(UiText.Of(_sections[0]));
			Walk(root);
			if (named) _b.PopContext();
			if (_inSection) _b.EndGroup();
			_inSection = false;
		}

		// The headings in reading order, and which of them have something under them before the
		// next: a control, or a text that is not a control's name.
		private void FindSections(Transform root) {
			_headings.Clear();
			_sections.Clear();
			Graphic open = null;
			bool content = false;
			_order.Clear();
			_order.Add(root);
			while (_order.Count > 0) {
				var t = _order[_order.Count - 1];
				_order.RemoveAt(_order.Count - 1);
				if (!t.gameObject.activeSelf || _skip.Contains(t)) continue;
				var text = (Graphic)t.GetComponent<TMP_Text>() ?? t.GetComponent<Text>();
				bool words = text != null && !_names.Contains(text) && GraphBuilderControls.Shown(text) && !string.IsNullOrWhiteSpace(UiText.Of(text));
				if (words && _isHeading(text)) {
					if (open != null && content) _sections.Add(open);
					_headings.Add(text);
					open = text;
					content = false;
				} else if (words || IsControl(t)) {
					content = true;
				}
				for (int i = t.childCount - 1; i >= 0; i--) _order.Add(t.GetChild(i));
			}
			if (open != null && content) _sections.Add(open);
		}

		private readonly List<Transform> _order = new List<Transform>();

		private static bool IsControl(Transform t) {
			if (t.GetComponent<CEToggle>() != null) return true;
			var selectable = t.GetComponent<Selectable>();
			return selectable != null && !(selectable is Scrollbar) && !(selectable is Slider slider && !Movable(slider));
		}

		// A heading met on the walk: with several sections, its group starts here and the last one
		// ends. Never a line of its own.
		private void Heading(Graphic heading) {
			if (_sections.Count < 2 || !_sections.Contains(heading)) return;
			if (_inSection) _b.EndGroup();
			_b.BeginGroup(ControlId.Referenced(heading.transform, "view:section:" + heading.GetInstanceID()),
				// The game's tooltip on a heading says what its section is for.
				GraphNodes.Group(() => UiText.Of(heading), searchInside: true).WithControlDetails(heading));
			_inSection = true;
		}

		// The texts that name a control: spoken with it, so not also as lines. And the objects that
		// hold a control, for the rows that ask.
		private void CollectNames(Transform root) {
			// Only controls the reader declares take a name: a progress bar or a scrollbar must not
			// swallow the heading beside it.
			foreach (var selectable in root.GetComponentsInChildren<Selectable>(false))
				if (!(selectable is Scrollbar) && !(selectable is Slider slider && !Movable(slider))) {
					Name(selectable);
					Hold(selectable.transform, root);
				}
			foreach (var toggle in root.GetComponentsInChildren<CEToggle>(false)) {
				Name(toggle);
				Hold(toggle.transform, root);
			}
			if (!_rowValues) return;
			foreach (var slider in root.GetComponentsInChildren<Slider>(false)) {
				if (!Movable(slider)) continue;
				var value = ControlLabels.ValueBeside(slider);
				if (value == null) continue;
				_sliderValues[slider] = value;
				_names.Add(value);
			}
		}

		private void Name(Component control) {
			var text = ControlLabels.TextOf(control);
			_textOf[control] = text;
			if (text != null) _names.Add(text);
		}

		// The text that names each control, found once a read: a view of hundreds of buttons
		// would otherwise search for each name twice.
		private readonly Dictionary<Component, Graphic> _textOf = new Dictionary<Component, Graphic>();

		// Whether anything names the control: a text, a placeholder or a tooltip.
		private bool Named(Component control) =>
			(_textOf.TryGetValue(control, out var text) && text != null) || !string.IsNullOrWhiteSpace(ControlLabels.Of(control));

		// Every object of the view with a real control on it or under it. A row asks whether it
		// holds one; searching under each row that asks reads a long list many times over.
		private readonly HashSet<Transform> _holders = new HashSet<Transform>();

		private void Hold(Transform control, Transform root) {
			for (var t = control; t != null && _holders.Add(t) && t != root; t = t.parent) { }
		}

		private void Walk(Transform t) {
			if (!t.gameObject.activeSelf || _skip.Contains(t)) return;
			// The object's components are fetched once, for this and for Declare: every ask of the
			// game costs, and a long list has thousands of objects.
			t.GetComponents(_components);
			if (HiddenHere()) return;
			if (_headings.Count > 0) {
				var text = (Graphic)Find<TMP_Text>() ?? Find<Text>();
				if (text != null && _headings.Contains(text)) {
					Heading(text);
					return;
				}
			}
			if (Declare(t)) return;
			int count = t.childCount;
			for (int i = 0; i < count; i++) Walk(t.GetChild(i));
		}

		// GraphBuilderControls.HiddenHere, from the components already fetched.
		private bool HiddenHere() {
			foreach (var component in _components) {
				if (component is CanvasGroup group) {
					if (group.alpha <= 0.01f) return true;
				} else if (component is Canvas canvas && !canvas.enabled) return true;
			}
			return false;
		}

		// One list for every object's components: the walk runs several times a second.
		private readonly List<Component> _components = new List<Component>();

		private T Find<T>() where T : class {
			foreach (var component in _components)
				if (component is T found) return found;
			return null;
		}

		private ITooltipDataProvider SpecialProvider() {
			foreach (var component in _components)
				if (component is ITooltipDataProvider provider && Tooltips.SpecialTooltips.Reads(provider)) return provider;
			return null;
		}

		// Which handler takes each kind of component, or none: a view has thousands of components
		// of a few dozen kinds.
		private readonly Dictionary<Type, int> _handlerFor = new Dictionary<Type, int>();

		private int HandlerFor(Type type) {
			if (_handlerFor.TryGetValue(type, out int at)) return at;
			at = int.MaxValue;
			for (int i = 0; i < _handlers.Count; i++)
				if (_handlers[i].Key.IsAssignableFrom(type)) {
					at = i;
					break;
				}
			_handlerFor[type] = at;
			return at;
		}

		// True when the object was handled as a whole and its children are not to be read.
		private bool Declare(Transform t) {
			if (_at.TryGetValue(t, out var declare)) {
				declare();
				return true;
			}
			if (_handlers.Count > 0) {
				// The first handler, in the order they were added, that any component answers to.
				int first = int.MaxValue;
				Component its = null;
				foreach (var component in _components) {
					if (component == null) continue;
					int at = HandlerFor(component.GetType());
					if (at < first) {
						first = at;
						its = component;
					}
				}
				if (its != null) {
					_handlers[first].Value(its);
					return true;
				}
			}

			// A part with a tooltip of its own and no control inside (an item icon and its count, a
			// need's bar): one line, named by the tooltip where the part shows no words.
			var provider = Find<GenericTooltipDataProvider>() ?? Find<ReroutedTooltipDataProvider>()?.provider;
			if (provider != null && Find<CEToggle>() == null && !HoldsControl(t))
				return TooltipRow(t, provider);

			// An icon with one of the game's tooltips that are a panel of their own (a crop's disease,
			// what a harvest is made of): the tooltip is all it has to say.
			var special = SpecialProvider();
			if (special != null && !HoldsControl(t)) {
				var icon = t;
				_b.Line(icon, () => Spoken.Join(Tooltips.SpecialTooltips.Name(special), Spoken.Texts(icon))).WithControlDetails(icon);
				return true;
			}

			// A label and its value below or beside it ("Capacity:" and "0 / 0"): one line.
			if (LabelAndTip(t)) return true;

			// A row of texts that make one sentence ("0 villager(s) are sick."): one line.
			if (Find<HorizontalLayoutGroup>() != null && TextRow(t)) return true;

			// The game's own toggle (a switch, a tab, one of several choices).
			var ce = Find<CEToggle>();
			if (ce != null) return Add(ce, () => ControlNodes.Toggle(ce));

			var selectable = Find<Selectable>();
			if (selectable != null) {
				switch (selectable) {
					case TMP_InputField field: return Add(field, () => ControlNodes.TextField(field));
					case TMP_Dropdown dropdown: return Add(dropdown, () => ControlNodes.Dropdown(dropdown));
					case Toggle toggle: return Add(toggle, () => ControlNodes.Toggle(toggle));
					case Slider slider:
						// A slider the player cannot move is a progress bar: not a control, but any
						// text it carries ("0/10000") is read as a line like any other.
						if (!Movable(slider)) return false;
						if (_sliderValues.TryGetValue(slider, out var shown))
							return Add(slider, () => ControlNodes.Slider(slider, value: () => UiText.Of(shown)));
						return Add(slider, () => ControlNodes.Slider(slider));
					case Scrollbar _: return true;
					case Button _:
						// A button nothing names is decoration (a click catcher, an icon with no tooltip).
						if (_own.ContainsKey(selectable) || Named(selectable))
							Add(selectable, () => ControlNodes.Button(selectable));
						return true;
					default:
						// Another clickable of the game's (UISelectable and the like): a button when something names it.
						if (_own.ContainsKey(selectable) || Named(selectable))
							Add(selectable, () => ControlNodes.Button(selectable));
						return true;
				}
			}

			var text = (Graphic)Find<TMP_Text>() ?? Find<Text>();
			if (text != null && !_names.Contains(text)) _b.Text(text);
			return false;
		}

		private bool TooltipRow(Transform t, GenericTooltipDataProvider provider) {
			var row = t;
			_b.Line(row, () => {
				string shown = Spoken.Texts(row);
				var (name, value) = Tooltips.TooltipSources.FirstRow(provider);
				// A label with its value only in the tooltip ("Stocked Shelters:").
				if (HasWords(shown)) {
					string label = shown.TrimEnd();
					if (!TextUtil.EndsWithColon(label)) return shown;
					if (value != null) return label + " " + value;
					// Or the value ends the tooltip's heading ("Current Entertainment Value: 4%").
					string heading = TextUtil.StripRichText(name);
					int colon = heading != null ? heading.LastIndexOfAny(new[] { ':', '\uff1a' }) : -1;
					string after = colon > 0 ? heading.Substring(colon + 1).Trim() : null;
					return !string.IsNullOrEmpty(after) && after.Length <= 24 ? label + " " + after : shown;
				}
				return Icon(shown, name, value);
			}).WithValueDetails(provider);
			return true;
		}

		/// <summary>An icon with a tooltip and maybe a number on it, as one text: "24 Bricks".</summary>
		internal static string IconText(Component icon, GenericTooltipDataProvider provider) {
			var (name, value) = Tooltips.TooltipSources.FirstRow(provider);
			return Icon(Spoken.Texts(icon), name, value);
		}

		private static string Icon(string shown, string name, string value) {
			// A number or nothing takes the tooltip's name; an icon alone, whatever its tooltip
			// says first (a warning's reason).
			// The tooltip's name may already hold the number shown ("Health: 250/250").
			if (shown != null && name != null && name.Contains(shown.Trim())) shown = null;
			// A name ending in a colon reads as a label with its value ("Idle: 100%").
			if (name != null && value != null && TextUtil.EndsWithColon(name)) {
				name = name.TrimEnd() + " " + value.Trim();
				value = null;
			}
			string line = Spoken.Join(name, value, shown);
			// A label whose value is a bar beside it says nothing alone ("Food:"): the row reads it.
			return TextUtil.EndsWithColon(line) ? null : line;
		}

		// Two shown parts: a text ending in a colon, then its value, a few texts with no control
		// inside ("Capacity:" over "0 / 0"); and maybe after them an info icon, a tooltip with no
		// words of its own. One line; the value's tooltip, else the icon's, on Space.
		private bool LabelAndTip(Transform t) {
			Transform first = null, second = null, third = null;
			int count = t.childCount;
			if (count < 2) return false;
			for (int i = 0; i < count; i++) {
				var child = t.GetChild(i);
				if (!child.gameObject.activeSelf || _skip.Contains(child)) continue;
				if (first == null) first = child;
				else if (second == null) second = child;
				else if (third == null) third = child;
				else return false;
			}
			if (second == null) return false;
			GenericTooltipDataProvider info = null;
			if (third != null) {
				info = third.GetComponentInChildren<GenericTooltipDataProvider>(false);
				if (info == null || HoldsControl(third) || HasWords(Spoken.Texts(third))) return false;
			}
			var label = first.GetComponent<TMP_Text>();
			if (label == null || _names.Contains(label) || !GraphBuilderControls.Shown(label)) return false;
			string words = UiText.Of(label);
			if (words == null || !TextUtil.EndsWithColon(words)) return false;
			if (HoldsControl(second)) return false;
			// A value, not a panel: one to four texts, none named by a control, none with a tooltip of
			// its own below the value itself.
			UiText.Under(second, _rowTexts);
			int shown = 0;
			foreach (var text in _rowTexts) {
				if (_names.Contains(text)) return false;
				if (GraphBuilderControls.Shown(text) && !string.IsNullOrWhiteSpace(UiText.Of(text))) shown++;
			}
			if (shown < 1 || shown > 4) return false;
			var provider = second.GetComponent<GenericTooltipDataProvider>();
			foreach (var inner in second.GetComponentsInChildren<GenericTooltipDataProvider>(false))
				if (inner != provider) return false;
			var row = t;
			var value = second;
			var node = _b.Line(row, () => {
				// Joined as they read on screen ("0 / 0").
				// A long label is broken over two lines.
				var parts = new List<string> { TextUtil.OneLine(UiText.Of(label))?.TrimEnd() };
				UiText.Under(value, _rowTexts);
				foreach (var text in _rowTexts)
					if (GraphBuilderControls.Shown(text)) {
						string said = UiText.Of(text);
						if (!string.IsNullOrWhiteSpace(said) && !TextUtil.NoValue(said)) parts.Add(said.Trim());
					}
				// "Milking: -": the game has no value to give.
				return parts.Count > 1 ? string.Join(" ", parts) : null;
			});
			if (provider != null) node.WithValueDetails(provider);
			else if (info != null) node.WithValueDetails(info);
			return true;
		}

		// Two or more shown texts side by side and nothing else that speaks: one line, in order,
		// joined as they read on screen.
		private bool TextRow(Transform t) {
			if (HoldsControl(t)) return false;
			UiText.Under(t, _rowTexts);
			int shown = 0;
			foreach (var text in _rowTexts) {
				if (_names.Contains(text)) return false;
				if (LeftOut(text, t) || !GraphBuilderControls.Shown(text) || string.IsNullOrWhiteSpace(UiText.Of(text))) continue;
				// Only a row's own texts, not a panel of rows: each text at most two levels down.
				var up = text.transform;
				for (int depth = 0; up != t; depth++, up = up.parent)
					if (depth >= 2 || up == null) return false;
				shown++;
			}
			if (shown < 2 || shown > 4) return false;
			// A part with its own tooltip inside is read by its tooltip.
			if (t.GetComponentsInChildren<GenericTooltipDataProvider>(false).Length > 0) return false;
			var row = t;
			_b.Line(row, () => {
				UiText.Under(row, _rowTexts);
				var parts = new List<string>();
				foreach (var text in _rowTexts)
					if (!LeftOut(text, row) && GraphBuilderControls.Shown(text)) {
						string said = UiText.Of(text);
						if (!string.IsNullOrWhiteSpace(said) && !TextUtil.NoValue(said)) parts.Add(said.Trim());
					}
				return parts.Count == 0 ? null : string.Join(" ", parts);
			});
			return true;
		}

		// A text the screen left out, itself or by something over it within the row.
		private bool LeftOut(Graphic text, Transform row) {
			if (_skip.Count == 0) return false;
			for (var up = text.transform; up != null && up != row; up = up.parent)
				if (_skip.Contains(up)) return true;
			return false;
		}

		private readonly List<Graphic> _rowTexts = new List<Graphic>();

		// A real control on the part or under it: a progress bar or a scrollbar is none.
		private bool HoldsControl(Transform t) => _holders.Contains(t);

		private static bool HasWords(string text) {
			if (string.IsNullOrEmpty(text)) return false;
			foreach (char c in text)
				if (char.IsLetter(c)) return true;
			return false;
		}

		private static bool Movable(Slider slider) => slider.interactable && slider.handleRect != null;

		private bool Add(Component control, Func<NodeVtable> node) {
			_b.Add(control, () => _own.TryGetValue(control, out var own) ? own : node());
			return true;
		}
	}
}
