using System;
using System.Collections.Generic;
using FarthestSight.UI.Controls;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace FarthestSight.Map {
	/// <summary>
	/// What lies inside a work area, as the game's panels show it while a work-area building is
	/// placed or its area moved. Several of those panels show amounts only as icons with chevrons;
	/// they are read here from the same game calls the panels make, as numbers or the game's grade.
	///
	/// A hunter: the animals in range by count, and how often a trap would catch something. A
	/// forager: each kind of forage by the panel's grade, and how much of the land is developed. A
	/// woodcutter and a fisher: their panels' own text. Markets, rat catchers and arborists have no
	/// panel.
	/// </summary>
	internal static class WorkAreaSurvey {
		private static GameManager Game => FarthestSight.Game.FfState.Manager;

		/// <summary>The work area's radius in whole cells, or 0 for a building without one.</summary>
		internal static int RadiusCells(Building building) {
			if (!HasWorkArea(building)) return 0;
			float cell = Game?.buildManager != null ? Game.buildManager.cellSize : 5f;
			return Mathf.RoundToInt(building.circleRadius / cell);
		}

		// The buildings that make a work area (each adds a WorkArea when it starts).
		internal static bool HasWorkArea(Building building) =>
			building is HunterBuilding || building is ForagerShack || building is WorkCamp || building is FishingShack
			|| building is FishingDock || building is MarketBuilding || building is RatCatcherBuilding || building is ArboristBuilding;

		/// <summary>"work area radius 12 cells", or null.</summary>
		internal static string Radius(Building building) {
			int count = RadiusCells(building);
			return count > 0 ? Localization.Plurals.Text("map.workarea.radius", count, new { count }) : null;
		}

		/// <summary>What the area of <paramref name="building"/> (live, or the prefab being placed)
		/// holds with its middle at <paramref name="centre"/>, in metres, out to
		/// <paramref name="radius"/>. Null for nothing to say.</summary>
		internal static string Describe(Building building, Vector3 centre, float radius) {
			if (building == null || Game == null) return null;
			var at = new Vector2(centre.x, centre.z);
			switch (building) {
				case HunterBuilding hunter: return Hunting(hunter, centre, at, radius);
				case ForagerShack _: return Foraging(at, radius);
				case WorkCamp _: return Panel(Hud<WorkCampHUDUI>("workCampHUDUI", Game.agricultureManager, "workCampHUD"));
				case FishingShack _:
				case FishingDock _:
					return Panel(Hud<FishingProductivityHUDUI>("fishingProductivityHUD", Game.fishingManager, "hudUI"));
				default: return null;
			}
		}

		private static readonly AnimalGroupDefinition.AnimalType[] Animals = {
			AnimalGroupDefinition.AnimalType.Deer, AnimalGroupDefinition.AnimalType.Boar,
			AnimalGroupDefinition.AnimalType.Wolf, AnimalGroupDefinition.AnimalType.Bear,
		};

		// As the hunting panel (HuntingPlacementHUDUI): each animal graded by the arrow the panel
		// shows for it, the deer by the herds of the spawn areas in range, the rest by the animals in
		// range; then the trap, graded by how often it would catch something.
		private static string Hunting(HunterBuilding hunter, Vector3 centre, Vector2 at, float radius) {
			var animals = Game.animalManager;
			if (animals == null) return null;
			var parts = new List<string>();
			foreach (var type in Animals) {
				var mark = type == AnimalGroupDefinition.AnimalType.Deer ? DeerMark(animals, centre, at, radius)
					: animals.GetAnimalResourceBreakpointByCount(type, animals.GetNumAnimalsInRadius(type, at, radius, checkEachAnimal: false));
				int level = Grade(mark.spriteToUse);
				if (level <= 0) continue; // the lowest arrow: none in range
				string name = type == AnimalGroupDefinition.AnimalType.Deer
					? FarthestSight.Game.GameText.Get("AnimalDisplayName_Deer")
					: FarthestSight.Game.GameText.Get("ResourceInfo_Title_" + type);
				parts.Add(Loc.T("map.place.value", new { label = name, value = Loc.T("map.workarea.grade." + level) }));
			}
			if (parts.Count == 0) parts.Add(Loc.T("map.workarea.no_game"));
			var traps = animals.trappingSettings.trapChevronDefs; // a struct of the game's
			if (traps != null && traps.Count > 0) {
				int days = animals.CalculateTrappingCarcassSpawnIntervalInDays(at, radius, null, hunter.gameObject.scene.IsValid() ? hunter : null);
				Sprite sprite = null;
				for (int i = 0; i < traps.Count; i++)
					if (i == traps.Count - 1 || days <= traps[i].breakpoint) { sprite = traps[i].spriteToUse; break; }
				int level = Grade(sprite);
				if (level >= 0)
					parts.Add(Loc.T("map.place.value", new { label = FarthestSight.Game.GameText.Get("ResourceInfo_Title_AnimalTrap"), value = Loc.T("map.workarea.grade." + level) }));
			}
			return Spoken.Join(parts);
		}

		// The deer's arrow, worked out as the panel does: a step for any herd, and more for each
		// herd's size against the game's breakpoints for deer.
		private static AnimalManager.ResourceBreakpoint DeerMark(AnimalManager animals, Vector3 centre, Vector2 at, float radius) {
			var type = AnimalGroupDefinition.AnimalType.Deer;
			int step = 0;
			var widgets = Game.assetMapManager != null && Game.assetMapManager.uiAssetMap != null ? Game.assetMapManager.uiAssetMap.widgetMap : null;
			int[] breaks = widgets != null ? widgets.GetResourceChevronBreakpoints("deer") : null;
			var spot = new Vector3(at.x, centre.y, at.y);
			foreach (var area in animals.GetAllAnimalSpawnAreasInRange(spot, radius, onlyThoseWithAnimals: true)) {
				if (area == null || area.animalGroup == null || area.animalGroup.animalType != type) continue;
				if (step == 0) step++;
				int count = area.GetAnimalCount();
				if (count == 0 || breaks == null) continue;
				int j = 0;
				while (j < breaks.Length && count >= breaks[j]) j++;
				step += j;
			}
			int most = animals.GetBreakpointCount(type);
			return animals.GetAnimalResourceBreakpoint(type, Mathf.Clamp(step, 0, Mathf.Max(0, most - 1)));
		}

		// The panel's arrows, by their pictures (the desirability arrows): two down, one down, one
		// up, two up, three up, as grades 0 to 4. -1 for a picture not known.
		private static int Grade(Sprite arrow) {
			switch (arrow != null ? arrow.name : null) {
				case "DesirabilityDown02": return 0;
				case "DesirabilityDown01": return 1;
				case "DesirabilityUp01": return 2;
				case "DesirabilityUp02": return 3;
				case "DesirabilityUp03": return 4;
				default: return -1;
			}
		}

		// As the forager's panel (ForagingManager.DisplayForagingData): each kind of forage graded
		// none to high by how fast it grows back, then the developed land.
		private static string Foraging(Vector2 at, float radius) {
			var foraging = Game.foragingManager;
			if (foraging == null) return null;
			var sources = foraging.GetForagingSourcesInRange(at, radius);
			int total = sources?.Count ?? 0;
			var shown = foraging.ConvertForagingSourcesToDisplayData(sources, out float decline, showEmptyResources: false);
			var parts = new List<string>();
			foreach (var item in shown) {
				float sum = item.Value.replenishRateSum;
				int level = sum < foraging.replenishmentCutoff_Low ? 0 : sum < foraging.replenishmentCutoff_Mid ? 1 : sum < foraging.replenishmentCutoff_High ? 2 : 3;
				if (level == 0) continue;
				parts.Add(Loc.T("map.place.value", new { label = FarthestSight.Game.GameText.Get(item.Key) ?? item.Key, value = Loc.T("map.workarea.grade." + level) }));
			}
			if (parts.Count == 0) parts.Add(Loc.T("map.workarea.no_forage"));
			float developed = total > 0 ? decline / total * 100f : 0f;
			parts.Add(Loc.T("map.place.value", new {
				label = FarthestSight.Game.GameText.Get("ForagerPlacementHUD_DevelopedLand"),
				value = Mathf.RoundToInt(developed) + "%",
			}));
			return Spoken.Join(parts);
		}

		// The panel the game shows now: the placement panel's while placing, the manager's own
		// while a work area is moved.
		private static T Hud<T>(string placementField, object manager, string managerField) where T : Component {
			var ghost = PlacementMode.CurrentGhost;
			T hud = ghost != null && ghost.placeableHUDUI != null ? Traverse.Create(ghost.placeableHUDUI).Field(placementField).GetValue<T>() : null;
			if (hud != null && hud.gameObject.activeInHierarchy) return hud;
			hud = manager != null ? Traverse.Create(manager).Field(managerField).GetValue<T>() : null;
			return hud != null && hud.gameObject.activeInHierarchy ? hud : null;
		}

		// A panel's lines in order, a "Label:" line joined to the value after it.
		private static string Panel(Component hud) {
			if (hud == null) return null;
			var parts = new List<string>();
			string label = null;
			foreach (var text in hud.GetComponentsInChildren<TMP_Text>()) {
				if (text.name.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0) continue;
				string line = TextUtil.StripRichText(UiText.Of(text));
				if (string.IsNullOrWhiteSpace(line)) continue;
				if (label != null) {
					parts.Add(Loc.T("map.place.value", new { label, value = line }));
					label = null;
				} else if (TextUtil.EndsWithColon(line)) {
					label = TextUtil.WithoutColon(line).Trim();
				} else {
					parts.Add(line);
				}
			}
			if (label != null) parts.Add(label);
			return Spoken.Join(parts);
		}
	}

	/// <summary>
	/// The map while the game moves a work area (<c>Input_MoveWorkArea</c>, from a building's
	/// "Retarget Building Work Area"). The area's middle follows the cursor's cell, as it follows
	/// the game's mouse; each move reads what the area would hold there. Space or Enter set it
	/// there with the game's click; Escape is the game's, which puts it back.
	/// </summary>
	internal sealed class WorkAreaMode: FollowingMode {
		private readonly Input_MoveWorkArea _state;
		private Func<string> _pending;
		private bool _pendingInterrupts;
		private int _pendingSince;

		internal WorkAreaMode(Input_MoveWorkArea state) {
			_state = state ?? throw new ArgumentNullException(nameof(state));
		}

		internal override bool Follows(StackState state) => ReferenceEquals(state, _state);

		private WorkArea Area => Traverse.Create(_state).Field("workArea").GetValue<WorkArea>();

		/// <summary>The work area the map is moving now, or null.</summary>
		internal static WorkArea Moving => SettlementMap.Modes.Current is WorkAreaMode mode ? mode.Area : null;

		private Building Building => Area != null ? Area.building : null;

		private string Name {
			get {
				var building = Building;
				return building != null ? FarthestSight.Game.GameNames.Of(building) ?? building.displayName : null;
			}
		}

		public override void OnEnter() {
			Aim();
			Defer(() => Spoken.Join(Name, WorkAreaSurvey.Radius(Building), SettlementMap.Cursor.Describe()), interrupt: false);
		}

		public override void OnLeave(MapModeEnd end) {
			GamePointer.Release();
			_pending = null;
		}

		public override bool OnKey(string actionKey) {
			switch (actionKey) {
				case Placement.Actions.Place:
				case Placement.Actions.Finish:
					Set();
					return true;
			}
			return false;
		}

		public override bool OnCursorSpeech(Func<string> speech) {
			Aim();
			Defer(speech, interrupt: true);
			return true;
		}

		// Escape is the game's: the area goes back where it was.
		public override bool OnCancel() {
			var machine = FarthestSight.Game.FfState.Manager.inputManager.inputStateMachine;
			machine.PushGlobalSignal(new EscapeSignal());
			Tts.Speak(Loc.T("map.workarea.kept"), interrupt: true);
			return true;
		}

		internal override void Tick() {
			Aim();
			// The game moves the area under the mouse on its next update; the panels follow.
			if (_pending == null || Time.frameCount - _pendingSince < 2) return;
			var pending = _pending;
			_pending = null;
			Tts.Speak(pending(), _pendingInterrupts);
		}

		/// <summary>The readout's lead: what the area would hold with its middle on the cursor.</summary>
		internal string Facts() {
			var area = Area;
			if (area == null) return null;
			return WorkAreaSurvey.Describe(Building, area.GetCenter(), area.GetRadius());
		}

		private void Defer(Func<string> speech, bool interrupt) {
			_pending = speech;
			_pendingInterrupts = interrupt;
			_pendingSince = Time.frameCount;
		}

		private void Aim() => GamePointer.Aim(MapGrid.Center(SettlementMap.Cursor.Position));

		private void Set() {
			Aim();
			var machine = FarthestSight.Game.FfState.Manager.inputManager.inputStateMachine;
			GamePointer.Clicking(() => machine.PushGlobalSignal(new Mouse0PressedSignal()));
			Tts.Speak(Loc.T("map.workarea.moved"), interrupt: true);
		}
	}
}
