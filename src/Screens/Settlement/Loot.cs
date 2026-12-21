using System;
using FarthestSight.Game;
using FarthestSight.Panels;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using FarthestSight.UI.Tooltips;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Screens.Settlement {
	/// <summary>
	/// What the windows of a raider camp destroyed, a site salvaged and a ruin dug up say in pictures:
	/// each kind of loot is an icon and a count, named only by its tooltip, and the button that shows
	/// the place has no name. That button sits inside the OK button, where the reader does not look:
	/// it is declared after it.
	/// </summary>
	internal static class Loot {
		internal static void Read(ViewReader reader, GraphBuilder b, Transform window, Button find, Func<ResourceManager, Vector3> place) {
			reader.On<UIEnemyDefeatedEventEntry>(entry => b.Line(entry, () => Name(entry) + " " + UiText.Of(entry.countTxt)));
			reader.Read(window);
			if (GraphBuilderControls.Shown(find))
				b.Add(find, () => PanelSections.Jump(find, () => {
					var resources = FfState.Manager?.resourceManager;
					return resources != null ? place(resources) : (Vector3?)null;
				}, () => GameText.Get("BuildingInfo_JumpToTarget")));
		}

		private static string Name(UIEnemyDefeatedEventEntry entry) {
			string name = TooltipSources.FirstRow(entry.tooltipDataProvider).name;
			// The Tome of Knowledge's name here is a whole sentence (ItemNames).
			return name == TextUtil.StripRichText(GameText.Get("ItemDescription_KnowledgeTome")) ? GameText.Get("ResourceInfo_Title_KnowledgeTome") : name;
		}

		/// <summary>The button of a relic found opens the first temple's panel. With no temple it only
		/// closes the window, as OK does, and is left out.</summary>
		internal static void Relic(ViewReader reader, GraphBuilder b, Transform window, Button find) {
			reader.Skip(find);
			reader.Read(window);
			var temples = FfState.Manager?.resourceManager?.templesRO;
			var temple = temples != null && temples.Count > 0 ? temples[0] : null;
			if (temple != null && GraphBuilderControls.Shown(find)) b.Button(find, () => temple != null ? GameNames.Of(temple) : null);
		}
	}
}
