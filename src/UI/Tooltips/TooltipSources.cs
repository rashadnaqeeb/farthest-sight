using UnityEngine;

namespace FarthestSight.UI.Tooltips {
	/// <summary>
	/// The game's tooltip sources on a control, read at rest. Filled in once the game's tooltip
	/// classes are mapped.
	/// </summary>
	public static class TooltipSources {
		/// <summary>The tooltip of a control as a thing the details page can show, or null.</summary>
		public static object Read(Component control) => null;
	}
}
