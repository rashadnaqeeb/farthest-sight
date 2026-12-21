using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using FarthestSight.UI.Tooltips;
using UnityEngine;

namespace FarthestSight.Panels {
	/// <summary>
	/// The game's villager picker (<c>UIVillagerList</c>), opened by a building's empty worker
	/// place: "Select A Villager To Employ At ...". The villagers are a list, a line each: name,
	/// profession, schooling, bedridden, health, happiness, warmth, diet, commute; Space opens what
	/// the happiness is made of. Enter employs the villager: the game's selection
	/// of the row, then its Confirm button. The second stop holds the game's sort buttons, each
	/// named by its column, and the rest. Escape presses Cancel.
	///
	/// The game draws only the rows on screen, so the rows are read from the list's data, not from
	/// its cells.
	/// </summary>
	public sealed class VillagerListScreen: ViewScreen<UIVillagerList> {
		public override string Key => "panel.villagers";
		public override int Layer => Layers.Panel + 30;

		protected override UIVillagerList Locate() {
			if (FfState.Scene != FfState.GameScene) return null;
			// The manager makes the window on first use; read the instance only, never make it.
			return FfState.Manager?.uiManager?.windowManager?.villagerListInstance;
		}

		protected override bool IsShown(UIVillagerList view) => view.isOpen && view.gameObject.activeInHierarchy;

		protected override string Title(UIVillagerList view) => UiText.Of(view.titleText);

		protected override Component CloseControl(UIVillagerList view) => view.cancelButton != null ? view.cancelButton : view.closeButton;

		protected override void Build(GraphBuilder b, UIVillagerList view) {
			b.BeginStop("villagers");
			var all = view.allVillagerData;
			if (all != null)
				for (int i = 0; i < all.Count; i++) {
					var data = all[i];
					var villager = data?.villager;
					if (villager == null) continue;
					var node = GraphNodes.Text(() => Line(data));
					node.OnActivate = () => Employ(view, villager);
					node.OnDetails = () => Details.OpenPage(doc => Happiness(doc, villager));
					b.AddItem(ControlId.Referenced(villager, "villager:" + villager.GetInstanceID()), node);
				}
			b.BeginStop("controls");
			var reader = new ViewReader(b);
			reader.Skip(view.villagerScrollView, view.titleText);
			// A sort button is a bare image beside its column's name, or inside the name's own
			// object: the name is the button's.
			foreach (var sort in new[] { view.sortByNameButton, view.sortByProfButton, view.sortByEducationButton, view.sortByStatusButton, view.sortByCommuteButton }) {
				if (sort == null || !sort.gameObject.activeInHierarchy) continue;
				var label = sort.transform.parent.GetComponentInChildren<TMPro.TMP_Text>();
				if (label == null) continue;
				var button = sort;
				var node = ControlNodes.Button(sort, () => Loc.T("panels.villagers.sort", new { column = UiText.Of(label) }))
					// The list is another stop: pressing says who is first in it now.
					.WithResult(() => view.allVillagerData != null && view.allVillagerData.Count > 0 ? Line(view.allVillagerData[0]) : null);
				if (label.transform == sort.transform.parent) {
					reader.At(label, () => b.AddItem(ControlNodes.Id(button), node));
				} else {
					reader.Skip(label);
					reader.Use(sort, node);
				}
			}
			reader.Read(view.transform);
		}

		private static string Line(UIVillagerData data) {
			var villager = data.villager;
			if (villager == null) return null;
			string bedridden = villager.immuneSystem != null && villager.immuneSystem.isBedridden ? GameText.Get("UIVillagerCell_LifeStatus_Bedridden") : null;
			float commute = data.commuteDist;
			string distance = commute < float.MaxValue ? FfState.Manager?.localizationManager?.Localize("UIVillagerCell_CommuteDist", commute) : null;
			return Spoken.Join(data.villagerName, villager.occupation?.GetOccupationString(), data.educationLabel,
				TextUtil.StripRichText(bedridden), Bars(villager.villagerHealth), distance);
		}

		// The row's four bars, with the numbers of their tooltips: "Health: 90%, Happiness: 75%".
		private static string Bars(VillagerHealth health) {
			if (health == null) return null;
			return Spoken.Join(Bar("VillagerWindow_HealthLabel", health.health), Bar("VillagerWindow_HappinessLabel", health.happiness),
				Bar("VillagerWindow_WarmthLabel", health.exposure), Bar("VillagerWindow_DietLabel", health.diet));
		}

		private static string Bar(string term, float share) =>
			GameText.Get(term)?.Trim() + " " + SpecialTooltips.Percent(share);

		// What the happiness bar's tooltip breaks happiness down to (UIVillagerStatus). The game fills
		// it for the rows on screen only, so the mod reads the same numbers from the villager.
		private static void Happiness(DetailsDoc doc, Villager villager) {
			var health = villager != null ? villager.villagerHealth : null;
			if (health == null) return;
			doc.Heading(Bar("VillagerWindow_HappinessLabel", health.happiness));
			doc.Line(Bar("VillagerWindow_HappinessShoesLabel", health.happinessShoes));
			doc.Line(Bar("VillagerWindow_HappinessClothesLabel", health.happinessClothes));
			doc.Line(Bar("VillagerWindow_HappinessLuxuryLabel", health.happinessLuxury));
			doc.Line(Bar("VillagerWindow_HappinessFoodLabel", health.happinessFood));
			doc.Line(Bar("VillagerWindow_HappinessHealthLabel", health.happinessHealth));
			doc.Line(Bar("VillagerWindow_HappinessGriefLabel", health.happinessGrief));
			doc.Line(Bar("VillagerWindow_HappinessBeerLabel", health.happinessBeer));
			doc.Line(Bar("VillagerWindow_HappinessEntertainmentLabel", health.happinessEntertainment));
			doc.Line(Bar("VillagerWindow_HappinessSpiritualityLabel", health.happinessSpirituality));
			doc.Line(Bar("VillagerWindow_HappinessShelterCapacityLabel", health.happinessShelterCap));
			doc.Line(Bar("VillagerWindow_HappinessCleanlinessLabel", health.happinessCleanliness));
			var manager = FfState.Manager != null ? FfState.Manager.happinessManager : null;
			if (manager != null) doc.Line(Bar("VillagerWindow_HappinessStrategicPlanningLabel", manager.GetDisplayStrategicBonusEffect(villager)));
		}

		// The row picked as the game's cell click picks it, then the game's Confirm. The rows are
		// drawn only on screen, so the pick goes through the list's own handler, after scrolling
		// to the row as the game does.
		private static void Employ(UIVillagerList view, Villager villager) {
			var all = view.allVillagerData;
			int index = all.FindIndex(d => d.villager == villager);
			if (index < 0) return;
			view.villagerScrollView.ScrollTo(index, 0f);
			view.OnCellClicked(index);
			ControlNodes.Click(view.confirmButton);
		}
	}
}
