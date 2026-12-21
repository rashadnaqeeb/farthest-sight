using System.Linq;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Panels {
	/// <summary>
	/// The window a barracks' Recruit button opens over its panel. The company's room comes first,
	/// then each kind of soldier the building takes as one stepper: how many to recruit, what one
	/// costs now and each month, how many the company has of them, if any, and what they are. Left and Right press the
	/// game's minus and plus; at the end the game's reason is said (no room, gold, villagers, horses,
	/// or a building the kind needs). Then the button that recruits them, which closes the window.
	///
	/// A screen of its own, so the panel under it keeps its place. The game shows and hides the
	/// window by its canvas and has no key for it: Escape presses its close button.
	/// </summary>
	public sealed class RecruitScreen: ViewScreen<UIRecruitmentWindow> {
		public override string Key => "panel.recruit";
		public override int Layer => Layers.Panel + 6;

		protected override UIRecruitmentWindow Locate() => null;

		protected override UIRecruitmentWindow Resolve() => Of(SelectionScreen.Open() as UIBuildingInfoWindow_New);

		/// <summary>The Recruit window of a barracks' panel, open or not; null for any other building.</summary>
		internal static UIRecruitmentWindow Of(UIBuildingInfoWindow_New panel) {
			var company = panel != null && panel.occupancyInfo != null ? panel.occupancyInfo.recruitmentInfo : null;
			return company != null ? company.recruitmentPopupWindow : null;
		}

		protected override bool IsShown(UIRecruitmentWindow view) =>
			view.gameObject.activeInHierarchy && view.canvas != null && view.canvas.enabled;

		protected override string Title(UIRecruitmentWindow view) {
			var title = view.transform.Find("GenericTopBar_EditableTitle/TitleArea/Title Area/Text Area/Text");
			return title != null ? UiText.Of(title.GetComponent<TMPro.TMP_Text>()) : GameText.Get("UIMilitaryCompany_RecruitButton");
		}

		protected override Component CloseControl(UIRecruitmentWindow view) =>
			view.GetComponentsInChildren<UnityEngine.UI.Button>(false).FirstOrDefault(button => button.name == "CloseButton");

		protected override void Build(GraphBuilder b, UIRecruitmentWindow view) {
			b.BeginStop("recruit");
			b.Line("recruit.room", () => Room(view));
			foreach (var option in view.recruitmentInfoOptions) Option(b, view, option);
			b.Button(view.trainButton).NoDescription()
				.WithResult(() => Room(view))
				.WithRefusal(() => Reasons(view));
		}

		// "Units: 4 / 12 (+3)": the soldiers there are, the most there can be, and those chosen.
		private static string Room(UIRecruitmentWindow view) =>
			PanelSections.SoldiersNow(view.recruitmentInfoOptions.Sum(option => option.soldierCount));

		private static void Option(GraphBuilder b, UIRecruitmentWindow view, UIRecruitmentInfoOption option) {
			var node = b.Stepper(() => UiText.Of(option.typeNameText), () => option.soldierCount.ToString(),
				option.soldierCountDecrease, option.soldierCountIncrease);
			node.WithValue(() => Spoken.Join(
				GameText.Get("BuildingInfo_RecruitmentCost") + " " + UiText.Of(option.trainingCostText),
				GameText.Get("RecurringExpense_Frequency_Monthly") + " " + UiText.Of(option.upkeepCostText),
				option.currentSoldierCount > 0 ? GameText.Get("MilitaryCompanyButton_Units") + ": " + option.currentSoldierCount : null), live: false);
			// What the kind is, and why it cannot be recruited: the tooltip of its picture.
			if (view.soldierTrainingLocalization.TryGetValue(option.soldierType, out var about)) node.WithControlDetails(about.tooltip);
			int way = 0;
			node.WithRefusal(() => way > 0 || option.soldierCountMax == 0 ? Reason(option) : null);
			var step = node.OnAdjust;
			if (step != null) node.OnAdjust = (sign, large) => {
				way = sign;
				step(sign, large);
			};
		}

		// Why no more of this kind can be recruited, as on the game's plus. Where the reason is a
		// building, the plus sometimes names the wrong one ("A Barracks is required" for a kind that needs
		// a Fort: the text is not made again when the window is used again), so it is made here.
		private static string Reason(UIRecruitmentInfoOption option) {
			var company = (SelectionScreen.Open() as UIBuildingInfoWindow_New)?.occupancyInfo?.recruitmentInfo;
			if (company == null || !company.soldierTypeDataToFailureReason.TryGetValue(option.soldierType, out var reason)
				|| reason != TrainFailureReason.TrainingBuilding) return option.maxReason;
			string building = GameText.Get("BuildersData_DisplayName_" + option.soldierType.trainingBuilding.buildingIdentifier);
			string needed = GameText.Get("SoldierManagement_TrainFailureReason_TrainingBuilding");
			return building != null && needed != null ? string.Format(needed, building) : option.maxReason;
		}

		// Why no soldier can be recruited: the reasons of the kinds, each once. Nothing when one can
		// be, and none is chosen yet.
		private static string Reasons(UIRecruitmentWindow view) {
			var shown = view.recruitmentInfoOptions.Where(option => option.gameObject.activeSelf).ToList();
			return shown.Any(option => option.soldierCountMax > 0) ? null
				: Spoken.Join(shown.Select(Reason).Where(reason => !string.IsNullOrEmpty(reason)).Distinct().ToArray());
		}
	}
}
