using FarthestSight.Game;
using FarthestSight.Map;
using UnityEngine;

namespace FarthestSight.Panels {
	/// <summary>The name the game shows for a thing that can be selected on the map.</summary>
	internal static class SelectionNames {
		internal static string Of(GameObject target) {
			if (target == null) return null;
			var villager = target.GetComponentInParent<Villager>();
			if (villager != null) return villager.villagerName;
			var building = target.GetComponentInParent<Building>();
			if (building != null) return GameNames.Of(building) ?? building.displayName;
			var ruins = target.GetComponentInParent<BuildingRuins>();
			if (ruins != null) return GameNames.OfRuins(ruins);
			if (target.GetComponentInParent<Cropfield>() != null) return GameText.Get("BuildersData_DisplayName_CropField");
			if (target.GetComponentInParent<Graveyard>() != null) return GameText.Get("BuildersData_DisplayName_Graveyard");
			if (target.GetComponentInParent<FishSchool>() != null) return GameText.Get("ResourceInfo_Title_FishSchool");
			if (target.GetComponentInParent<TransportWagon>() != null) return GameText.Get("BuildersData_DisplayName_TransportWagon");
			var den = target.GetComponentInParent<AnimalDen>();
			if (den != null) return CellReadout.DenName(den);
			var tree = target.GetComponentInParent<TreeResource>();
			if (tree != null && !(tree is FruitTreeResource)) return GameNames.Of(tree.widgetBlackboard) ?? GameNames.OfTree(tree);
			var board = target.GetComponentInParent<WidgetBlackboard>();
			return GameNames.Of(board);
		}
	}
}
