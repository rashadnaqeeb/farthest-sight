using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Map;
using FarthestSight.Panels;
using FarthestSight.Screens;
using FarthestSight.Screens.Mod;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Hud {
	/// <summary>
	/// Every villager by what they do (Shift+W): the idle first, then a group for each profession
	/// with its count, laborers first. In a group a line for each villager: name, what they are doing and at
	/// what, where they are, and where their work is while they are still on the way to it. Enter puts the map's
	/// cursor on the villager.
	///
	/// The idle of every profession are one group, so what each passes the time with is heard only
	/// inside it. Children and the disabled do not work, and stay under their own names.
	///
	/// Read live: a villager who takes up work moves from the idle to their profession.
	/// </summary>
	internal sealed class JobsScreen: ModScreen {
		public override string Key => "hud.jobs";
		public override string ScreenName => Loc.T("hud.bind.jobs");

		internal static void RegisterInput() =>
			SettlementMap.Keys.Register("hud.jobs", "hud.bind.jobs", () => {
				if (SettlementMap.Loaded) ScreenManager.Current?.PushChild(new JobsScreen());
			}).AddBinding(UnityEngine.InputSystem.Key.W, shift: true);

		public override void Build(GraphBuilder b) {
			var idle = new List<Villager>();
			var working = new Dictionary<string, List<Villager>>();
			var all = FfState.Manager?.resourceManager?.villagersRO;
			if (all != null)
				foreach (var villager in all) {
					if (villager == null || villager.isDead || villager.occupation == null) continue;
					if (Idle(villager)) {
						idle.Add(villager);
						continue;
					}
					string profession = villager.GetOccupationString() ?? "";
					if (!working.TryGetValue(profession, out var list)) working[profession] = list = new List<Villager>();
					list.Add(villager);
				}
			Group(b, "jobs:idle", GameText.Get("VillagerStateCategory_Idle"), idle, true);
			string laborer = GameText.Get("VillagerOccupation_Laborer");
			var professions = new List<string>(working.Keys);
			professions.Sort((a, z) => a == z ? 0 : a == laborer ? -1 : z == laborer ? 1
				: string.Compare(a, z, System.StringComparison.CurrentCulture));
			foreach (string profession in professions) Group(b, "jobs:" + profession, profession, working[profession], false);
		}

		private void Group(GraphBuilder b, string key, string name, List<Villager> villagers, bool idle) {
			// With nobody idle the line still says so; there is nothing in it to open.
			if (villagers.Count == 0) {
				b.AddItem(ControlId.Structural(key), GraphNodes.Text(() => Spoken.Join(name, "0")));
				return;
			}
			var id = ControlId.Structural(key);
			int count = villagers.Count;
			b.BeginGroup(id, GraphNodes.Group(() => Spoken.Join(name, count.ToString()), searchInside: true));
			if (b.IsExpanded(id))
				foreach (var villager in villagers) {
					var who = villager;
					b.AddItem(ControlId.Referenced(who, "jobs.villager:" + who.GetInstanceID()),
						GraphNodes.Button(() => Line(who, idle), () => GoTo(who)));
				}
			b.EndGroup();
		}

		// What the game counts as idle time, without what it only counts there for want of a better
		// place: standing guard, holding a position, the wounded, the sick, orders of the player's.
		private static bool Idle(Villager villager) {
			switch (villager.GetOccupation()) {
				case VillagerOccupation.Occupation.Child:
				case VillagerOccupation.Occupation.Disabled:
				case VillagerOccupation.Occupation.Deserter:
					return false;
			}
			if (Bedridden(villager)) return false;
			var state = villager.GetState();
			switch (state) {
				case VillagerState.State.Guarding:
				case VillagerState.State.HoldingPosition:
				case VillagerState.State.ManualMoveToDestination:
				case VillagerState.State.WaitingOnManualCommand:
				case VillagerState.State.WaitingForWagonTask:
				case VillagerState.State.Wounded:
				case VillagerState.State.Vomiting:
				case VillagerState.State.DesertingVillage:
				case VillagerState.State.MeetingUpToDesert:
					return false;
			}
			return VillagerState.StateToStateGroup(state, villager.GetStateTag()) == VillagerState.StateCategory.Idle;
		}

		private static bool Bedridden(Villager villager) => villager.immuneSystem != null && villager.immuneSystem.isBedridden;

		// "Ada, Building, Fletcher's Shop, 12, 4" at work; on the way, "Ada, Building, 8, 3, to Fletcher's
		// Shop, 12, 4". An idle one has a profession to say, and no work to name.
		private static string Line(Villager villager, bool idle) {
			if (villager == null) return null;
			var cell = MapGrid.CellOf(villager.transform.position);
			string here = cell != null ? MapGrid.Coordinates(cell.Value) : null;
			var (work, at, arrived) = idle ? default : Work(villager);
			string going = !arrived && (work ?? at) != null ? Loc.T("hud.jobs.going", new { place = Spoken.Join(work, at) }) : null;
			return Spoken.Join(villager.villagerName,
				idle ? villager.GetOccupationString() : null,
				Bedridden(villager) ? TextUtil.StripRichText(GameText.Get("UIVillagerCell_LifeStatus_Bedridden")) : null,
				TextUtil.StripRichText(villager.GetStateString()),
				arrived ? work : null, here, going);
		}

		// Where the step of a villager's task under way takes them: the name of the place when it has
		// one, its coordinates, and whether they are there.
		private static (string name, string at, bool arrived) Work(Villager villager) {
			var task = villager.taskReceiverComponent != null ? villager.taskReceiverComponent.currentTask : null;
			if (task?.subTasksRO == null || !(task.GetStartedSubTask() is PathingSubTask step)) return default;
			GameObject target = null;
			Vector3 at;
			if (step is PathToObjSubTask toThing) {
				target = toThing.primaryPathingTarget;
				if (target == null) return default;
				at = target.transform.position;
			} else if (step is PathToWorkObjToWorkSubTask toWork && !toWork.workObjTarget.IsNull()) {
				target = toWork.workObjTarget.gameObject;
				at = target.transform.position;
			} else if (step is PathToPointSubTask toPoint && toPoint.pathToPointModule != null && toPoint.pathToPointModule.hasAssignedPoint) {
				at = toPoint.pathToPointModule.pointToPathTo;
			} else return default;
			var cell = MapGrid.CellOf(at);
			return (SelectionNames.Of(target), cell != null ? MapGrid.Coordinates(cell.Value) : null, step.hasArrived);
		}

		// To where the villager is now, not where the line last said.
		private void GoTo(Villager villager) {
			var cell = villager != null ? MapGrid.CellOf(villager.transform.position) : null;
			if (cell == null) {
				ControlNodes.Refuse(() => Loc.T("panels.open.gone"));
				return;
			}
			Close();
			SettlementMap.Cursor.JumpTo(cell.Value);
		}
	}
}
