using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarthestSight.UI.Controls {
	/// <summary>A key the game's click handlers read while a click lands: they ask Unity's input
	/// directly whether Shift, Ctrl or Alt is held (ten at a time, all at once).</summary>
	public enum ClickModifier { None, Shift, Control, Alt }

	/// <summary>
	/// Presses the game's live controls with a real pointer click sent through Unity's event
	/// system, so the control's own handlers run: its listeners, its click sounds, its refusals.
	/// This is the mod's only way to activate a game control; a screen never calls the service the
	/// control would have called.
	///
	/// Unity's Button and Toggle act on a left click when shown and interactable. The game's own
	/// clickables (CEToggle, UISelectable, a window's click catcher) implement the pointer
	/// handlers themselves; they get the same click.
	///
	/// <see cref="Left"/> and <see cref="Right"/> answer whether the control could be used, so the
	/// caller can speak the refusal when it could not.
	/// </summary>
	public static class Press {
		/// <summary>Left click. False when the control could not be used (see <see cref="CanPress"/>).</summary>
		public static bool Left(Component control) => Click(control, PointerEventData.InputButton.Left);

		/// <summary>Left click as if the player held Shift, Ctrl or Alt. The game's click handlers
		/// ask Unity's input, at the moment of the click, whether the key is down. For the length of
		/// this click the mod's patch on that input answers yes for this one modifier
		/// (<see cref="Simulates"/>), so the game's own handler takes its modified path. Nothing is
		/// pressed for real.</summary>
		public static bool Left(Component control, ClickModifier modifier) {
			_modifier = modifier;
			try {
				return Left(control);
			} finally {
				_modifier = ClickModifier.None;
			}
		}

		private static ClickModifier _modifier;
		private static UnityEngine.KeyCode _held = UnityEngine.KeyCode.None;

		/// <summary>Run <paramref name="act"/> (a signal pushed to the game) with one key of the
		/// game's answered as held, as the game asks Unity at that moment (its attack-move key, held
		/// through a right-click). Nothing is pressed for real.</summary>
		public static void Holding(UnityEngine.KeyCode key, System.Action act) {
			var before = _held;
			_held = key;
			try {
				act();
			} finally {
				_held = before;
			}
		}

		/// <summary>True for the length of a click sent with a modifier, or of a signal sent with a
		/// key held. The modifier keys are then answered from <see cref="Simulates"/> alone, whatever
		/// keys are really held.</summary>
		public static bool SendingModified => _modifier != ClickModifier.None || _held != UnityEngine.KeyCode.None;

		/// <summary>Whether this key is one of the three modifiers, either side.</summary>
		public static bool IsModifier(KeyCode key) => key == KeyCode.LeftShift || key == KeyCode.RightShift
			|| key == KeyCode.LeftControl || key == KeyCode.RightControl || key == KeyCode.LeftAlt || key == KeyCode.RightAlt;

		/// <summary>Whether this modifier key counts as held right now because the mod is sending a
		/// modified click.</summary>
		public static bool Simulates(KeyCode key) {
			if (_held != KeyCode.None && key == _held) return true;
			switch (_modifier) {
				case ClickModifier.Shift: return key == KeyCode.LeftShift || key == KeyCode.RightShift;
				case ClickModifier.Control: return key == KeyCode.LeftControl || key == KeyCode.RightControl;
				case ClickModifier.Alt: return key == KeyCode.LeftAlt || key == KeyCode.RightAlt;
				default: return false;
			}
		}

		/// <summary>Right click, for controls that have one.</summary>
		public static bool Right(Component control) => Click(control, PointerEventData.InputButton.Right);

		/// <summary>Whether a click would do the control's job now: it exists, is shown and enabled,
		/// nothing above it blocks it, and Unity's interactable chain is open.</summary>
		public static bool CanPress(Component control) {
			if (!CanReceive(control)) return false;
			var ce = control as CEToggle ?? control.GetComponent<CEToggle>();
			if (ce != null) return ce.isActive && !ce.isDisabled;
			var selectable = control as Selectable ?? control.GetComponent<Selectable>();
			return selectable == null || selectable.IsInteractable();
		}

		/// <summary>The enabled state a node over this control says: it can be used, or the game is
		/// not showing it at all. A control the game has just hidden is going away with the next
		/// render and must not be read as "disabled" until then. Use this, not <see cref="CanPress"/>,
		/// for a node's enabled part.</summary>
		public static bool Usable(Component control) => !GraphBuilderControls.Shown(control) || CanPress(control);

		/// <summary>Whether Unity would deliver a click to the control at all: it exists, its object
		/// is shown, the component is enabled, and no CanvasGroup above it has switched interaction
		/// or raycasts off.</summary>
		public static bool CanReceive(Component control) {
			if (control == null || !control.gameObject.activeInHierarchy) return false;
			if (control is Behaviour behaviour && !behaviour.isActiveAndEnabled) return false;
			for (Transform t = control.transform; t != null; t = t.parent) {
				var group = t.GetComponent<CanvasGroup>();
				if (group == null || !group.enabled) continue;
				if (!group.interactable || !group.blocksRaycasts) return false;
				if (group.ignoreParentGroups) break;
			}
			return true;
		}

		/// <summary>Send pointer down, up and click to the control's GameObject. Returns whether the
		/// control could be used. A control that cannot be used gets no click.</summary>
		public static bool Click(Component control, PointerEventData.InputButton button) {
			if (!CanPress(control)) return false;
			var eventSystem = EventSystem.current;
			if (eventSystem == null) return false;

			var target = control.gameObject;
			var data = Pointer(eventSystem, target, button);
			var outer = Pressing;
			Pressing = button;
			try {
				Audio.GameActions.During(() => {
					ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler);
					ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
					ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler);
				});
			} finally {
				Pressing = outer;
			}
			Audio.GameActions.Clicked(control);
			ClearSelection(eventSystem);
			return true;
		}

		/// <summary>The mouse button of the click being sent, for its length; null otherwise. Some
		/// of the game's click handlers also ask Unity whether that button went down this frame
		/// (the build menu's buttons): the map's pointer patch answers yes from this.</summary>
		public static PointerEventData.InputButton? Pressing { get; private set; }

		// Pointer down selects a Selectable, and the game's UI module sends Enter to the selected
		// object later in the same frame. The key that caused this press must not press anything
		// again: not this control, and not one the click handler selected in its place. A text
		// field the click put the caret in keeps its selection.
		private static void ClearSelection(EventSystem eventSystem) {
			if (eventSystem.currentSelectedGameObject != null && !GameState.TypingInField) eventSystem.SetSelectedGameObject(null);
		}

		private static PointerEventData Pointer(EventSystem eventSystem, GameObject target, PointerEventData.InputButton button) {
			return new PointerEventData(eventSystem) {
				button = button,
				clickCount = 1,
				position = ScreenCentre(target),
				pointerPress = target,
				rawPointerPress = target,
				pointerClick = target,
				selectedObject = target,
				eligibleForClick = true,
				pointerCurrentRaycast = new RaycastResult { gameObject = target },
				pointerPressRaycast = new RaycastResult { gameObject = target },
			};
		}

		private static Vector2 ScreenCentre(GameObject target) {
			var rect = target.transform as RectTransform;
			if (rect == null) return Vector2.zero;
			var canvas = target.GetComponentInParent<Canvas>();
			Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
			return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
		}

		// ---- the pointer over a control ----

		/// <summary>Tell an object the pointer has come over it or left it, through Unity's event
		/// system, as the mouse would: the game's highlight and tooltip follow. <paramref name="target"/>
		/// is the control the pointer is on, which may be inside <paramref name="receiver"/>.</summary>
		public static void Hover(GameObject receiver, bool entering, GameObject target = null) {
			var eventSystem = EventSystem.current;
			if (receiver == null || eventSystem == null || !receiver.activeInHierarchy) return;
			if (target == null || !target.activeInHierarchy) target = receiver;
			// Only the pointer's place: a hover selects nothing, as the mouse's does not (selecting
			// some controls opens things, a crop field's year its crop choices).
			var data = new PointerEventData(eventSystem) {
				button = PointerEventData.InputButton.Left,
				position = ScreenCentre(target),
				pointerEnter = target,
				pointerCurrentRaycast = new RaycastResult { gameObject = target },
			};
			if (entering) ExecuteEvents.Execute(receiver, data, ExecuteEvents.pointerEnterHandler);
			else ExecuteEvents.Execute(receiver, data, ExecuteEvents.pointerExitHandler);
		}

		/// <summary>Per frame. Nothing is held in this game yet; kept for the screen manager's tick.</summary>
		public static void Tick() { }

		/// <summary>Let go of anything held. Called on module unload.</summary>
		public static void Release() { }
	}
}
