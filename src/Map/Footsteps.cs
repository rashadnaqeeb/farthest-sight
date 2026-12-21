using System;
using FarthestSight.Audio;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// A short sound for the cell the cursor lands on: what stands on it if anything, else the
	/// ground or the water. Explored ground out of view has the fog's sound laid over it at half
	/// volume, as in the Civilization V mod; unexplored ground is silent. On by default; the map settings switch it off and set its volume.
	///
	/// The sounds are WAV files in assets/sounds/footsteps (<see cref="WavSounds"/>). Each step
	/// cuts off the last. Credits are in licenses/SOUNDS.txt.
	/// </summary>
	internal static class Footsteps {
		private static readonly WavSounds _sounds = new WavSounds("footsteps", Cues.Footstep, "FarthestSight.Footsteps");
		private static readonly WavSounds _layer = new WavSounds("footsteps", Cues.FootstepLayer, "FarthestSight.FootstepLayer");
		private const float FogLevel = 0.5f;

#if DEBUG
		/// <summary>The sounds last played, for the dev server (the tester cannot hear).</summary>
		public static string LastPlayed => _layer.LastPlayed == null ? _sounds.LastPlayed : _sounds.LastPlayed + " + " + _layer.LastPlayed;
#endif

		/// <summary>The sound of a cell, without the fog's. Null with no cell or an unexplored one.</summary>
		public static string Of(Cell cell) {
			if (cell == null) return null;
			if (!cell.Explored) return null;
			// Land no one can walk on: the warning thud in place of a footstep.
			if (MapSettings.Warnings && !cell.Walkable && !cell.IsWater) return "impassable";
			foreach (var building in cell.Buildings) {
				if (building is BridgeBuilding) return "bridge";
				if (building is SplineRoadBuilding) return OfRoad(cell);
				return "building";
			}
			if (cell.Ruins.Count > 0) return "ruins";
			if (cell.Road != null) return OfRoad(cell);
			if (cell.Sites.Count > 0) return "construction-site";
			if (cell.Den != null) return OfDen(cell.Den);
			// The rare before the common: what the player looks for is heard through the trees and
			// bushes that stand on it. The readout names everything on the cell.
			foreach (var thing in cell.Things) {
				string rare = OfRare(thing);
				if (rare != null) return rare;
			}
			if (cell.FishSchools.Count > 0) return "pond";
			if (cell.OreSites.Count > 0) return cell.OreSites[0].type == MineralSite.MineralType.Coal ? "coal" : "ore-vein";
			if (cell.Tree != null) return "tree-wood";
			foreach (var thing in cell.Things) {
				if (thing is StoneResource) return "tree-stone";
				if (thing is ForageableResource bush) return Low(bush) ? "roots" : "bush";
			}
			if (cell.Field != null) return "tall-field";
			switch (cell.Ground) {
				case Ground.Water: return "water";
				case Ground.ShallowWater: return "shallow-water";
				case Ground.River: return "river";
				case Ground.Sand: return "sand";
				case Ground.Rock: return "stone";
				default: return "grass";
			}
		}

		// By the animal, as the readout names it (CellReadout.DenName). Deer are no danger.
		private static string OfDen(AnimalDen den) {
			switch (den.animalGroup != null ? den.animalGroup.animalType : AnimalGroupDefinition.AnimalType.Wolf) {
				case AnimalGroupDefinition.AnimalType.Bear: return "bear";
				case AnimalGroupDefinition.AnimalType.Boar: return "boar";
				case AnimalGroupDefinition.AnimalType.Deer: return "nest";
				default: return "wolf";
			}
		}

		// Pits, ruins and what foragers gather. Null for a rock or a bush, which stand everywhere.
		private static string OfRare(Resource thing) {
			switch (thing) {
				case StonePitResource _: return "tree-stone";
				case SandPitResource _: return "sand";
				case ClayPitResource _: return "clay";
				case StoneRuinsResource _:
				case SalvagingResource _:
				case RelicExtractionResource _: return "ruins";
				case ForageableResource forage when forage.CompareTag("ForagingResource"): return OfForage(forage);
				default: return null;
			}
		}

		// A patch by what it gives, full or empty.
		private static string OfForage(ForageableResource patch) {
			var items = patch.resourceItems;
			if (items != null)
				foreach (var item in items) {
					if (item == null) continue;
					switch (item.itemID) {
						case ItemID.Eggs: return "nest";
						case ItemID.Mushroom: return "mushrooms";
						case ItemID.Roots:
						case ItemID.Herbs: return "roots";
						case ItemID.Nuts: return "nuts";
						case ItemID.Greens: return "tall-field";
					}
				}
			return "bush"; // berries, willow
		}

		// Blueberries are the lowest of the bushes: they go with the herbs (the owner's choice).
		private static bool Low(ForageableResource bush) => bush.name.StartsWith("Bush_Blueberry", StringComparison.Ordinal);

		private static string OfRoad(Cell cell) =>
			CellReadout.RoadRecord(cell.Road) == "CobbledSplineRoad" ? "paved-road" : "road";

		/// <summary>The step onto a cell.</summary>
		public static void Step(Cell cell) {
			if (!MapSettings.Footsteps || cell == null) return;
			try {
				Play(Of(cell), fog: cell.Explored && !cell.Seen);
			} catch (Exception e) {
				LogOnce.Error("[footsteps]", e);
			}
		}

		/// <summary>The bump at the edge of the map.</summary>
		public static void Edge() {
			if (!MapSettings.Footsteps) return;
			try {
				Play("impassable");
			} catch (Exception e) {
				LogOnce.Error("[footsteps]", e);
			}
		}

		private static void Play(string sound, bool fog = false) {
			float gain = MapSettings.FootstepVolume / 50f;
			_sounds.Play(sound, gain);
			// The last cell's fog does not run on over this one.
			if (fog) _layer.Play("fog", gain * FogLevel);
			else _layer.Stop();
		}

		public static void Reset() {
			_sounds.Reset();
			_layer.Reset();
		}
	}
}
