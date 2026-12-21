using System.Collections.Generic;
using FarthestSight.Game;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The groups of wild animals the game marks on the map: a deer herd's icon stands still at the
	/// middle of the ground the herd keeps to, with how many it has, while the deer wander. The
	/// icon stays drawn on explored ground out of view, as a den does. The game moves it when
	/// buildings drive the herd off, and takes it away when none are left.
	/// </summary>
	internal static class Herds {
		private static readonly HarmonyLib.AccessTools.FieldRef<AnimalSpawnArea, SpawnAreaProxy> Marker =
			HarmonyLib.AccessTools.FieldRefAccess<AnimalSpawnArea, SpawnAreaProxy>("spawnProxy");

		// Past the far corner of any map.
		private const float Everywhere = 100000f;

		/// <summary>Every herd's marker, explored or not. Read live.</summary>
		public static IEnumerable<SpawnAreaProxy> All() {
			var animals = FfState.Manager?.animalManager;
			if (animals == null) yield break;
			foreach (var area in animals.GetAllAnimalSpawnAreasInRange(Vector3.zero, Everywhere, onlyThoseWithAnimals: true)) {
				var marker = Marker(area);
				if (marker != null) yield return marker;
			}
		}

		/// <summary>A herd's name. The game's icon says only "Deer Sighted!"; its minimap switch calls
		/// them deer herds. As the game is set up only deer are marked (the rest have dens or wander in);
		/// its code allows any animal, which would go by the game's name for it.</summary>
		public static string Name(SpawnAreaProxy herd) {
			var group = herd != null ? herd.animalSpawnArea?.animalGroup : null;
			if (group == null) return null;
			return group.animalType == AnimalGroupDefinition.AnimalType.Deer
				? Loc.T("map.cell.deer_herd")
				: GameText.Get("ResourceInfo_Title_" + group.animalType);
		}
	}
}
