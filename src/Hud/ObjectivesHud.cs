using FarthestSight.Map;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Hud {
	/// <summary>
	/// The guided start's objectives as a HUD stop, while the game shows them: the objective, its
	/// subheading when it has one, then its tasks a line each, done or not; then the side objective
	/// the same way. Read from the game's objective data, as the panel draws it, since the panel's
	/// rows are rebuilt on every change.
	/// </summary>
	internal static class ObjectivesHud {
		private static UIBlurbObjectives _panel;

		internal static void RegisterHud() {
			SettlementMap.Hud.Add("objectives", 150, b => {
				if (_panel == null) _panel = Object.FindObjectOfType<UIBlurbObjectives>(true);
				var panel = _panel;
				if (panel == null || !panel.gameObject.activeInHierarchy || !SettingsManager.guidedStart) return;
				Objective(b, panel, panel.currentObjective, panel.objectiveText, panel.objectiveSubheader);
				Objective(b, panel, panel.currentSideObjective, panel.sideObjectiveText, panel.sideObjectiveSubheader);
			});
		}

		private static void Objective(GraphBuilder b, UIBlurbObjectives panel, UIBlurbObjectives.BlurbObjective objective,
			TMPro.TextMeshProUGUI title, TMPro.TextMeshProUGUI subheader) {
			if (objective == null || title == null || !title.gameObject.activeInHierarchy) return;
			string tag = objective.objectiveTag;
			var lm = panel.localizationManager;
			b.Line("objective:" + tag, () => Loc.T("hud.objective", new { name = lm.Localize(tag) }));
			if (subheader != null && subheader.transform.parent.gameObject.activeInHierarchy)
				b.Line("objective.sub:" + tag, () => UiText.Of(subheader));
			if (objective.subObjectives == null) return;
			foreach (var task in objective.subObjectives) {
				if (task == null) continue;
				var t = task;
				b.Line("task:" + t.guid, () => {
					string text = TextUtil.StripRichText(panel.LocalizeSubObjective(t));
					return t.subObjectiveComplete ? Loc.T("hud.objective.done", new { task = text }) : text;
				});
			}
		}
	}
}
