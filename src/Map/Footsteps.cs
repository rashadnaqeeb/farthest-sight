using System;
using FarthestSight.Audio;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// A short sound for the cell the cursor lands on: what stands on it if anything, else the
	/// ground or the water. Explored ground out of view has its own sound; unexplored ground has none. On by default; the map settings switch it off
	/// and set its volume.
	///
	/// The sounds are WAV files in assets/sounds/footsteps (<see cref="WavSounds"/>). Each step
	/// cuts off the last. Credits are in licenses/SOUNDS.txt.
	/// </summary>
	internal static class Footsteps {
		private static readonly WavSounds _sounds = new WavSounds("footsteps", Cues.Footstep, "FarthestSight.Footsteps");

#if DEBUG
		/// <summary>The sound last played, for the dev server (the tester cannot hear).</summary>
		public static string LastPlayed => _sounds.LastPlayed;
#endif

		/// <summary>The sound of a cell. Null with no cell.</summary>
		public static string Of(Cell cell) {
			if (cell == null) return null;
			// Unexplored ground is silent; ground out of view has the fog's sound (the owner's choice).
			if (!cell.Explored) return null;
			if (!cell.Seen) return "fog";
			// Land no one can walk on: the warning thud in place of a footstep.
			if (MapSettings.Warnings && !cell.Walkable && !cell.IsWater) return "impassable";
			foreach (var building in cell.Buildings) {
				if (building is BridgeBuilding) return "bridge";
				if (building is SplineRoadBuilding) return "road";
				return "building";
			}
			if (cell.Road != null) return "road";
			if (cell.Sites.Count > 0) return "construction-site";
			if (cell.Den != null) return "nest";
			if (cell.Tree != null) return "tree-wood";
			foreach (var thing in cell.Things) {
				switch (thing) {
					case StoneResource _: return "tree-stone";
					case StonePitResource _:
					case SandPitResource _:
					case ClayPitResource _: return "clay";
					case ForageableResource forage: return forage.CompareTag("ForagingResource") ? "nest" : "bush";
				}
			}
			switch (cell.Ground) {
				case Ground.Water: return "water";
				case Ground.ShallowWater: return "shallow-water";
				case Ground.River: return "river";
				case Ground.Sand: return "sand";
				case Ground.Rock: return "stone";
				default: return "grass";
			}
		}

		/// <summary>The step onto a cell.</summary>
		public static void Step(Cell cell) {
			if (!MapSettings.Footsteps || cell == null) return;
			try {
				Play(Of(cell));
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

		private static void Play(string sound) => _sounds.Play(sound, MapSettings.FootstepVolume / 50f);

		public static void Reset() => _sounds.Reset();
	}
}
