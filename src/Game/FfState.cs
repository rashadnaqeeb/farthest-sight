using UnityEngine.SceneManagement;

namespace FarthestSight.Game {
	/// <summary>The game's scenes, loading state and input state, read live.</summary>
	public static class FfState {
		/// <summary>The main menu's scene.</summary>
		public const string StartScene = "Start";

		/// <summary>The scene between a game and the menu, or between two games.</summary>
		public const string LoadingScene = "Loading";

		/// <summary>The settlement's scene.</summary>
		public const string GameScene = "Frontier";

		/// <summary>The active scene's name.</summary>
		public static string Scene => SceneManager.GetActiveScene().name;

		public static bool AtStart => Scene == StartScene;

		/// <summary>True while the game's loading screen is up, or a scene is changing.</summary>
		public static bool Loading {
			get {
				if (Scene == LoadingScene) return true;
				var scenes = UnitySingletonPersistent<CESceneManager>.Instance;
				if (scenes != null && (scenes.isLoadInProgress || scenes.isUnloadingGame)) return true;
				return LoadingScreenUp;
			}
		}

		/// <summary>The loading screen is showing.</summary>
		public static bool LoadingScreenUp {
			get {
				var loading = UnitySingletonPersistent<UILoadingScreenManager>.Instance;
				return loading != null && loading.loadingScreenInstance != null && loading.loadingScreenInstance.activeInHierarchy;
			}
		}

		/// <summary>The game's manager in the settlement scene, or null at the menu.</summary>
		public static GameManager Manager => UnitySingleton<GameManager>.Instance;

		/// <summary>The innermost of the game's input states, or null outside a settlement.</summary>
		public static State InputState {
			get {
				var input = Manager?.inputManager;
				if (input == null || input.inputStateMachine == null) return null;
				State state = input.inputStateMachine.currentState;
				while (state is StackState stack && stack.pushedState != null) state = stack.pushedState;
				return state;
			}
		}
	}
}
