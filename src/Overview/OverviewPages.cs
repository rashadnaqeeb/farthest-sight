using FarthestSight.Game;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using FarthestSight.UI.Tooltips;
using FarthestSight.UI.Tooltips;
using UnityEngine.UI;

namespace FarthestSight.Overview {
	/// <summary>How each page of the town overview is read.</summary>
	internal static class OverviewPages {
		internal static void Read(GraphBuilder b, UITownOverview w, UnityEngine.GameObject content) {
			if (w.currentTab == UITownOverview.OverviewTab.HAPPINESS) Mood(b, w.happinessHeaderComp);
			Reader(b, w.currentTab, content).Read(content.transform);
			// Two of the window's own buttons, which the game draws beside its title.
			var relocate = w.relocateButton != null ? w.relocateButton.GetComponentInChildren<Button>() : null;
			if (relocate != null) b.Button(relocate, () => GameText.Get("BuildingInfo_ButtonRelocate"));
			if (w.helpToggle != null) b.Toggle(w.helpToggle, () => GameText.Get("Label_Hints"));
		}

		// The head of the happiness page, which the game keeps outside the page: how many villagers
		// are at each level of happiness, then the four rates their happiness changes.
		private static void Mood(GraphBuilder b, UIHappinessHeader header) {
			if (header == null) return;
			var graph = header.GetComponentInChildren<UIHappinessGraph>(false);
			if (graph != null) new ViewReader(b).Read(graph.transform);
			foreach (var rate in new[] { header.workRateText, header.birthRateText, header.immigrationRateText, header.combatEffectivenessText }) {
				var row = rate != null ? rate.transform.parent : null;
				if (row != null) b.Line(row, () => RowTexts(row, " "));
			}
		}

		// The town's page: the Town Center and its upgrade under its name, then the game's three
		// boxes, each under its title.
		private static void Town(GraphBuilder b, ViewReader reader, UnityEngine.Transform content) {
			var center = content.GetComponentInChildren<UIBuildingProgressionSimple>(false);
			if (center != null)
				reader.At(center, () => {
					b.PushContext(GameText.Get("BuildersData_DisplayName_TownCenter"));
					var inside = new ViewReader(b);
					Panels.PanelSections.Upgrades(b, inside, center.transform);
					foreach (var text in center.GetComponentsInChildren<TMPro.TMP_Text>(false))
						if (text.name == "BuildingText") inside.Skip(text);
					// The next tier's picture is a button that does nothing: only its words count.
					foreach (var button in center.GetComponentsInChildren<Button>(false)) {
						if (button == center.upgradeButton || button == center.buildsiteButton) continue;
						var picture = button;
						inside.At(picture, () => {
							if (Spoken.Texts(picture.transform) != null) b.Line(picture, () => Spoken.Texts(picture.transform));
						});
					}
					inside.Read(center.transform);
					b.PopContext();
				});
			foreach (var part in content.GetComponentsInChildren<UnityEngine.Transform>(false)) {
				if (part.name != "TitleBar" || part.parent == null) continue;
				var title = UiText.First(part);
				if (title == null) continue;
				var bar = part;
				reader.At(part.parent, () => {
					b.PushContext(UiText.Of(title));
					var inside = new ViewReader(b).Skip(bar)
						// A need the villagers are unhappy about, and the game's sentence on it.
						.On<UIOverviewWarning>(warning => b.Line(warning, () => Spoken.Join(warning.title,
							warning.dataProvider != null && warning.dataProvider.gameObject.activeInHierarchy
								? TooltipSources.FirstRow(warning.dataProvider).name : null)));
					foreach (var needs in bar.parent.GetComponentsInChildren<UIBasicNeedsDisplay>(false)) Panels.PanelSections.Titled(b, inside, needs.transform);
					foreach (var time in bar.parent.GetComponentsInChildren<UIStateBreakdownGraph>(false)) Panels.PanelSections.Titled(b, inside, time.transform);
					inside.Read(bar.parent);
					b.PopContext();
				});
			}
		}

		// The settlement's stores, under the items: a kind of store with one building is a line
		// ("Stockyard: 0/1,500"); with several it is a group with their number, closed until Right
		// opens it, a line for each building. Then the homes' stocks, and how worn the food,
		// clothing and equipment are: groups too, the first with the game's count of full homes.
		private static void Stores(GraphBuilder b, ViewReader reader, UIResourcesInStorageWindow_Details_Global stores) {
			foreach (var tip in new[] { stores.stockyardTooltipProvider, stores.storageDepotTooltipProvider, stores.storehouseTooltipProvider,
				stores.rootCellarTooltipProvider, stores.granaryTooltipProvider }) {
				if (tip == null) continue;
				var its = tip;
				reader.At(its, () => {
					int count = its.toolTipRowValues.Count;
					if (count < 2) {
						b.Line(its, () => {
							var (name, value) = TooltipSources.FirstRow(its);
							return value != null ? WithoutNumber(name) + ": " + value : name;
						});
						return;
					}
					Rows(b, its, () => Spoken.Join(WithoutNumber(TooltipSources.FirstRow(its).name), its.toolTipRowValues.Count.ToString("N0")), 0);
				});
			}
			foreach (var tip in new[] { stores.stockedSheltersTooltipProvider, stores.spoilageTooltipProvider, stores.clothingTooltipProvider, stores.equipmentTooltipProvider }) {
				if (tip == null) continue;
				var its = tip;
				reader.At(its, () => Rows(b, its, () => {
					var (name, value) = TooltipSources.FirstRow(its);
					return value != null ? name + " " + value : TextUtil.WithoutColon(name);
				}, 1));
			}
		}

		// "Stockyard (1):" without the number the game gives each building of a kind.
		private static string WithoutNumber(string name) {
			int at = name != null ? name.LastIndexOf(" (") : -1;
			return at > 0 ? name.Substring(0, at) : TextUtil.WithoutColon(name);
		}

		// A tooltip as a group: its rows, from one on, as lines.
		private static void Rows(GraphBuilder b, GenericTooltipDataProvider tip, System.Func<string> label, int from) {
			var id = ControlId.Referenced(tip, "rows:" + tip.GetInstanceID());
			b.BeginGroup(id, GraphNodes.Group(label, searchInside: true));
			if (b.IsExpanded(id))
				for (int i = from; i < tip.toolTipRowKeyNames.Count; i++) {
					int row = i;
					b.Line("rows:" + tip.GetInstanceID() + ":" + row, () => {
						if (row >= tip.toolTipRowKeyNames.Count) return null;
						string name = tip.toolTipRowKeyNames[row]?.Trim();
						return row < tip.toolTipRowValues.Count ? name + " " + tip.toolTipRowValues[row] : name;
					});
				}
			b.EndGroup();
		}

		internal static void Read(GraphBuilder b, UITownOverview w, UnityEngine.GameObject content) {
			if (w.currentTab == UITownOverview.OverviewTab.HAPPINESS) Mood(b, w.happinessHeaderComp);
			Reader(b, w.currentTab, content).Read(content.transform);
			// Two of the window's own buttons, which the game draws beside its title.
			var relocate = w.relocateButton != null ? w.relocateButton.GetComponentInChildren<Button>() : null;
			if (relocate != null) b.Button(relocate, () => GameText.Get("BuildingInfo_ButtonRelocate"));
			if (w.helpToggle != null) b.Toggle(w.helpToggle, () => GameText.Get("Label_Hints"));
		}

		// The head of the happiness page, which the game keeps outside the page: the four rates the
		// villagers' happiness changes, then how many of them are at each level of happiness. (Those
		// are filled in a moment after the page opens, so they cannot be where it opens.)
		private static void Mood(GraphBuilder b, UIHappinessHeader header) {
			if (header == null) return;
			foreach (var rate in new[] { header.workRateText, header.birthRateText, header.immigrationRateText, header.combatEffectivenessText }) {
				var row = rate != null ? rate.transform.parent : null;
				if (row != null) b.Line(row, () => RowTexts(row, " "));
			}
			var graph = header.GetComponentInChildren<UIHappinessGraph>(false);
			if (graph != null) new ViewReader(b).Read(graph.transform);
		}

		// The town's page: the Town Center and its upgrade under its name, then the game's three
		// boxes, each under its title.
		private static void Town(GraphBuilder b, ViewReader reader, UnityEngine.Transform content) {
			var center = content.GetComponentInChildren<UIBuildingProgressionSimple>(false);
			if (center != null)
				reader.At(center, () => {
					b.PushContext(GameText.Get("BuildersData_DisplayName_TownCenter"));
					var inside = new ViewReader(b);
					Panels.PanelSections.Upgrades(b, inside, center.transform);
					foreach (var text in center.GetComponentsInChildren<TMPro.TMP_Text>(false))
						if (text.name == "BuildingText") inside.Skip(text);
					// The next tier's picture is a button that does nothing: only its words count.
					foreach (var button in center.GetComponentsInChildren<Button>(false)) {
						if (button == center.upgradeButton || button == center.buildsiteButton) continue;
						var picture = button;
						inside.At(picture, () => {
							if (Spoken.Texts(picture.transform) != null) b.Line(picture, () => Spoken.Texts(picture.transform));
						});
					}
					inside.Read(center.transform);
					b.PopContext();
				});
			foreach (var part in content.GetComponentsInChildren<UnityEngine.Transform>(false)) {
				if (part.name != "TitleBar" || part.parent == null) continue;
				var title = UiText.First(part);
				if (title == null) continue;
				var bar = part;
				reader.At(part.parent, () => {
					b.PushContext(UiText.Of(title));
					var inside = new ViewReader(b).Skip(bar)
						// A need the villagers are unhappy about, and the game's sentence on it.
						.On<UIOverviewWarning>(warning => b.Line(warning, () => Spoken.Join(warning.title,
							warning.dataProvider != null && warning.dataProvider.gameObject.activeInHierarchy
								? TooltipSources.FirstRow(warning.dataProvider).name : null)));
					foreach (var needs in bar.parent.GetComponentsInChildren<UIBasicNeedsDisplay>(false)) Panels.PanelSections.Titled(b, inside, needs.transform);
					var travel = content.GetComponent<UITownCenterOverview>()?.travellingSlider;
					foreach (var time in bar.parent.GetComponentsInChildren<UIStateBreakdownGraph>(false)) {
						inside.Skip(travel);
						Panels.PanelSections.Titled(b, inside, time.transform, travel);
					}
					foreach (var health in bar.parent.GetComponentsInChildren<UITownHealthQuickView>(false)) {
						Under(b, inside, health.activeDiseasesTitle, health.activeDiseasesLayoutGroup);
						Under(b, inside, health.diseaseRisksTitle, health.diseaseRiskLayoutGroup);
					}
					inside.Read(bar.parent);
					b.PopContext();
				});
			}
		}

		// A title and the list under it.
		private static void Under(GraphBuilder b, ViewReader reader, TMPro.TMP_Text title, UnityEngine.Component list) {
			if (title == null || list == null) return;
			reader.Skip(title).At(list, () => {
				b.PushContext(UiText.Of(title));
				for (int i = 0; i < list.transform.childCount; i++) reader.Read(list.transform.GetChild(i));
				b.PopContext();
			});
		}

		// The settlement's stores, under the items: a kind of store with one building is a line
		// ("Stockyard: 0/1,500"); with several it is a group with their number, closed until Right
		// opens it, a line for each building. Then the homes' stocks, and how worn the food,
		// clothing and equipment are: groups too, the first with the game's count of full homes.
		private static void Stores(GraphBuilder b, ViewReader reader, UIResourcesInStorageWindow_Details_Global stores) {
			foreach (var tip in new[] { stores.stockyardTooltipProvider, stores.storageDepotTooltipProvider, stores.storehouseTooltipProvider,
				stores.rootCellarTooltipProvider, stores.granaryTooltipProvider }) {
				if (tip == null) continue;
				var its = tip;
				reader.At(its, () => {
					int count = its.toolTipRowValues.Count;
					if (count < 2) {
						b.Line(its, () => {
							var (name, value) = TooltipSources.FirstRow(its);
							return value != null ? WithoutNumber(name) + ": " + value : name;
						});
						return;
					}
					Rows(b, its, () => Spoken.Join(WithoutNumber(TooltipSources.FirstRow(its).name), its.toolTipRowValues.Count.ToString("N0")), 0);
				});
			}
			foreach (var tip in new[] { stores.stockedSheltersTooltipProvider, stores.spoilageTooltipProvider, stores.clothingTooltipProvider, stores.equipmentTooltipProvider }) {
				if (tip == null) continue;
				var its = tip;
				reader.At(its, () => Rows(b, its, () => {
					var (name, value) = TooltipSources.FirstRow(its);
					return value != null ? name + " " + value : TextUtil.WithoutColon(name);
				}, 1));
			}
		}

		// "Stockyard (1):" without the number the game gives each building of a kind.
		private static string WithoutNumber(string name) {
			int at = name != null ? name.LastIndexOf(" (") : -1;
			return at > 0 ? name.Substring(0, at) : TextUtil.WithoutColon(name);
		}

		// A tooltip as a group: its rows, from one on, as lines.
		private static void Rows(GraphBuilder b, GenericTooltipDataProvider tip, System.Func<string> label, int from) {
			var id = ControlId.Referenced(tip, "rows:" + tip.GetInstanceID());
			b.BeginGroup(id, GraphNodes.Group(label, searchInside: true));
			if (b.IsExpanded(id))
				for (int i = from; i < tip.toolTipRowKeyNames.Count; i++) {
					int row = i;
					b.Line("rows:" + tip.GetInstanceID() + ":" + row, () => {
						if (row >= tip.toolTipRowKeyNames.Count) return null;
						string name = tip.toolTipRowKeyNames[row]?.Trim();
						return row < tip.toolTipRowValues.Count ? name + " " + tip.toolTipRowValues[row] : name;
					});
				}
			b.EndGroup();
		}

		internal static ViewReader Reader(GraphBuilder b, UITownOverview.OverviewTab tab, UnityEngine.GameObject content) {
			var reader = new ViewReader(b);
			if (tab == UITownOverview.OverviewTab.TOWN) Town(b, reader, content.transform);
			// The policies under their kind.
			reader.On<UIPolicyOverview>(page => Policies(b, page));
			// The soldiers of each arm, then each company under its name.
			reader.On<UISoldierOverviewUnitCategory>(arm => {
				b.PushContext(UiText.Of(arm.categoryNameText));
				new ViewReader(b).Read(arm.soldierUnitTotalsParent);
				b.PopContext();
			});
			reader.On<UISoldierOverviewMilitaryCompany>(company => Company(b, company));
			// A need: its score, and the game's sentence on it. What the game shows of it under the
			// mouse, what the villagers want and what to build, is on Space.
			reader.On<UIHappinessEntry>(entry => b.Line(entry, () => Spoken.Join(
					TextUtil.WithoutColon(UiText.Of(entry.happinessTypeText)) + ": " + UiText.Of(entry.happinessPercentText), UiText.Of(entry.happinessInfoText)))
				.WithDetails(Details.OfText(() => MoodDetails(entry))));
			var slim = content.GetComponent<UIResourcesInStorageWindow_Slim>();
			if (slim != null) {
				// The view options are buttons with a check mark: read as switches.
				Check(b, reader, slim.showEmptyItemsButton, slim.showEmptyItemsCheckmark);
				Check(b, reader, slim.showEmptyItemsLastButton, slim.showEmptyItemsLastCheckmark);
				// The page's title, the whole count, and "Select Item For More Info:".
				var total = slim.totalItemCountText;
				var titles = total != null ? total.transform.parent.Find("Header Area") : null;
				if (titles != null) reader.Skip(titles);
				if (total != null) reader.At(total, () => b.Line(total, () => GameText.Get("ResourcesWindow_Details_ItemDegredation_Total") + " " + UiText.Of(total)));
				foreach (var stores in content.GetComponentsInChildren<UIResourcesInStorageWindow_Details_Global>(false)) Stores(b, reader, stores);
				// The page's title, the whole count, and "Select Item For More Info:".
				var total = slim.resourceTotalText;
				var titles = total != null ? total.transform.parent.Find("Header Area") : null;
				if (titles != null) reader.Skip(titles);
				if (total != null) reader.At(total, () => b.Line(total, () => GameText.Get("ResourcesWindow_Details_ItemDegredation_Total") + " " + UiText.Of(total)));
				foreach (var stores in content.GetComponentsInChildren<UIResourcesInStorageWindow_Details_Global>(false)) Stores(b, reader, stores);
				// The items are always under their categories here: whether the game draws the
				// categories, and in a line or apart, changes nothing.
				foreach (var button in new[] { slim.showCategoriesButton, slim.inlineCategoriesButton })
					if (button != null) reader.Skip(CheckRow(button));
				foreach (var list in new[] { slim.categoryParent, slim.itemParent }) {
					var shown = list;
					if (shown != null) reader.At(shown, () => Items(b, shown));
				}
			}
			// The crop summary: a field is a group, closed until it is opened.
			reader.On<UICropSummarySection>(section => CropField(b, section));
			// Its yield is drawn as two groups, the label with its colon and the two numbers: one
			// line, "Estimated Yearly Yield: 0 / 0".
			var crops = content.GetComponent<UICropSummary>();
			var yield = crops != null && crops.estimatedYieldTotal != null ? crops.estimatedYieldTotal.transform.parent : null;
			var yieldRow = yield != null ? yield.parent : null;
			if (yieldRow != null && yieldRow.childCount == 2 && yieldRow.GetChild(1) == yield) {
				var label = yieldRow.GetChild(0);
				reader.At(yieldRow, () => b.Line(yieldRow, () => {
					string name = RowTexts(label, ""), value = RowTexts(yield, " ");
					return name != null && value != null ? name + " " + value : name ?? value;
				}));
			}

			// The professions: the laborers and builders, then a group for each of the game's
			// categories with its count ("Food, 4 of 10"), closed until Right opens it.
			var professions = content.GetComponent<UIProfessionListWindow>();
			var categories = professions != null && professions.hiResObjs != null ? professions.hiResObjs.categoryNameToCategoryUI : null;
			if (categories != null)
				foreach (var pair in categories) {
					var category = pair.Value;
					var root = category?.gameObject != null ? category.gameObject.transform : null;
					if (root == null || root.childCount == 0) continue;
					string name = pair.Key;
					reader.At(root, () => {
						var id = ControlId.Referenced(root, "professions:" + root.GetInstanceID());
						b.BeginGroup(id, GraphNodes.Group(() => Spoken.Join(name,
							Count(category.assignedText, category.availableText, category.bedriddenText)), searchInside: true));
						if (b.IsExpanded(id))
							// The first child is the category's own band.
							for (int i = 1; i < root.childCount; i++) reader.Read(root.GetChild(i));
						b.EndGroup();
					});
				}
			reader.On<UIProfessionListWindowEntry>(entry => {
				var row = Profession(b, entry);
				var advice = Advice(professions, entry);
				if (advice != null) row.WithText(() => UiText.Of(entry.professionText), advice);
				// The laborers' row holds the switch for refilling professions on its own.
				var auto = professions != null ? professions.autoSwapButton : null;
				if (auto != null && auto.transform.IsChildOf(entry.transform) && professions.autoSwapCheckbox != null) {
					var box = auto.transform.parent;
					b.Toggle(auto, () => professions.autoSwapCheckbox.gameObject.activeSelf, () => Spoken.Texts(box));
				}
				var least = professions?.hiResObjs?.laborersMin;
				if (least != null && least.transform.IsChildOf(entry.transform)) LeastLaborers(b, least);
			});
			return reader;
		}

		private static void Policies(GraphBuilder b, UIPolicyOverview page) {
			var inside = new ViewReader(b);
			foreach (var area in page.GetComponentsInChildren<UnityEngine.Transform>(false)) {
				if (area.name != "Title Area" || area.parent == null) continue;
				var title = UiText.First(area);
				if (title == null) continue;
				var bar = area;
				inside.At(area.parent, () => {
					b.PushContext(UiText.Of(title));
					var kind = bar.parent;
					for (int i = 0; i < kind.childCount; i++)
						if (kind.GetChild(i) != bar) new ViewReader(b).Read(kind.GetChild(i));
					b.PopContext();
				});
			}
			for (int i = 0; i < page.transform.childCount; i++) inside.Read(page.transform.GetChild(i));
		}

		// A company: its name, which can be changed, its soldiers of the places its building has, its
		// kinds of soldiers, its cost and strength, then its building, a picture that opens the
		// building's panel. The game draws veterancy as a row of stars filled in part.
		private static void Company(GraphBuilder b, UISoldierOverviewMilitaryCompany c) {
			if (c.militaryCompany == null) return;
			b.PushContext(c.militaryCompany.name);
			b.Add(c.companyNameInputField, () => ControlNodes.NameField(c.companyNameInputField, () => GameText.Get("UIMilitaryCompany_RenameCompany")));
			// The count is drawn inside the name field.
			b.Line(c.soldierCountText.transform.parent, () => Panels.PanelSections.Soldiers(c.soldierCountText, c.soldierCountMaxText));
			var inside = new ViewReader(b).Skip(c.companyNameInputField, c.renameButton);
			inside.On<UISoldierOverviewDivisionInfo>(kind => b.Line(kind, () => Division(kind)));
			var stars = c.veterancyStars.Count > 0 ? c.veterancyStars[0].GetComponentInParent<GenericTooltipDataProvider>() : null;
			if (stars != null)
				inside.At(stars, () => b.Line(stars, () => Panels.PanelSections.Veterancy(c.veterancyStars)).WithDetails(Details.OfControl(stars)));
			var home = c.findBuildingButton;
			if (home != null) inside.Use(home, ControlNodes.Button(home, () => c.militaryCompany?.garrisonBuilding != null ? c.militaryCompany.garrisonBuilding.displayName : null));
			inside.Read(c.transform);
			b.PopContext();
		}

		// A company's soldiers of one kind and what is wrong with any of them, which the game marks with
		// a picture each ("4 Light Infantry, Villager has no shield!..."). A picture is switched off in
		// one of two ways, so the marks are asked for, not whether the pictures show.
		private static string Division(UISoldierOverviewDivisionInfo kind) {
			var marks = kind.alertsDisplay;
			var said = new System.Collections.Generic.List<string> { UiText.Of(kind.unitCountText) + " " + UiText.Of(kind.unitLabelText) };
			void Mark(bool on, UnityEngine.GameObject icon) {
				var tip = on && icon != null ? icon.GetComponentInChildren<GenericTooltipDataProvider>(true) : null;
				if (tip != null) said.Add(TooltipSources.FirstRow(tip).name);
			}
			if (marks != null) {
				Mark(marks.isWounded, marks.woundedIcon);
				Mark(marks.noMeleeWeapon, marks.noMeleeWeaponIcon);
				Mark(marks.noRangedWeapon, marks.noRangedWeaponIcon);
				Mark(marks.noAmmoItems, marks.noAmmoIcon);
				Mark(marks.noArmorItem, marks.noArmorIcon);
				Mark(marks.noShieldItem, marks.noShieldIcon);
			}
			return Spoken.Join(said.ToArray());
		}

		private static string MoodDetails(UIHappinessEntry entry) {
			var moods = Game.FfState.Manager?.happinessManager;
			if (moods == null || !moods.IsHappinessTypeActive(entry.happinessType)) return null;
			string key = entry.GetCurrentHappinessLevel().detailsLocKey;
			return string.IsNullOrEmpty(key) ? null : GameText.Get(key);
		}

		private static string MoodDetails(UIHappinessEntry entry) {
			var moods = Game.FfState.Manager?.happinessManager;
			if (moods == null || !moods.IsHappinessTypeActive(entry.happinessType)) return null;
			string key = entry.GetCurrentHappinessLevel().detailsLocKey;
			return string.IsNullOrEmpty(key) ? null : GameText.Get(key);
		}

		private static void Check(GraphBuilder b, ViewReader reader, Button button, Image mark) {
			if (button == null || mark == null) return;
			// A box beside its words ("Auto-Refill Professions"): the row is the switch.
			var row = CheckRow(button);
			if (row != button.transform) reader.At(row, () => b.Toggle(button, () => mark.gameObject.activeSelf, () => Spoken.Texts(row)));
			else reader.At(button, () => b.Toggle(button, () => mark.gameObject.activeSelf));
		}

		// The row of a box and its words, or the button itself when it has words of its own.
		private static UnityEngine.Transform CheckRow(Button button) {
			var row = button.transform.parent;
			return row != null && row.GetComponentsInChildren<Selectable>(true).Length == 1 && string.IsNullOrWhiteSpace(ControlLabels.Of(button))
				? row : button.transform;
		}

		// The settlement's items: a group for each of the game's categories with its total ("Food,
		// 120"), closed until Right opens it, whether the player has the game draw categories or not.
		// Inside, an item is its name and count, in the game's order; Enter shows its details below.
		private static void Items(GraphBuilder b, UnityEngine.Transform list) {
			var kinds = new System.Collections.Generic.List<string>();
			var items = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<UIResourcesInStorageWindowItem>>();
			foreach (var item in list.GetComponentsInChildren<UIResourcesInStorageWindowItem>(false)) {
				string kind = item.itemInfo?.item?.categoryLocTag;
				if (string.IsNullOrEmpty(kind)) continue;
				if (!items.TryGetValue(kind, out var of)) {
					items[kind] = of = new System.Collections.Generic.List<UIResourcesInStorageWindowItem>();
					kinds.Add(kind);
				}
				of.Add(item);
			}
			// Items run out move to the end of the game's list: the categories keep one order.
			kinds.Sort((x, y) => System.Array.IndexOf(Kinds, x).CompareTo(System.Array.IndexOf(Kinds, y)));
			foreach (string kind in kinds) {
				string tag = kind;
				var id = ControlId.Structural("items:" + tag);
				b.BeginGroup(id, GraphNodes.Group(() => Spoken.Join(GameText.Get(tag), Total(list, tag)), searchInside: true));
				if (b.IsExpanded(id))
					foreach (var item in items[tag]) StorageItem(b, item);
				b.EndGroup();
			}
		}

		// The game's order of categories (UIResourcesInStorageWindow_Slim.StandardSort).
		private static readonly string[] Kinds = {
			"UIResourceCategory_RawMaterials", "UIResourceCategory_Food", "UIResourceCategory_ProducedMaterials", "UIResourceCategory_UsableItems",
		};

		// As the game totals a category: what is in store and not spoken for.
		private static string Total(UnityEngine.Transform list, string kind) {
			uint total = 0;
			foreach (var item in list.GetComponentsInChildren<UIResourcesInStorageWindowItem>(false))
				if (item.itemInfo?.item?.categoryLocTag == kind) total += item.unusedCount;
			return total.ToString("N0");
		}

		// A profession: its name, then assigned of the places for it, and the bedridden among them.
		// Left and Right press the game's minus and plus.
		private static NodeVtable Profession(GraphBuilder b, UIProfessionListWindowEntry entry) {
			System.Func<string> label = () => Spoken.Join(UiText.Of(entry.professionText),
				entry.requiresEducationParent != null && entry.requiresEducationParent.activeInHierarchy
					? Spoken.Texts(entry.requiresEducationParent.transform) : null);
			System.Func<string> value = () => {
				string assigned = UiText.Of(entry.assignedText);
				string available = entry.availableText != null && entry.availableText.gameObject.activeInHierarchy ? UiText.Of(entry.availableText) : null;
				string count = available != null ? Loc.T("overview.profession.count", new { assigned, available }) : assigned;
				string bedridden = entry.bedriddenText != null && entry.bedriddenText.gameObject.activeInHierarchy && entry.bedriddenCount > 0
					? Loc.T("overview.profession.bedridden", new { count = entry.bedriddenCount }) : null;
				return Spoken.Join(count, bedridden);
			};
			bool buttons = entry.assignedUpButton != null && entry.assignedUpButton.gameObject.activeInHierarchy;
			// The builders have a pair of their own: how many are wanted, whoever fills the places.
			var (fewer, more) = Pair(entry, nameof(UIProfessionListWindowEntry.DecreaseDesiredBuilders), nameof(UIProfessionListWindowEntry.IncreaseDesiredBuilders));
			var node = buttons ? b.Stepper(label, value, entry.assignedDownButton, entry.assignedUpButton)
				: fewer != null && more != null ? b.Stepper(label, value, fewer, more)
				: b.Line(entry, () => Spoken.Join(label(), value()));
			if (buttons) {
				var step = node.OnAdjust;
				node.OnAdjust = (sign, large) => {
					// The game's plus stays usable with no laborer left to assign, and does nothing.
					bool none = sign > 0 && entry.assignedUpButton.interactable && entry.entryOccupation != VillagerOccupation.Occupation.Builder
						&& Game.FfState.Manager?.resourceManager?.GetAvailableLaborers() <= 0;
					step(sign, large);
					if (none) ControlNodes.Refuse(() => Loc.T("overview.profession.no_laborers"));
				};
				// Professions refill on their own: the game's reason, on its greyed buttons.
				var tip = entry.assignedUpButton.GetComponent<GenericTooltipDataProvider>();
				node.WithRefusal(() => entry.disabledTooltipAssigned != null && entry.disabledTooltipAssigned.enabled ? UI.TooltipSources.FirstRow(tip).name : null);
			}
			// The list speaks for itself when Enter has opened it, not the number.
			var state = node.StateText;
			int opened = -1;
			if (state != null) node.StateText = () => opened == UnityEngine.Time.frameCount ? null : state();
			node.OnActivate = () => {
				opened = UnityEngine.Time.frameCount;
				Who(UiText.Of(entry.professionText), entry.entryOccupation);
			};
			return node;
		}

		// Enter on a profession lists its villagers and what each is doing, and Enter there selects
		// one. The game has a button without a name on each row, which selects the next of them at
		// each press; which one cannot be told to it, so the pick is the signal it sends.
		private static void Who(string profession, VillagerOccupation.Occupation occupation) {
			var villagers = new System.Collections.Generic.List<Villager>();
			var lines = new System.Collections.Generic.List<string>();
			var all = Game.FfState.Manager?.resourceManager?.villagersRO;
			if (all != null)
				foreach (var villager in all) {
					if (villager == null) continue;
					var its = villager.GetOccupation();
					if (its != occupation && !(Villager.occupationToTransitionOccupation.TryGetValue(occupation, out var turning) && turning == its)) continue;
					villagers.Add(villager);
					lines.Add(Spoken.Join(villager.villagerName, villager.GetStateString()));
				}
			if (villagers.Count == 0) {
				Tts.Speak(GameText.Get("UIMultiselectDropdown_None"), interrupt: true);
				return;
			}
			Screens.ChoiceSubmenuScreen.Open(profession, lines, -1, index => {
				if (villagers[index] != null) Game.FfState.Manager?.inputManager?.SelectVillager(villagers[index], shouldFocus: true, shouldFollow: true);
			});
		}

		// The shown minus and plus of a row, told by what the game has them call.
		private static (Button minus, Button plus) Pair(UIProfessionListWindowEntry row, string down, string up) {
			Button minus = null, plus = null;
			foreach (var button in row.GetComponentsInChildren<Button>(false))
				for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++) {
					string called = button.onClick.GetPersistentMethodName(i);
					if (called == down) minus = button;
					else if (called == up) plus = button;
				}
			return (minus, plus);
		}

		// The laborers kept back when professions refill on their own: a number with the game's minus
		// and plus, named by its tooltip (the game draws "MIN").
		private static void LeastLaborers(GraphBuilder b, TMPro.TMP_Text shown) {
			var part = shown.GetComponentInParent<UIProfessionListWindowEntry>();
			if (part == null) return;
			var (minus, plus) = Pair(part, nameof(UIProfessionListWindow.OnLaborerMinDecreaseeClick), nameof(UIProfessionListWindow.OnLaborerMinIncreaseClick));
			if (minus == null || plus == null) return;
			b.Stepper(() => GameText.Get("ProfessionsWindow_Tooltip_MinimumLaborers"), () => UiText.Of(shown), minus, plus);
		}

		// A category's count, in the words of a profession's.
		private static string Count(TMPro.TMP_Text assigned, TMPro.TMP_Text available, TMPro.TMP_Text bedridden) {
			if (assigned == null || available == null) return null;
			// The game shows the bedridden as "(-2)".
			string ill = UiText.Of(bedridden)?.Trim('(', ')', '-', ' ');
			return Spoken.Join(Loc.T("overview.profession.count", new { assigned = UiText.Of(assigned), available = UiText.Of(available) }),
				string.IsNullOrEmpty(ill) ? null : Loc.T("overview.profession.bedridden", new { count = int.TryParse(ill, out int n) ? n : 0 }));
		}

		// The laborers' and builders' numbers turn orange when there are too few and red at none, and
		// each colour has a tooltip that says so. The laborers' also gives the number the game
		// recommends, whatever the colour. Null for any other profession.
		private static System.Func<string> Advice(UIProfessionListWindow window, UIProfessionListWindowEntry entry) {
			var shown = window != null ? window.editorInterfaceObjects : null;
			if (shown == null) return null;
			if (entry.entryOccupation == VillagerOccupation.Occupation.Laborer)
				return () => {
					var resources = Game.FfState.Manager?.resourceManager;
					string advised = resources == null ? null
						: resources.localizationManager.Localize("ProfessionsWindow_Laborer_RecommendedCount", resources.GetRecommendedLaborers());
					string few = Shows(shown.laborersCriticalInfoTooltip) ? GameText.Get("ProfessionsWindow_LaborersCritical_Tooltip")
						: Shows(shown.laborersLowInfoTooltip) ? GameText.Get("ProfessionsWindow_LaborersLow_Tooltip") : null;
					return few != null ? few + "\n" + advised : advised;
				};
			if (entry.entryOccupation == VillagerOccupation.Occupation.Builder)
				return () => Shows(shown.buildersCriticalInfoTooltip) ? GameText.Get("ProfessionsWindow_BuildersCritical_Tooltip")
					: Shows(shown.buildersLowInfoTooltip) ? GameText.Get("ProfessionsWindow_BuildersLow_Tooltip") : null;
			return null;
		}

		private static bool Shows(UnityEngine.Component mark) => mark != null && mark.gameObject.activeSelf;

		// A field of the crop summary (UICropSummarySection). The game draws each as a band: its
		// name and size, its workers, a bar for each year of its rotation, its diseases, and
		// buttons. Here a field is one group, "Crop Field #3, 9 x 9, Workers 4 / 4, Max Workers: 8",
		// closed until Right opens it: a town has dozens of fields, and what is closed is not read.
		// Inside: each year as a line ("Year I, Beans March to May"), the diseases, then the game's
		// button. The game draws one year until its Expand button is pressed; here opening the group
		// is what expands it, so all three are read and the button is left out. Years are edited in
		// the field's own panel, which Go to Crop Field opens; the summary's Clear Selected Crop has nothing to act on here and is left out.
		private static void CropField(GraphBuilder b, UICropSummarySection section) {
			var field = section.dataHandler != null && !section.dataHandler.Equals(null) ? section.dataHandler.gameObject : null;
			// By the field, not the row: the game hands its rows out again as fields come and go.
			var id = ControlId.Referenced(section, "crops.field:" + (field != null ? field.GetInstanceID() : section.GetInstanceID()));
			b.BeginGroup(id, GraphNodes.Group(() => CropFieldName(section)));
			if (b.IsExpanded(id)) {
				if (section.scheduleBars != null)
					foreach (var bar in section.scheduleBars) {
						if (bar == null) continue;
						var year = bar;
						b.AddItem(ControlNodes.Id(year), GraphNodes.Text(() => Panels.CropRotation.YearLine(year)));
					}
				if (section.diseasePanel != null) new ViewReader(b).Read(section.diseasePanel);
				b.Button(section.findFieldButton);
			}
			b.EndGroup();
		}

		private static string CropFieldName(UICropSummarySection section) {
			string width = UiText.Of(section.fieldWidth), depth = UiText.Of(section.fieldDepth);
			string size = !string.IsNullOrEmpty(width) && !string.IsNullOrEmpty(depth) ? width + " x " + depth : null;
			// The game shows the workers as an icon and two numbers: named by its own word for them.
			string workers = section.workerCountText != null
				? GameText.Get("UIFertilityHUD_Title_NumWorkers") + " " + RowTexts(section.workerCountText.transform.parent, " ") : null;
			// "Max Workers", ":" and the number are three texts.
			string max = section.workerCountMaxText != null ? RowTexts(section.workerCountMaxText.transform.parent, "") : null;
			return Spoken.Join(UiText.Of(section.fieldName), size, workers, max);
		}

		// A row's shown texts as they read on screen, with a space before a number.
		private static string RowTexts(UnityEngine.Transform row, string between) {
			if (row == null) return null;
			var said = new System.Text.StringBuilder();
			foreach (var text in row.GetComponentsInChildren<TMPro.TMP_Text>(false)) {
				string part = UiText.Of(text);
				if (string.IsNullOrEmpty(part)) continue;
				if (said.Length > 0) said.Append(between.Length > 0 || char.IsDigit(part[0]) ? " " : "");
				said.Append(part);
			}
			return said.Length > 0 ? said.ToString() : null;
		}

		private static void StorageItem(GraphBuilder b, UIResourcesInStorageWindowItem item) {
			var button = item.GetComponent<Button>();
			System.Func<string> label = () => Spoken.Join(
				ItemNames.Of(item.itemInfo?.item),
				UiText.Of(item.resourceAmountText),
				item.isProductionLimitedVisible ? GameText.Get("ResourcesWindow_ProductionDetails_Status_Halted") : null,
				item.noStorageForItem ? GameText.Get("ResourcesWindow_Details_NoStorageDepots") : null);
			// Without the game's tooltip: it repeats this, then says on every item that a click sets
			// production limits.
			if (button != null) b.AddItem(ControlNodes.Id(button), GraphNodes.Button(label, () => ControlNodes.Click(button)));
			else b.Line(item, label);
		}
	}
}
