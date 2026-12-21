using System;
using System.Collections.Generic;
using FarthestSight.Events.Core;
using FarthestSight.UI.Controls;
using HarmonyLib;

namespace FarthestSight.Events {
	/// <summary>
	/// The guided start's objectives, the checklist at the side of the screen, spoken as the game
	/// changes it: a task ticked off ("Done: Build a Well"), and a new objective with its tasks.
	/// Every change goes through <c>UIBlurbObjectives.UpdateAllObjectives</c>; after it, what is
	/// done and what is current is compared with what it was, by the game's ids. The call made
	/// while a save loads only takes the state, as does any while a settlement's first seconds are
	/// quiet. The patch is undone in <see cref="Dispose"/>.
	/// </summary>
	internal static class Objectives {
		private const string HarmonyId = "farthestsight.events.objectives";
		private static HarmonyLib.Harmony _harmony;

		// The panel the state below belongs to, and that state: the ids of the tasks done, and of
		// the objectives current (their names' keys).
		private static int _panel;
		private static readonly HashSet<string> _done = new HashSet<string>();
		private static readonly HashSet<string> _current = new HashSet<string>();

		internal static void Install() {
			if (_harmony != null) return;
			_harmony = new HarmonyLib.Harmony(HarmonyId);
			try {
				var method = AccessTools.Method(typeof(UIBlurbObjectives), "UpdateAllObjectives");
				_harmony.Patch(method, postfix: new HarmonyMethod(typeof(Objectives), nameof(Postfix)));
			} catch (Exception e) {
				Main.Log?.Error("[events] objectives patch failed: " + e);
				Dispose();
			}
		}

		internal static void Dispose() {
			if (_harmony == null) return;
			try {
				_harmony.UnpatchSelf();
			} catch (Exception e) {
				Main.Log?.Error("[events] objectives unpatch failed: " + e);
			}
			_harmony = null;
			_panel = 0;
			_done.Clear();
			_current.Clear();
		}

		private static void Postfix(UIBlurbObjectives __instance, bool loading) {
			try {
				if (__instance == null || !SettingsManager.guidedStart) return;
				bool fresh = __instance.GetInstanceID() != _panel;
				_panel = __instance.GetInstanceID();
				// The game's state, now, before anything is said.
				var done = new List<UIBlurbObjectives.BlurbSubObjective>();
				Done(__instance.objectivesCopy, done);
				Done(__instance.sideObjectivesCopy, done);
				var current = new List<UIBlurbObjectives.BlurbObjective>();
				if (__instance.gameObject.activeSelf) {
					if (__instance.currentObjective != null && __instance.objectiveText.gameObject.activeSelf) current.Add(__instance.currentObjective);
					if (__instance.currentSideObjective != null && __instance.sideObjectiveText.gameObject.activeSelf) current.Add(__instance.currentSideObjective);
				}
				bool speak = !fresh && !loading && !GameEvents.Quiet;
				foreach (var task in done) {
					string id = task.guid.ToString();
					if (_done.Add(id) && speak)
						GameEvents.Raise(GameEvents.Objective, Loc.T("events.objective.done", new { task = Game.AdaptedText.Task(__instance, task) }), null, null);
				}
				var now = new HashSet<string>();
				foreach (var objective in current) {
					// Most objectives leave the game's id empty: the name's key tells them apart.
					string id = objective.objectiveTag;
					now.Add(id);
					if (!_current.Contains(id) && speak) Announce(__instance, objective);
				}
				_current.Clear();
				_current.UnionWith(now);
				if (fresh || loading) {
					// Taken anew: only what the game has now counts as done.
					_done.Clear();
					foreach (var task in done) _done.Add(task.guid.ToString());
				}
			} catch (Exception e) {
				LogOnce.Error("[events] objectives", e);
			}
		}

		// A new objective: its name and its tasks not yet done, spoken; its subheading kept after.
		private static void Announce(UIBlurbObjectives panel, UIBlurbObjectives.BlurbObjective objective) {
			var lm = panel.localizationManager;
			var parts = new List<string> { lm.Localize(objective.objectiveTag) };
			if (objective.subObjectives != null)
				foreach (var task in objective.subObjectives)
					if (task != null && !task.subObjectiveComplete) parts.Add(Game.AdaptedText.Task(panel, task));
			string sub = string.IsNullOrEmpty(objective.objectiveSubheaderTag) ? null : lm.Localize(objective.objectiveSubheaderTag);
			GameEvents.Raise(GameEvents.Objective, Loc.T("events.objective.new", new { objective = Spoken.Join(parts.ToArray()) }), sub, null);
		}

		private static void Done(List<UIBlurbObjectives.BlurbObjective> objectives, List<UIBlurbObjectives.BlurbSubObjective> into) {
			if (objectives == null) return;
			foreach (var objective in objectives) {
				if (objective?.subObjectives == null) continue;
				foreach (var task in objective.subObjectives)
					if (task != null && task.subObjectiveComplete) into.Add(task);
			}
		}
	}
}
