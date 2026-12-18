using TMPro;
using UnityEngine.EventSystems;

namespace FarthestSight.UI.Controls {
	/// <summary>Facts about the game as a whole, read live.</summary>
	public static class GameState {
		/// <summary>True while the game is loading a scene or a settlement: a sighted player sees only
		/// the loading screen, so no mod screen reads anything either.</summary>
		public static bool Loading => Game.FfState.Loading;

		/// <summary>True while the keyboard focus is in one of the game's own text fields (a name,
		/// a seed): the player is typing, so the mod's keys stand down and every key reaches
		/// the field.</summary>
		public static bool TypingInField {
			get {
				var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
				if (selected == null) return false;
				var input = selected.GetComponent<TMP_InputField>();
				if (input != null) return input.isFocused;
				var legacy = selected.GetComponent<UnityEngine.UI.InputField>();
				return legacy != null && legacy.isFocused;
			}
		}
	}
}
