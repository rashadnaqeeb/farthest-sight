using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// The game's camera follows the cursor, and looks north. The camera manager eases toward a
	/// target of its own (<see cref="CameraManager.SetTargetPosition"/> with no immediate move), and
	/// clamps it to the playable area, so a move only sets the target. Nothing is patched.
	/// </summary>
	internal static class MapCamera {
		// The camera manager's yaw for looking north (+z): its yaw is the camera's forward
		// direction measured from +z, plus 180 (CameraManager.UpdateState).
		private const float NorthYaw = 180f;

		private static CameraManager Camera => Game.FfState.Manager?.cameraManager;

		/// <summary>Bring the camera to a cell.</summary>
		public static void GoTo(Vector2Int cell) {
			var camera = Camera;
			if (camera == null) return;
			camera.SetTargetPosition(MapGrid.Center(cell), immediateMove: false);
		}

		/// <summary>Turn the camera to look north, as the cursor's arrows are.</summary>
		public static void FaceNorth() {
			var camera = Camera;
			if (camera == null) return;
			camera.desiredYaw = NorthYaw;
		}
	}
}
