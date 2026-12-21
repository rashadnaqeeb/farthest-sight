using System.Collections.Generic;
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
	/// place: "Select A Villager To Employ At ...". The villagers are a group for each profession, laborers first, since
	/// a town has hundreds; in it a line each, in the game's order: name, schooling, bedridden, health, happiness, warmth, diet, commute; Space opens what
	/// the happiness is made of. Enter employs the villager: the game's selection
	/// of the row, then its Confirm button. The second stop holds the game's sort buttons, each
	/// named by its column. Escape presses Cancel, and Confirm does nothing without a row picked, so
	/// neither is listed.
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
			b.BeginStop("villagers").PushList(GameText.Get("ResourcesWindow_Description_villagers"));
			foreach (var pair in ByProfession(view.allVillagerData)) {
				string profession = pair.Key;
				var villagers = pair.Value;
				var id = ControlId.Structural("profession:" + profession);
				b.BeginGroup(id, GraphNodes.Group(() => Spoken.Join(profession, villagers.Count.ToString()), searchInside: true));
				if (b.IsExpanded(id))
					foreach (var data in villagers) {
						var shown = data;
						var villager = data.villager;
						var node = GraphNodes.Text(() => Line(shown, false));
						node.OnActivate = () => Employ(view, villager);
						node.OnDetails = () => Details.OpenPage(doc => Happiness(doc, villager));
						b.AddItem(ControlId.Referenced(villager, "villager:" + villager.GetInstanceID()), node);
					}
				b.EndGroup();
			}
			b.PopContext();
			b.BeginStop("controls").PushList(Loc.T("panels.villagers.sort"));
			var reader = new ViewReader(b);
			reader.Skip(view.villagerScrollView, view.titleText, view.confirmButton, view.cancelButton, view.closeButton);
			// A sort button is a bare image beside its column's name, or inside the name's own
			// object: the name is the button's.
			foreach (var sort in new[] { view.sortByNameButton, view.sortByProfButton, view.sortByEducationButton, view.sortByStatusButton, view.sortByCommuteButton }) {
				if (sort == null || !sort.gameObject.activeInHierarchy) continue;
				var label = sort.transform.parent.GetComponentInChildren<TMPro.TMP_Text>();
				if (label == null) continue;
				var button = sort;
				var node = ControlNodes.Button(sort, () => UiText.Of(label))
					// The list is another stop: pressing says who is first in it now.
					.WithResult(() => view.allVillagerData != null && view.allVillagerData.Count > 0 ? Line(view.allVillagerData[0], true) : null);
				if (label.transform == sort.transform.parent) {
					reader.At(label, () => b.AddItem(ControlNodes.Id(button), node));
				} else {
					reader.Skip(label);
					reader.Use(sort, node);
				}
			}
			reader.Read(view.transform);
			b.PopContext();
		}

		// The villagers by profession: laborers, who have no workplace to leave, then the others by name.
		private static List<KeyValuePair<string, List<UIVillagerData>>> ByProfession(List<UIVillagerData> all) {
			var groups = new Dictionary<string, List<UIVillagerData>>();
			if (all != null)
				foreach (var data in all) {
					if (data?.villager == null) continue;
					string profession = data.villager.occupation?.GetOccupationString() ?? "";
					if (!groups.TryGetValue(profession, out var list)) groups[profession] = list = new List<UIVillagerData>();
					list.Add(data);
				}
			string laborer = GameText.Get("VillagerOccupation_Laborer");
			var sorted = new List<KeyValuePair<string, List<UIVillagerData>>>(groups);
			sorted.Sort((a, z) => a.Key == z.Key ? 0 : a.Key == laborer ? -1 : z.Key == laborer ? 1
				: string.Compare(a.Key, z.Key, System.StringComparison.CurrentCulture));
			return sorted;
		}

		private static string Line(UIVillagerData data, bool profession) {
			var villager = data.villager;
			if (villager == null) return null;
			string bedridden = villager.immuneSystem != null && villager.immuneSystem.isBedridden ? GameText.Get("UIVillagerCell_LifeStatus_Bedridden") : null;
			float commute = data.commuteDist;
			string distance = commute < float.MaxValue ? FfState.Manager?.localizationManager?.Localize("UIVillagerCell_CommuteDist", commute) : null;
			return Spoken.Join(data.villagerName, profession ? villager.occupation?.GetOccupationString() : null, data.educationLabel,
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
