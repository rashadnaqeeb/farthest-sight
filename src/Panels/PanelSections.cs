using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;

namespace FarthestSight.Panels {
	/// <summary>What a selection panel contains: the window read in its own order.</summary>
	internal static class PanelSections {
		internal static void Build(GraphBuilder b, UISelectedObjectInfoWindow view) {
			b.BeginStop("panel");
			new ViewReader(b).Read(view.transform);
		}
	}
}
