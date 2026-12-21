using FarthestSight.Game;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// What the game's fog lets the player see, asked live. Ground is in one of three states:
	/// - unexplored: drawn black, nothing on it shows but the player's own flags;
	/// - explored but unseen, out of view of every villager and building: drawn darkened. The land and
	///   what is fixed to it shows; what moves and is not the player's does not;
	/// - in view.
	/// </summary>
	internal static class Fog {
		private static FOWSystem System => FfState.Manager?.fowSystem;

		/// <summary>Whether the player has explored a point. The fog is flat: height is not used.</summary>
		public static bool Explored(Vector3 point) {
			var fog = System;
			return fog == null || fog.revealCompletely || fog.IsExplored(point);
		}

		/// <summary>Whether a point is in view of the town now.</summary>
		public static bool Seen(Vector3 point) {
			var fog = System;
			return fog == null || fog.revealCompletely || fog.IsVisible(point);
		}

		/// <summary>Whether the game hides a thing because it is out of view: wild animals, raiders and
		/// their engines, which carry <see cref="FOWRenderers"/>. Everything else stays drawn.</summary>
		public static bool Hides(Component thing) =>
			thing != null && !Seen(thing.transform.position) && thing.GetComponent<FOWRenderers>() != null;
	}
}
