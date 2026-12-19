using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Screens.Settlement {
	/// <summary>
	/// The game's build menu (<c>UIBuildingWindow</c>, B on the map). Its categories are groups
	/// that open and close as the game's own do: opening one presses the category's button, which
	/// closes any other. Inside, the buildings by tier, each a button: its name, why it is locked
	/// (the game's "Requires:" list, or the limit reached), and its cost. Space reads the game's
	/// description. Enter is the game's click: the window closes and placing starts on the map.
	/// </summary>
	public sealed class BuildMenuScreen: ViewScreen<UIBuildingWindow> {
		public override string Key => "settlement.build";

		protected override UIBuildingWindow Locate() => FfState.Manager?.uiManager?.windowManager?.buildingsWindow;

		protected override bool IsShown(UIBuildingWindow window) => window.isOpen && window.gameObject.activeInHierarchy;

		protected override string Title(UIBuildingWindow window) => Loc.T("settlement.build.title");

		protected override Component CloseControl(UIBuildingWindow window) => Find<Button>(window.transform, "CloseButton");

		protected override void Build(GraphBuilder b, UIBuildingWindow window) {
			var content = window.scrollRectContentTransform;
			if (content == null) return;
			b.BeginStop("categories");
			foreach (Transform category in content) {
				if (!category.gameObject.activeSelf) continue;
				var closed = category.Find("[Unselected] Category");
				var open = category.Find("[Selected] Category");
				if (closed == null || open == null) continue;
				bool expanded = open.gameObject.activeSelf;
				var title = Find<TMPro.TMP_Text>(closed, "Category Title");
				var header = GraphNodes.Group(() => UiText.Of(title));
				var opener = closed.GetComponent<Button>();
				var closer = Find<Button>(open, "ButtonArea");
				header.OnExpand = () => ControlNodes.Click(opener);
				header.OnCollapse = () => ControlNodes.Click(closer);
				header.OnActivate = () => ControlNodes.Click(open.gameObject.activeSelf ? closer : opener);
				b.BeginGroup(ControlId.Referenced(category, "build:category:" + category.name), header, expanded: expanded);
				if (expanded) {
					var icons = open.Find("Icon Selectables");
					if (icons != null)
						new ViewReader(b).On<UIToolbarBuildingButton>(button => BuildingButton(b, button)).Read(icons);
				}
				b.EndGroup();
			}
		}

		private static void BuildingButton(GraphBuilder b, UIToolbarBuildingButton slot) {
			var button = slot.GetComponent<Button>();
			var data = slot.GetComponent<BuildingTooltipDataProvider>();
			if (button == null || data == null) return;
			b.Add(button, () => ControlNodes.Button(button, () => Name(data))
				.WithValue(() => button.interactable ? null : Locked(data))
				.WithValue(() => Cost(data))
				.WithText(() => Name(data), () => Description(data))
				.WithRefusal(() => Locked(data)));
		}

		private static string Record(BuildingTooltipDataProvider data) =>
			data.building != null ? data.building.buildingDataRecordName : data.GetBuildingIdentifier();

		/// <summary>The building's name as the game's tooltip gives it.</summary>
		internal static string Name(BuildingTooltipDataProvider data) =>
			GameText.Get("BuildersData_DisplayName_" + Record(data)) ?? data.buildingDisplayName;

		private static string Description(BuildingTooltipDataProvider data) {
			var building = BuildingData(data);
			return building != null ? GameText.Get("BuildersData_Description_" + building.identifier) : null;
		}

		private static BuildingData BuildingData(BuildingTooltipDataProvider data) =>
			GlobalAssets.buildingSetupData.GetBuildingData(data.GetBuildingIdentifier());

		/// <summary>Why the game greys the building out, in its tooltip's words: the limit for its
		/// kind reached, or what must come first ("Requires: Town Center").</summary>
		private static string Locked(BuildingTooltipDataProvider data) {
			var manager = FfState.Manager;
			var building = BuildingData(data);
			if (manager == null || building == null) return null;
			var localization = manager.localizationManager;
			if (manager.buildManager.BuildingIsMaxed(building.identifier, out int count, includeBuildsites: true))
				return localization.Localize("BuildingToolTip_ReachedMaxBuildings", Name(data), count);
			if (building.prerequisiteIdentifiers == null || building.prerequisiteIdentifiers.Count == 0) return null;
			string or = localization.Localize("ControlDisplay_Or");
			var needs = new List<string>();
			foreach (string prerequisite in building.prerequisiteIdentifiers) {
				var choices = new List<string>();
				foreach (string id in manager.buildManager.GetParsedPrerequisiteIdentifiers(prerequisite)) {
					string name = id.StartsWith("Tech_")
						? GameText.Get("TechTree_Tech" + id.Substring(id.LastIndexOf('_') + 1))
						: GameText.Get("BuildersData_DisplayName_" + id);
					if (!string.IsNullOrEmpty(name)) choices.Add(name);
				}
				if (choices.Count > 0) needs.Add(string.Join(" " + or.ToLowerInvariant() + " ", choices.ToArray()));
			}
			if (needs.Count == 0) return null;
			return Labelled(localization.Localize("BuildingToolTip_RequirementsLabel"), Spoken.Join(needs));
		}

		/// <summary>The cost as the tooltip lists it: the work, then each material.</summary>
		private static string Cost(BuildingTooltipDataProvider data) {
			var building = BuildingData(data);
			if (building == null) return null;
			var parts = new List<string> { Amount(building.workRequiredToConstruct, "ItemDescription_Work", "ItemDescription_Work") };
			if (building.buildingMaterials != null)
				foreach (var material in building.buildingMaterials) {
					if (material.quantity <= 0) continue;
					var item = new Item(material.item);
					parts.Add(Amount(material.quantity, item.descriptionSingularLocTag, item.descriptionLocTag));
				}
			return Labelled(GameText.Get("BuildingToolTip_BuildCostLabel"), Spoken.Join(parts));
		}

		// The game's label with its colon, then the value: "Cost: 20 Work, 10 Logs".
		private static string Labelled(string label, string value) =>
			string.IsNullOrEmpty(label) ? value : Loc.T("settlement.build.labelled", new { label = TextUtil.StripRichText(label), value });

		private static string Amount(int count, string singular, string plural) =>
			Loc.T("settlement.build.amount", new { count, item = GameText.Get(count == 1 ? singular : plural) ?? GameText.Get(plural) });

		private static T Find<T>(Transform root, string name) where T : Component {
			foreach (var found in root.GetComponentsInChildren<T>(true))
				if (found.name == name) return found;
			return null;
		}
	}
}
