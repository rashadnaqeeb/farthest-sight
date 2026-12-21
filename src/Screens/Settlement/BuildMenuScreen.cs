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
	/// (the game's "Requires:" list, or the limit reached), its cost, and whether it raises or lowers
	/// desirability. Then the rest of the game's tooltip: the description, the knowledge it would
	/// earn, its monthly cost, what it needs and what it makes. Enter is the game's click: the window closes and placing starts on the map.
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
				var header = GraphNodes.Group(() => UiText.Of(title), searchInside: true);
				var opener = closed.GetComponent<Button>();
				var closer = Find<Button>(open, "ButtonArea");
				header.OnExpand = () => ControlNodes.Click(opener);
				header.OnCollapse = () => ControlNodes.Click(closer);
				header.OnActivate = () => ControlNodes.Click(open.gameObject.activeSelf ? closer : opener);
				var id = ControlId.Referenced(category, "build:category:" + category.name);
				b.BeginGroup(id, header, expanded: expanded);
				var icons = open.Find("Icon Selectables");
				if (icons != null) {
					if (expanded) Tiers(b, icons);
					// A search looks into closed categories too, whose buildings the game has hidden.
					else if (b.IsExpanded(id))
						foreach (var slot in icons.GetComponentsInChildren<UIToolbarBuildingButton>(true))
							if (slot.gameObject.activeSelf) BuildingButton(b, slot, hidden: true);
				}
				b.EndGroup();
			}
		}

		// The buildings of a category, under the game's captions between them ("Tier 2"): a caption is
		// said on entering its buildings. Those of the first tier have none.
		private static void Tiers(GraphBuilder b, Transform icons) {
			var reader = new ViewReader(b).On<UIToolbarBuildingButton>(button => BuildingButton(b, button));
			bool captioned = false;
			foreach (Transform child in icons) {
				var caption = child.GetComponent<TMPro.TMP_Text>();
				if (caption == null) continue;
				reader.At(child, () => {
					if (captioned) b.PopContext();
					b.PushSection(UiText.Of(caption));
					captioned = true;
				});
			}
			reader.Read(icons);
			if (captioned) b.PopContext();
		}

		private static void BuildingButton(GraphBuilder b, UIToolbarBuildingButton slot, bool hidden = false) {
			var button = slot.GetComponent<Button>();
			var data = slot.GetComponent<BuildingTooltipDataProvider>();
			if (button == null || data == null) return;
			NodeVtable Node() => ControlNodes.Button(button, () => Name(data))
				.WithValue(() => button.interactable ? null : Locked(data))
				.WithValue(() => Cost(data))
				.WithValue(() => Desirability(data))
				.WithText(() => Name(data), () => About(data))
				.WithRefusal(() => Locked(data));
			if (hidden) b.AddItem(ControlNodes.Id(button), Node());
			else b.Add(button, Node);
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

		// The tooltip under its costs, a line for each thing it shows. Goods are only icons there.
		private static string About(BuildingTooltipDataProvider data) {
			var lines = new List<string> { Description(data) };
			var tech = FfState.Manager?.techTreeManager;
			string record = Record(data);
			// The game's mark for a building whose first construction earns knowledge.
			if (tech != null && tech.knowledgePointBuildings.Contains(record) && !tech.knowledgePointBuildingsBuilt.Contains(record))
				lines.Add(GameText.Get("BuildersData_KnowledgeProducingBuilding"));
			// As the game does before it shows the tooltip: its lists are brought up to date.
			data.PreSendProviderToReceiver();
			if (data.monthlyUpkeepCost > 0)
				lines.Add(Labelled(GameText.Get("RecurringExpense_Frequency_Monthly"), data.monthlyUpkeepCost.ToString()));
			string needs = Goods(data.rawMaterialsItemIcons), makes = Goods(data.producedItemIcons);
			if (needs != null) lines.Add(Labelled(GameText.Get("BuildingToolTip_RequirementsLabel"), needs));
			if (makes != null) lines.Add(Labelled(GameText.Get("BuildingToolTip_ProducedItemsLabel"), makes));
			lines.RemoveAll(string.IsNullOrEmpty);
			return lines.Count > 0 ? string.Join("\n", lines.ToArray()) : null;
		}

		// The goods behind a row of the tooltip's icons, by the item each icon is drawn for.
		private static string Goods(List<Sprite> icons) {
			var manager = FfState.Manager;
			if (icons == null || icons.Count == 0 || manager == null) return null;
			var names = new List<string>();
			foreach (var icon in icons) {
				if (icon == null) continue;
				string name = null;
				if (icon == manager.assetMapManager?.uiAssetMap?.wagonIcon) name = GameText.Get("BuildersData_DisplayName_TransportWagon");
				else
					foreach (var item in manager.workBucketManager.itemByItemIDRO.Values)
						if (item != null && item.icon == icon) { name = ItemNames.Of(item); break; }
				if (name != null && !names.Contains(name)) names.Add(name);
			}
			return names.Count > 0 ? Spoken.Join(names) : null;
		}

		// The arrow beside the name in the tooltip, by the game's own limits (DesirabilityIcon in
		// BuildingTooltip): two down, one down, level, one up, two up. Level says nothing.
		private static string Desirability(BuildingTooltipDataProvider data) {
			if (data.building == null) return null;
			float bonus = data.building.strategicPlanningBonus;
			string level = bonus <= -0.1f ? Loc.T("settlement.build.desirability.very_negative")
				: bonus <= -0.01f ? Loc.T("settlement.build.desirability.negative")
				: bonus <= 0.01f ? null
				: bonus <= 0.1f ? Loc.T("settlement.build.desirability.positive")
				: Loc.T("settlement.build.desirability.very_positive");
			return level != null ? Labelled(GameText.Get("BuildingToolTip_Desirability"), level) : null;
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
