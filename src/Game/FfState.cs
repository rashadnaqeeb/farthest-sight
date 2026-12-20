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

		// The active scene's name, kept while the scene is the same one: Unity makes a new string
		// every time the name is asked, and it is asked dozens of times a frame.
		private static int _sceneHandle;
		private static string _sceneName;

		/// <summary>The active scene's name.</summary>
		public static string Scene {
			get {
				var scene = SceneManager.GetActiveScene();
				int handle = scene.handle;
				if (_sceneName == null || handle != _sceneHandle) {
					_sceneHandle = handle;
					_sceneName = scene.name;
				}
				return _sceneName;
			}
		}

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

		/// <summary>A window the game keeps as a child of its root canvas and holds nowhere else
		/// (the game-over and victory panels), shown or not; null when there is none. A handful of
		/// children are asked, never the scene: a search of the whole scene costs a quarter of a
		/// second.</summary>
		public static T RootWindow<T>() where T : UnityEngine.Component {
			var canvas = Manager?.uiManager?.rootCanvas;
			if (canvas == null) return null;
			var root = canvas.transform;
			for (int i = 0; i < root.childCount; i++) {
				var found = root.GetChild(i).GetComponent<T>();
				if (found != null) return found;
			}
			return null;
		}

		/// <summary>The game's input states, outermost first (the default state, then each state
		/// pushed over it). Empty outside a settlement.</summary>
		public static System.Collections.Generic.IEnumerable<State> InputStack {
			get {
				var input = Manager?.inputManager;
				if (input == null || input.inputStateMachine == null) yield break;
				State state = input.inputStateMachine.currentState;
				for (int i = 0; state != null && i < 32; i++) {
					yield return state;
					state = state is StackState stack ? stack.pushedState : null;
				}
			}
		}

		/// <summary>The first state of type <typeparamref name="T"/> in <see cref="InputStack"/>,
		/// or null.</summary>
		public static T FindInputState<T>() where T : State => FindInputState<T>(null);

		/// <summary>The first state of type <typeparamref name="T"/> in <see cref="InputStack"/>
		/// that <paramref name="match"/> accepts (any, when null), or null. Asked every frame: it
		/// walks the states itself and makes no garbage.</summary>
		public static T FindInputState<T>(System.Func<T, bool> match) where T : State {
			var input = Manager?.inputManager;
			if (input == null || input.inputStateMachine == null) return null;
			State state = input.inputStateMachine.currentState;
			for (int i = 0; state != null && i < 32; i++) {
				if (state is T found && (match == null || match(found))) return found;
				state = state is StackState stack ? stack.pushedState : null;
			}
			return null;
		}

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
