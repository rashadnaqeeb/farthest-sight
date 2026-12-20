using UnityEngine.InputSystem;

namespace FarthestSight.Input {
	/// <summary>
	/// The Global and UI actions: the keys every menu shares, and the few that work everywhere.
	/// Areas register their own categories' actions from their registration classes.
	/// </summary>
	internal static class CoreInput {
		public static void Register() {
			KeyTaps.Listen();
			// ---- Global: always live ----
#if DEBUG
			// A developer's way out, with no key: the dev server's input route sends it
			// (`ff.py input speech.reset`).
			ModInput.Register("speech.reset", "common.bind.speech.reset", InputCategory.Global, Speech.SpeechManager.ResetToAutomatic)
				.Fixed();
#endif
			// Handled by ModRegistration.
			ModInput.Register("mod.menu", "common.bind.mod.menu", InputCategory.Global)
				.AddBinding(Key.M, ctrl: true);
			// Handled by ModRegistration: lists the keys live right now. The character, wherever the
			// keyboard layout has it.
			ModInput.Register("help.keys", "common.bind.help.keys", InputCategory.Global)
				.AddBinding(new CharBinding('?'));

			// ---- UI: menu navigation, dispatched into the active navigator ----
			ModInput.Register("ui.up", "common.bind.ui.arrows", InputCategory.UI).Fixed().AddBinding(Key.UpArrow).Repeating();
			ModInput.Register("ui.down", "common.bind.ui.arrows", InputCategory.UI).Fixed().AddBinding(Key.DownArrow).Repeating();
			// Left and Right also change the value of a focused control that has one (a slider, a
			// number with plus and minus buttons), before any navigation. With Shift it is a large
			// step. With Ctrl it is the same step with Ctrl held: where the step clicks one of the
			// game's buttons, the game sees Ctrl and applies its own "by five".
			ModInput.Register("ui.left", "common.bind.ui.arrows", InputCategory.UI).Fixed()
				.AddBinding(Key.LeftArrow).AddBinding(Key.LeftArrow, shift: true).AddBinding(Key.LeftArrow, ctrl: true).Repeating();
			ModInput.Register("ui.right", "common.bind.ui.arrows", InputCategory.UI).Fixed()
				.AddBinding(Key.RightArrow).AddBinding(Key.RightArrow, shift: true).AddBinding(Key.RightArrow, ctrl: true).Repeating();
			ModInput.Register("ui.next", "common.bind.ui.parts", InputCategory.UI).Fixed().AddBinding(Key.Tab).Repeating();
			ModInput.Register("ui.prev", "common.bind.ui.parts", InputCategory.UI).Fixed().AddBinding(Key.Tab, shift: true).Repeating();
			// Enter presses the focused control (the left click) and flips a toggle.
			// With Shift or Ctrl held it is the same press: the game reads the held modifier itself
			// at the moment of the click (Shift and click a worker slot assigns all, Ctrl and click a
			// recipe limit steps by five), so the mod only has to let the key through.
			ModInput.Register("ui.activate", "common.bind.ui.activate", InputCategory.UI).Fixed()
				.AddBinding(Key.Enter).AddBinding(Key.NumpadEnter)
				.AddBinding(Key.Enter, shift: true).AddBinding(Key.NumpadEnter, shift: true)
				.AddBinding(Key.Enter, ctrl: true).AddBinding(Key.NumpadEnter, ctrl: true);
			// Backspace is the right click, where the control has one. Shift and Ctrl as for Enter.
			ModInput.Register("ui.secondary", "common.bind.ui.secondary", InputCategory.UI).Fixed()
				.AddBinding(Key.Backspace).AddBinding(Key.Backspace, shift: true).AddBinding(Key.Backspace, ctrl: true)
				// Held, it repeats only on a node where it deletes typed text; a right click never repeats.
				.RepeatingWhen(() => UI.Navigation.SecondaryRepeats);
			// Space reads the focused control's details. Just after a letter of a type-ahead search
			// Space types a space into it instead; Shift+I reads the details even then.
			ModInput.Register("ui.details", "common.bind.ui.details", InputCategory.UI).Fixed()
				.AddBinding(Key.Space).AddBinding(Key.I, shift: true);
			// Home and End: first and last item (a tree's current depth; a live search's first and last hit).
			ModInput.Register("ui.home", "common.bind.ui.ends", InputCategory.UI).Fixed().AddBinding(Key.Home);
			ModInput.Register("ui.end", "common.bind.ui.ends", InputCategory.UI).Fixed().AddBinding(Key.End);
			// Ctrl+Home and Ctrl+End: the top and bottom of the whole menu, whatever level focus is on.
			ModInput.Register("ui.top", "common.bind.ui.top", InputCategory.UI).Fixed().AddBinding(Key.Home, ctrl: true);
			ModInput.Register("ui.bottom", "common.bind.ui.top", InputCategory.UI).Fixed().AddBinding(Key.End, ctrl: true);
			// Shift+Up and Shift+Down move the focused item up and down a list the player puts in order.
			ModInput.Register("ui.moveUp", "common.bind.ui.move", InputCategory.UI).Fixed().AddBinding(Key.UpArrow, shift: true).Repeating();
			ModInput.Register("ui.moveDown", "common.bind.ui.move", InputCategory.UI).Fixed().AddBinding(Key.DownArrow, shift: true).Repeating();
			ModInput.Register("ui.back", "common.bind.ui.back", InputCategory.UI).Fixed().AddBinding(Key.Escape);
			// Ctrl+Up and Ctrl+Down jump between the headings of a list and the regions of a table.
			ModInput.Register("ui.regionPrev", "common.bind.ui.headings", InputCategory.UI).Fixed()
				.AddBinding(Key.UpArrow, ctrl: true).Repeating();
			ModInput.Register("ui.regionNext", "common.bind.ui.headings", InputCategory.UI).Fixed()
				.AddBinding(Key.DownArrow, ctrl: true).Repeating();
		}
	}
}
