using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using FarthestSight.UI.Tooltips;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Panels {
	/// <summary>
	/// What a selection panel contains: the window read in its own order by the generic reader,
	/// with the parts it cannot read alone declared here.
	///
	/// - A workshop's recipes: the game lays them out in columns (what is made, from what, the
	///   work rate); each recipe is one line here, "Meat 30, Pelts 2 from Carcasses 1, Work Rate:
	///   80%", and a slider where the game lets the player set the share of each.
	/// - An item icon: its name and its count.
	/// - A worker or resident: their name and what they are doing; Enter selects them, as the
	///   game's click does.
	/// </summary>
	internal static class PanelSections {
		internal static void Build(GraphBuilder b, UISelectedObjectInfoWindow view) {
			if (view is UIBuildingInfoWindow_New building) {
				BuildingPanel(b, building);
				return;
			}
			if (view is UICropInfoWindowGameLayer) {
				CropField(b, view.transform, view.targetObject);
				return;
			}
			b.BeginStop("panel");
			Alerts.Declare(b, view.targetObject);
			var reader = Reader(b);
			// A resource's name, a field only a pet's window lets the player change: greyed, it only
			// repeats the panel's title.
			if (view is UIHarvestableResourceWindow harvest && harvest.nameInputField != null && !harvest.nameInputField.interactable)
				reader.Skip(harvest.nameInputField);
			else if (view is UIHarvestableResourceWindow pet) reader.Skip(pet.nameInputField, pet.editNameButton);
			// A raider's title is a button that only turns the camera to them; the title is spoken.
			if (view is UIRaiderInfo)
				foreach (var button in view.GetComponentsInChildren<Button>(false))
					if (button.transform.parent.name == "TitleArea") reader.Skip(button);
			if (view is UITransportWagonInfoWindow) {
				Wagon(b, view.transform, view.targetObject);
				return;
			}
			if (view is UIGraveyardInfoWindow graves) Graveyard(b, reader, graves);
			if (view is UIRuinsInfoWindow ruins) Ruins(b, reader, ruins);
			if (view is UIHarvestableResourceWindow target) {
				Orders(reader, target);
				reader.Skip(target.relocateButton, target.goToKennelButton);
			}
			if (view is UIHarvestableResourceWindow)
				foreach (string title in new[] { "Yeilds Text", "ProductionTitle" }) Under(b, reader, view.transform, title);
			if (view is UIVillagerWindow_New villager) Villager(b, reader, villager);
			if (view is UIBuildsiteWindow_New site) BuildSite(b, reader, site);
			Upgrades(b, reader, view.transform);
			if (view is UIHarvestableResourceWindow dig)
				Crew(b, reader, view.transform, () => GameText.Get("UIFertilityHUD_Title_NumWorkers"), dig.excavatorsAssignedText, dig.excavatorsAvailableText,
					() => dig.resource != null ? dig.resource.storage : null);
			reader.Read(view.transform);
			// The game draws these two first and names neither: a bush's move, and a pet's button to its
			// home, named by the home. The one to find the pet only moves the camera along with it.
			// A pet without a home (one that came with the settlers) has the button all the same, and it
			// does nothing: left out.
			if (view is UIHarvestableResourceWindow last) {
				if (GraphBuilderControls.Shown(last.relocateButton)) b.Button(last.relocateButton, () => Loc.T("panels.relocate"));
				if (GraphBuilderControls.Shown(last.goToKennelButton) && !string.IsNullOrEmpty(HomeOf(last.targetObject))) b.Button(last.goToKennelButton, () => HomeOf(last.targetObject));
			}
			// A pet's name repeats the panel's title: the field to change it comes last, as a villager's.
			if (view is UIHarvestableResourceWindow { nameInputField: { interactable: true } field })
				b.AddItem(ControlNodes.Id(field), ControlNodes.NameField(field, () => GameText.Get("AssignVillager_Name")));
			if (view is UIBuildsiteWindow_New { salvageButton: not null } built)
				b.Button(built.salvageButton, () => GameText.Get("BuildingInfo_ButtonSalvage"));
		}

		// A transport wagon: its driver under the game's "Driver:", what it carries, what it moved
		// last year, then the game's Salvage, which it draws first. The title is a field nobody can
		// type in, with a text left over from the game's making in it, and is left out.
		private static void Wagon(GraphBuilder b, Transform window, GameObject wagon) {
			b.BeginStop("panel");
			Alerts.Declare(b, wagon);
			Button salvage = null;
			foreach (var button in window.GetComponentsInChildren<Button>(false))
				if (button.name == "SalvageButton") salvage = button;
			var bar = window.GetComponentInChildren<TMPro.TMP_InputField>(false);
			var reader = Reader(b).Skip(bar != null ? bar.transform.parent : null);
			foreach (var text in window.GetComponentsInChildren<TMPro.TMP_Text>(false))
				if (text.name == "Driver Text") {
					var title = text;
					var place = title.transform.parent;
					reader.At(place, () => {
						b.PushSection(TextUtil.WithoutColon(UiText.Of(title)), positions: false);
						Reader(b).Skip(title).Read(place);
						b.PopContext();
					});
				}
			reader.On<UIBuildingInfoWindowStorageModule>(goods => {
				var name = goods.storageNameValue;
				var items = goods.GetComponentsInChildren<UIBuildingInfoWindowStorageModuleItem>(false);
				if (items.Length == 0) {
					b.Line(name, () => Spoken.Join(UiText.Of(name), GameText.Get(
						goods.name.StartsWith("ItemsMoved") ? "UITemple_Controls_RelicSelection_None" : "BuildingsWindow_ThisStorageIsEmpty")));
					return;
				}
				b.PushSection(() => UiText.Of(name) + " " + Total(goods.transform), "goods:" + goods.name, positions: false);
				foreach (var item in items) StorageItem(b, item);
				b.PopContext();
			});
			reader.Read(window);
			if (salvage != null) b.Button(salvage);
		}

		// A graveyard: its room and when it was made, then its Relocate button, which the game draws
		// first. The title is the screen's name.
		private static void Graveyard(GraphBuilder b, ViewReader reader, UIGraveyardInfoWindow w) {
			reader.Skip(w.capacityLabelText, w.capacityValueText, w.graveyardDescrText);
			// The buttons are inside the title.
			reader.At(w.windowLabelText, () => {
				for (int i = 0; i < w.windowLabelText.transform.childCount; i++) Reader(b).Read(w.windowLabelText.transform.GetChild(i));
			});
			b.Line(w.capacityValueText, () => UiText.Of(w.capacityLabelText) + " " + UiText.Of(w.capacityValueText));
			b.Line(w.graveyardDescrText, () => UiText.Of(w.graveyardDescrText));
		}

		private static string HomeOf(GameObject pet) {
			var home = pet != null ? pet.GetComponentInParent<Pet>()?.herd?.homeBuilding : null;
			return home != null ? GameNames.Of(home) : null;
		}

		// The ruins of a building: why it fell, then what building it again costs, which the game
		// shows as icons with a number, then its buttons. The title is the screen's name.
		private static void Ruins(GraphBuilder b, ViewReader reader, UIRuinsInfoWindow w) {
			reader.Skip(w.title);
			// For any other cause the game has only a developer's note.
			var ruins = w.targetObject != null ? w.targetObject.GetComponent<BuildingRuins>() : null;
			if (ruins == null) return;
			if (ruins.reasonForDestroy == Building.DestructionReason.Unknown) reader.Skip(w.destroyedReason);
			foreach (var entry in w.costEntries) reader.Skip(entry.costImage, entry.costText);
			System.Func<string> cost = () => {
				var parts = new List<string>();
				if (ruins != null)
					foreach (var pair in ruins.GetRebuildMaterials())
						if (!(pair.Key is ItemWorkUnit)) {
							string good = ItemNames.Of(pair.Key) + " " + pair.Value;
							parts.Add(Costs.IsShort(pair.Key, pair.Value) ? Costs.Short(good) : good);
						}
				string all = Spoken.Join(parts);
				return all == null ? null : GameText.Get("ManageBuildingsRebuildCost") + ": " + all;
			};
			if (w.costEntries.Length > 0 && cost() != null) reader.At(w.costEntries[0], () => b.Line("panel.rebuild", cost));
		}

		// The buttons that order a resource harvested, cleared, culled or dug up, and the one that
		// takes the order back. The game swaps them in place at a press, so focus goes to the one that
		// came: taking the order back says which order stands, which its words do not. (A dig shows its workers and progress instead.)
		private static void Orders(ViewReader reader, UIHarvestableResourceWindow w) {
			var buttons = new List<Button>();
			foreach (var field in OrderButtons) {
				var place = field(w);
				buttons.Add(place != null ? place.GetComponentInChildren<Button>(true) : null);
			}
			foreach (var button in buttons) {
				if (button == null) continue;
				var node = ControlNodes.Button(button);
				if (button == buttons[0])
					node.WithValue(() => w.resource == null || w.resource is SalvagingResource || w.resource is RelicExtractionResource ? null
						: w.resource.setToBeCleared ? Loc.T("map.cell.marked.clear")
						: w.resource.IsSetToBeHarvested() ? Loc.T("map.cell.marked.harvest") : null);
				reader.Use(button, node.ThenFocus(() => buttons.Find(other => other != null && other.gameObject.activeInHierarchy)));
			}
		}

		// The order they are looked for in after a press: taking an order back first.
		private static readonly HarmonyLib.AccessTools.FieldRef<UIHarvestableResourceWindow, GameObject>[] OrderButtons = {
			OrderButton("removeAsTargetObj"), OrderButton("cancelCullFruitTreeObj"), OrderButton("harvestResourceObj"),
			OrderButton("cullFruitTreeObj"), OrderButton("excavationObj"), OrderButton("deleteObj"),
		};

		private static HarmonyLib.AccessTools.FieldRef<UIHarvestableResourceWindow, GameObject> OrderButton(string field) =>
			HarmonyLib.AccessTools.FieldRefAccess<UIHarvestableResourceWindow, GameObject>(field);

		// ---- a building ----

		// A building's panel. The first stop is the building: how it stands, what it is and its
		// switches, then its upgrade, then what can be done with it (the game's title bar: name,
		// relocate, salvage, the previous and next of its kind). Then a barracks' company, and each of
		// the game's folding sections as a stop named by its heading, in the game's order.
		private static void BuildingPanel(GraphBuilder b, UIBuildingInfoWindow_New w) {
			var reader = Reader(b);
			var sections = Sections(w);
			foreach (var (_, part) in sections) reader.Skip(part);
			var company = w.GetComponentInChildren<UIRecruitmentInfo>(false);
			var garrison = w.GetComponentsInChildren<UIGarrisonInfo>(false);
			if (company != null) reader.Skip(company);
			reader.Skip(garrison);
			// Its Recruit window is a screen of its own (RecruitScreen).
			reader.Skip(RecruitScreen.Of(w));
			var bar = w.nameInputField != null ? w.nameInputField.transform.parent : null;
			if (bar != null) reader.Skip(bar);
			var progress = w.buildingProgression;
			var tiers = progress != null && progress.currentTierText != null ? progress.currentTierText.transform.parent : null;
			var upgrading = w.buildsitePanel != null ? w.buildsitePanel.transform.parent : null;
			if (progress != null) reader.Skip(progress);
			if (tiers != null) reader.Skip(tiers, tiers.parent);
			if (upgrading != null) reader.Skip(upgrading);
			reader.Skip(w.upgradePanel);

			b.BeginStop("panel").PushList(TextUtil.WithoutColon(GameText.Get("BuildingInfo_BuildingInfoLabel")));
			b.SetRegion("building");
			Alerts.Declare(b, w.targetObject);
			Top(b, reader, w);
			reader.Read(w.transform);
			// A service building: the homes it reaches.
			var target = w.targetObject != null ? w.targetObject.GetComponent<Building>() : null;
			if (target != null) b.Line("panel.coverage", () => Map.Coverage.Panel(target));

			b.SetRegion("upgrade");
			if (tiers != null && GraphBuilderControls.Shown(progress.currentTierText)) b.Line(tiers, () => Tier(progress));
			var upgrade = Reader(b);
			if (upgrading != null) upgrade.Read(upgrading);
			if (w.upgradePanel != null) upgrade.Read(w.upgradePanel.transform);
			if (progress != null) {
				b.SetRegion(null);
				Upgrades(b, upgrade, progress.transform);
				upgrade.Read(progress.transform);
			}
			b.SetRegion("actions");
			if (bar != null) Actions(b, bar, w);
			b.PopContext();

			if (company != null) Company(b, company, garrison);
			foreach (var (key, part) in sections) Section(b, w, key, part.transform);
		}

		private static void Section(GraphBuilder b, UIBuildingInfoWindow_New w, string key, Transform root) {
			if (!root.gameObject.activeInHierarchy || Empty(root)) return;
			UiText.Under(root, _texts);
			// While Hints is on, the hint is drawn over the storage's heading. It is read after the switch.
			var hint = w.storageHintLocalizeComp != null ? w.storageHintLocalizeComp.transform : null;
			if (hint != null) _texts.RemoveAll(text => text.transform.IsChildOf(hint));
			var heading = _texts.Count > 0 ? _texts[0] : null;
			var inside = Reader(b);
			if (w.helpObjects != null) inside.Skip(w.helpObjects.ToArray());
			if (heading != null) inside.Skip(heading);
			string title = null;
			if (key == "misc") {
				title = MiscTitle(root, out var inner);
				if (inner != null) {
					heading = inner;
					inside.Skip(inner);
				}
			}
			b.BeginStop(key).PushList(title ?? (heading != null ? TextUtil.WithoutColon(UiText.Of(heading)) : null));
			if (key == "occupancy") Occupancy(b, inside, w);
			if (w.shelterNeedsDisplay != null) Titled(b, inside, w.shelterNeedsDisplay.transform);
			var states = w.stateBreakdownGraph;
			var travel = w.travellingSlider;
			if (states != null) {
				// The share of time spent travelling is drawn after the others, outside their title.
				if (travel != null) inside.Skip(travel);
				Titled(b, inside, states.transform, travel);
			}
			inside.Read(root);
			b.PopContext();
		}

		// The game's "Misc." says nothing. Where the section holds one part with a title of its own,
		// that is the name ("inner"); else it is named by what the part is, in the game's words.
		private static string MiscTitle(Transform root, out Graphic inner) {
			inner = null;
			if (_texts.Count > 1) {
				bool title = _texts[1].name.Contains("Title") && _texts.FindAll(t => t.name.Contains("Title")).Count == 1;
				if (title || root.GetComponentInChildren<UIFishingProductivitySubWidget>(false) != null) {
					inner = _texts[1];
					return null;
				}
			}
			bool Has<T>() where T : Component => root.GetComponentInChildren<T>(false) != null;
			if (Has<UIBuildingInfoWindowSubWidgetManufacturingSliders>() || Has<UIBuildingInfoWindowWorkCampPanel>()
				|| Has<UIBuildingInfoWindowWorkCampPanelT2>())
				return GameText.Get("BuildingWindow_Tab_Production");
			if (Has<UISubWidgetMonumentControls>()) return TextUtil.WithoutColon(GameText.Get("UITradingPostWindow_Bonus"));
			if (Has<UISubwidgetGuildHall>()) return GameText.Get("TechTree_Tech077");
			if (Has<UIArboristInfo>()) return GameText.Get("SelectionMode_Trees");
			if (Has<UISubWidgetLivestockStatus>()) return GameText.Get("BuildingWindow_Tab_Livestock");
			if (Has<UISubWidgetAcademyControls>()) return GameText.Get("TechTree_KnowledgePoints");
			if (Has<UISubWidgetTempleControls>()) return GameText.Get("ExpenseManager_Type_Spirituality");
			if (Has<UIPetResident>()) return GameText.Get("BuildingWindow_Tab_Occupancy");
			return null;
		}

		// "Current Tier: 1, Next Tier: 2". With no higher tier the game draws the current one again.
		private static string Tier(UIBuildingProgressionSimple progress) {
			var info = progress.building != null ? progress.building.GetComponent<BuildingUpgradeInfo>() : null;
			bool more = info != null && info.upgradeRequirement != null && info.upgradeRequirement.upgradedPrefab != null;
			return Spoken.Join(UiText.Of(progress.currentTierText), more ? ShownText(progress.maxTierText) : null);
		}

		// The title bar's buttons. The name is a field the game shows greyed where the building
		// cannot be renamed: then it only repeats the panel's title. The arrows beside it select the
		// previous or next building of this kind.
		private static void Actions(GraphBuilder b, Transform bar, UIBuildingInfoWindow_New w) {
			var reader = Reader(b);
			if (w.nameInputField.interactable) Name(reader, w.nameInputField, w.editNameButton);
			else reader.Skip(w.nameInputField, w.editNameButton);
			var previous = w.cycleBuildingsLeft;
			var next = w.cycleBuildingsRight;
			reader.Skip(previous, next);
			// A storehouse's help switch, which shows the game's hint on storage limits.
			HintsSwitch.At(b, reader, w.helpToggle, w.helpObjects);
			reader.Use(w.relocateButton, ControlNodes.Button(w.relocateButton, () => Loc.T("panels.relocate")));
			reader.Read(bar);
			if (previous != null && previous.gameObject.activeInHierarchy) b.Button(previous, () => Loc.T("panels.cycle.previous"));
			if (next != null && next.gameObject.activeInHierarchy) b.Button(next, () => Loc.T("panels.cycle.next"));
		}

		// A barracks' company: its name, which can be changed, its soldiers out of the most it may
		// have, its cost, efficiency and experience, its buttons, then its soldiers by kind.
		private static void Company(GraphBuilder b, UIRecruitmentInfo c, UIGarrisonInfo[] garrison) {
			b.BeginStop("company").PushList(c.militaryCompanyNameInput != null ? c.militaryCompanyNameInput.text : null);
			var inside = Reader(b);
			Name(inside, c.militaryCompanyNameInput, c.nameChangeButton);
			System.Func<string> banner = () => Banners.Of(c.garrisonsSoldiers?.militaryCompany?.bannerSprite);
			inside.Use(c.changeBannerButton, Banners.Button(c.changeBannerButton, "UIMilitaryCompany_ChangeBannerButton", banner, c.changeBanner));
			if (c.changeBanner != null) inside.At(c.changeBanner, () => Banners.Choice(b, c.changeBanner, banner, c.changeBannerButton));
			if (c.militaryTransfer != null) Transfer(b, inside, c);
			var count = c.soldierCountText != null ? c.soldierCountText.transform.parent : null;
			if (count != null) inside.At(count, () => b.Line(count, () => Soldiers(c.soldierCountText, c.soldierCountMaxText)));
			if (c.veterancyTT != null) inside.At(c.veterancyTT, () => b.Line(c.veterancyTT, () => Veterancy(c.veterancyStars)).WithValueDetails(c.veterancyTT));
			inside.Read(c.transform);
			// The mod's own: the company's formation, which the game sets only by a mouse drag.
			if (c.garrisonsSoldiers?.militaryCompany != null)
				b.AddItem(ControlId.Structural("company:formation"), FarthestSight.UI.GraphNodes.Button(() => Loc.T("combat.formation.open"),
					() => Combat.FormationScreen.Open(c.garrisonsSoldiers?.militaryCompany)));
			foreach (var kind in garrison) {
				var shown = kind;
				b.PushSection(() => Spoken.Join(ShownText(shown.soldierTypeText), ShownText(shown.soldierCountText)), "garrison:" + shown.GetInstanceID());
				Reader(b).Skip(shown.soldierTypeText, shown.soldierCountText).Read(shown.transform);
				b.PopContext();
			}
			b.PopContext();
		}

		// Sending soldiers to another company, a part of the panel that Transfer Soldiers opens. First
		// the company to send them to: the game's two arrows and the name between them are one stepper,
		// with how many it can take, then Confirm. Then a slider for each kind both companies have, how
		// many to send, and Transfer. Focus follows from step to step, and back to the button at the end.
		private static void Transfer(GraphBuilder b, ViewReader inside, UIRecruitmentInfo c) {
			var t = c.militaryTransfer;
			var opener = c.transferButton;
			inside.Use(opener, ControlNodes.Button(opener).ThenFocusId(() => Notice(t.noValidBuildingsToTransferTo, t.nextButton)));
			inside.At(t, () => {
				if (!t.gameObject.activeInHierarchy) return;
				System.Func<string> company = () => Spoken.Join(UiText.Of(t.transferCompanyName),
					GameText.Get("UIMilitaryCompany_TransferableCount") + " " + UiText.Of(t.transferSoldiersAvailableText));
				var reader = Reader(b).Skip(t.previousButton, t.nextButton, t.selectButton, t.executeTransferButton, t.cancelTransferButton);
				if (GraphBuilderControls.Shown(t.nextButton)) {
					b.Stepper(() => GameText.Get("UIMilitaryCompany_TransferButton"), company, t.previousButton, t.nextButton);
					b.Button(t.selectButton).ThenFocus(() => t.sliders.Count > 0 ? t.sliders[0].slider : null);
				}
				reader.Skip(t.transferArea);
				foreach (var kind in t.sliders) {
					var shown = kind;
					reader.Skip(shown.slider, shown.label, shown.value);
					b.Slider(shown.slider, () => UiText.Of(shown.label), () => UiText.Of(shown.value));
				}
				reader.Read(t.transform);
				System.Func<Component> back = () => t.gameObject.activeInHierarchy ? null : opener;
				b.Button(t.executeTransferButton).ThenFocus(back).WithResult(() => SoldiersNow());
				b.Button(t.cancelTransferButton).ThenFocus(back);
			});
		}

		/// <summary>What a choice that has just opened is read from: the game's notice that there is
		/// nothing to choose, when it shows it, else the choice.</summary>
		internal static ControlId Notice(GameObject notice, Component choice) {
			var text = notice != null && notice.activeInHierarchy ? UiText.First(notice.transform) : null;
			return text != null ? GraphBuilderControls.TextId(text) : choice != null ? ControlNodes.Id(choice) : null;
		}

		internal static string Soldiers(TMPro.TMP_Text count, TMPro.TMP_Text most) =>
			GameText.Get("MilitaryCompanyButton_Units") + ": " + UiText.Of(count) + " / " + UiText.Of(most);

		/// <summary>The same for the barracks whose panel is open, from the building: the panel's texts
		/// change a frame after a press. "added" are soldiers chosen and not yet recruited.</summary>
		internal static string SoldiersNow(int added = 0) {
			var target = SelectionScreen.Open()?.targetObject;
			var building = target != null ? target.GetComponent<Building>() : null;
			return building == null ? null : GameText.Get("MilitaryCompanyButton_Units") + ": " + building.workersRO.Count + " / " + building.maxWorkers
				+ (added > 0 ? " (+" + added + ")" : null);
		}

		// The stars filled, out of those drawn ("Veterancy: 0 / 4").
		internal static string Veterancy(List<Image> stars) {
			float full = 0f;
			foreach (var star in stars) full += star.fillAmount;
			return GameText.Get("UIMilitaryCompany_Veterancy") + " " + full.ToString("0.#") + " / " + stars.Count;
		}

		// A folding section that shows nothing but its heading ("Details" with no one working yet).
		private static bool Empty(Transform section) {
			UiText.Under(section, _texts);
			if (_texts.Count > 1) return false;
			return section.GetComponentInChildren<GenericTooltipDataProvider>(false) == null;
		}

		// A game button that only moves the camera to a place: the cursor goes there too, and says
		// where that is.
		internal static NodeVtable Jump(Button button, System.Func<Vector3?> place, System.Func<string> label = null) {
			var node = ControlNodes.Button(button, label);
			node.OnActivate = () => {
				if (!Press.Left(button)) { ControlNodes.Refuse(); return; }
				var at = place();
				var cell = at.HasValue ? Map.MapGrid.CellOf(at.Value) : null;
				if (cell.HasValue) Map.SettlementMap.Cursor.JumpTo(cell.Value);
			};
			return node;
		}

		// Where the building works, or its company's flag: what the game's Jump to Target looks at.
		private static Vector3? Target(UIBuildingInfoWindow_New w) {
			var building = w.building;
			if (building == null) return null;
			var area = building.GetComponent<WorkArea>();
			if (area != null) return area.GetCenter();
			var flag = building is IGarrisonsSoldiers { militaryCompany: not null } soldiers ? soldiers.militaryCompany.currentCombatFlagResource : null;
			return flag != null ? flag.transform.position : (Vector3?)null;
		}

		// The building itself. The build menu's category icon is left out: it says which tab of the
		// build menu the building is in. So is the heading over the description, the stop's name. The
		// production switch is on while the building works: the game's own switch is the reverse,
		// on when work is stopped, and is named by its long tooltip in some buildings.
		private static void Top(GraphBuilder b, ViewReader reader, UIBuildingInfoWindow_New w) {
			reader.Skip(w.buildingCategoryImage);
			if (w.descriptionText != null) reader.Skip(w.descriptionText.transform.parent.Find("Building Info Title Text"));
			Desirability(b, reader, w);
			// What a well, a healer or a beehive adds under the description: a line each.
			var more = w.miscText;
			if (more != null)
				reader.At(more, () => {
					int lines = (more.text ?? "").Split('\n').Length;
					for (int i = 0; i < lines; i++) {
						int at = i;
						b.Line("panel.more:" + at, () => {
							var all = (more.text ?? "").Split('\n');
							return at < all.Length ? TextUtil.StripRichText(all[at]) : null;
						});
					}
				});
			if (w.jumpToTargetButton != null) reader.Use(w.jumpToTargetButton, Jump(w.jumpToTargetButton, () => Target(w)));
			var production = w.productionToggle;
			// Greyed on what never works, a monument or a statue: there it says nothing.
			if (production != null && !production.interactable) reader.Skip(production);
			else if (production != null)
				reader.Use(production, ControlNodes.Toggle(production, () => !production.isOn, () => GameText.Get("BuildingWindow_Tab_Production")));
		}

		// A group of bars under a title ("Basic Needs:", "State Breakdown:"): the title is said on
		// entering its bars, so each bar is heard with it ("Basic Needs, Food: 40%"). "travel" is the
		// share of time spent traveling, which the game draws outside the group of the shares of
		// time: those add up to 100%, and it is measured apart, whatever the villager was doing.
		internal static void Titled(GraphBuilder b, ViewReader reader, Transform group, Component travel = null) {
			var title = group.Find("Title Text")?.GetComponent<TMPro.TMP_Text>();
			if (title == null) return;
			bool any = false;
			for (int i = 0; i < group.childCount && !any; i++) {
				var child = group.GetChild(i);
				any = child != title.transform && child.gameObject.activeSelf && child.GetComponent<GenericTooltipDataProvider>() != null;
			}
			if (!any) {
				reader.Skip(title);
				return;
			}
			reader.At(group, () => {
				b.PushSection(TextUtil.WithoutColon(UiText.Of(title)), positions: false);
				Reader(b).Skip(title).Read(group);
				if (travel != null) {
					var tip = travel.GetComponent<GenericTooltipDataProvider>();
					b.Line(travel, () => {
						string share = TooltipSources.FirstRow(tip).name;
						return share != null ? Loc.T("panels.time.travel", new { share }) : null;
					}).WithValueDetails(travel);
				}
				b.PopContext();
			});
		}

		// A home's desirability, and the desirability each tier of the home needs, as the game marks
		// them on its bar ("Desirability: 12%, II 30%, III 45%"). The factors behind it are on Space.
		private static void Desirability(GraphBuilder b, ViewReader reader, UIBuildingInfoWindow_New w) {
			var parent = w.desirabilityParent;
			var tip = w.desirabilityPctTooltip;
			if (parent == null || tip == null || w.desirabilitySlider == null) return;
			var tiers = new[] { w.desirabilityTier2, w.desirabilityTier3, w.desirabilityTier4, w.desirabilityTier5 };
			reader.At(parent.transform, () => b.Line(parent.transform, () => {
				var (name, value) = TooltipSources.FirstRow(tip);
				var parts = new List<string> { name != null && value != null ? name.TrimEnd() + " " + value : name ?? value };
				foreach (var tier in tiers) {
					if (tier == null || !tier.gameObject.activeInHierarchy) continue;
					var mark = UiText.First(tier.handleRect != null ? (Component)tier.handleRect : tier);
					string label = mark != null ? UiText.Of(mark) : null;
					parts.Add((string.IsNullOrWhiteSpace(label) ? "" : label + " ") + Loc.T("common.value.percent", new { value = Mathf.RoundToInt(tier.value * 100f) }));
				}
				return Spoken.Join(parts.ToArray());
			}).WithValueDetails(tip));
		}

		// A workplace's workers: the count and the game's minus and plus as one stepper ("Worker
		// Positions, 2/4, 3 open"). The game names neither button.
		private static void Occupancy(GraphBuilder b, ViewReader reader, UIBuildingInfoWindow_New building) {
			var info = building.occupancyInfo;
			Visitors(b, reader, info);
			if (info == null || info.professionInfoObject == null || !info.professionInfoObject.activeInHierarchy) return;
			var count = info.professionCountText;
			var minus = info.decrementCountButton;
			var plus = info.incrementCountButton;
			if (count == null || minus == null || plus == null) return;
			reader.At(info.professionInfoObject.transform, () => b.Stepper(
				() => GameText.Get("UITradingPostWindow_WorkerPositions"),
				() => info.assignments != null ? Places(info.assignments) : UiText.Of(count), minus, plus));
		}

		// The game's count is who works there out of the most it can take; the buttons open and
		// close places, which the count does not show ("2/4, 3 open").
		internal static string Places(IHasAssignedSlots places) => Spoken.Join(
			places.GetAssignedCount() + "/" + places.GetMaxSlotCount(),
			Loc.T("panels.occupancy.slots", new { count = places.GetCurrentSlotCount() }));

		// A healer's patients, under the game's "Patients:".
		private static void Visitors(GraphBuilder b, ViewReader reader, UIOccupancyInfo info) {
			var title = info != null ? info.visitorTitleText : null;
			if (title == null || !GraphBuilderControls.Shown(title)) return;
			var place = title.transform.parent;
			reader.At(place, () => {
				b.PushSection(TextUtil.WithoutColon(UiText.Of(title)));
				Reader(b).Skip(title).Read(place);
				b.PopContext();
			});
		}

		// An upgrade's requirements, cost and bonuses: a line each, as the game draws each as a
		// heading over a row of icons ("Upgrade Cost: 24 Bricks, 5 Iron, 10 Wood Planks").
		internal static void Upgrades(GraphBuilder b, ViewReader reader, Transform window) {
			foreach (var panel in window.GetComponentsInChildren<UIBuildingProgressionSimple>(false))
				foreach (var part in new[] { panel.upgradeReqsParent, panel.upgradeMaterialsParent, panel.upgradeBonusParent }) {
					if (part == null) continue;
					var column = part.transform;
					var title = Title(column);
					if (title == null) continue;
					// The town centre has its upgrade button in the column of the cost: it is no cost.
					var button = panel.upgradeButton;
					if (button != null && !button.transform.IsChildOf(column)) button = null;
					reader.At(column, () => {
						b.Line(column, () => {
							string icons = UpgradeIcons(column, part == panel.upgradeMaterialsParent);
							return string.IsNullOrEmpty(icons) ? null : UiText.Of(title).Trim() + " " + icons;
						});
						// Whatever else the column shows.
						Reader(b).Skip(title).Skip(button).Skip(column.GetComponentsInChildren<UIUpgradeRequirementRow>(false)).Read(column);
						if (button != null) Reader(b).Read(button.transform);
					});
				}
		}

		// A column's icons, row by row. A row may have a label of its own ("2 of:"), which its icons
		// follow. An icon's tooltip is its name and nothing more. What is not met yet, the game marks
		// in red alone.
		private static string UpgradeIcons(Transform column, bool cost) {
			var rows = new List<string>();
			foreach (var row in column.GetComponentsInChildren<UIUpgradeRequirementRow>(false)) {
				var icons = new List<string>();
				foreach (var icon in row.GetComponentsInChildren<UIUpgradeRequirementIcon>(false))
					icons.Add(Marked(icon, ViewReader.IconText(icon, icon.tooltipDataProvider), cost));
				string named = Spoken.Join(icons);
				string label = row.rowLabel != null && row.rowLabel.gameObject.activeInHierarchy ? UiText.Of(row.rowLabel)?.Trim() : null;
				rows.Add(string.IsNullOrEmpty(label) ? named : label + " " + named);
			}
			return Spoken.Join(rows);
		}

		private static string Marked(UIUpgradeRequirementIcon icon, string text, bool cost) {
			if (string.IsNullOrEmpty(text)) return text;
			// The monthly cost has no count, and is nothing to have already.
			if (cost) return icon.countParentCanvas.enabled && icon.countText.color == icon.incompleteColor ? Costs.Short(text) : text;
			// The bonuses' icons have no mark.
			var mark = icon.completionIndicatorImg;
			return mark != null && mark.gameObject.activeInHierarchy && mark.color == icon.incompleteColor
				? Loc.T("panels.upgrade.unmet", new { requirement = text.TrimEnd('.', '\u3002') }) : text;
		}

		// A list under a caption of its own ("Yields:", "Fruit Produced:"): the caption is said on
		// entering its lines. The first is in a box of its own beside them.
		private static void Under(GraphBuilder b, ViewReader reader, Transform window, string name) {
			foreach (var text in window.GetComponentsInChildren<TMPro.TMP_Text>(false)) {
				if (text.name != name) continue;
				var title = text;
				var place = title.transform.parent;
				if (place.childCount == 1 && place.parent != null) place = place.parent;
				reader.At(place, () => {
					b.PushSection(TextUtil.WithoutColon(UiText.Of(title)), positions: false);
					Reader(b).Skip(title).Read(place);
					b.PopContext();
				});
				return;
			}
		}

		// A column's heading: its first text that ends in a colon ("Upgrade Cost:"), directly under
		// it or in a backing just under it (the town centre's "Cost:").
		private static TMPro.TMP_Text Title(Transform column) {
			for (int i = 0; i < column.childCount; i++) {
				var child = column.GetChild(i);
				if (!child.gameObject.activeSelf) continue;
				if (IsTitle(child)) return child.GetComponent<TMPro.TMP_Text>();
				for (int j = 0; j < child.childCount; j++)
					if (IsTitle(child.GetChild(j))) return child.GetChild(j).GetComponent<TMPro.TMP_Text>();
			}
			return null;
		}

		private static bool IsTitle(Transform t) {
			var text = t.GetComponent<TMPro.TMP_Text>();
			return text != null && t.gameObject.activeSelf && TextUtil.EndsWithColon(UiText.Of(text));
		}

		// ---- a crop field ----

		// A crop field's panel: its workers, then the game's parts under their headings (the rotation,
		// the yield factors, the soil, the yield, the storage), then what can be done with the field.
		// The game draws the buttons first, and a title the screen already says.
		private static void CropField(GraphBuilder b, Transform window, GameObject field) {
			b.BeginStop("panel");
			Alerts.Declare(b, field);
			var reader = Reader(b);
			CropRows(b, reader, window);
			CropRotation.Declare(b, reader, window);
			var parts = new Dictionary<string, Transform>();
			foreach (var part in window.GetComponentsInChildren<Transform>(false))
				if (!parts.ContainsKey(part.name)) parts[part.name] = part;
			Transform Part(string name) => parts.TryGetValue(name, out var part) ? part : null;
			var bar = Part("GenericTopBar (1)");
			var schedule = Part("Crop Schedule Area");
			var bars = Part("ScheduleBars");
			var buttons = schedule != null ? schedule.Find("Building Buttons (Ignored Layout)") : null;
			var clear = Part("ClearSelectedCrop");
			var rotation = schedule != null ? schedule.Find("WorkersSegment/PanelTitleCropRotation") : null;
			var yields = Part("EstimatedYieldArea");

			// A sick field says so first, as every panel begins with what is wrong.
			var sick = Part("DiseaseSection");
			if (sick != null) Headed(b, reader, sick, sick.Find("Title"), open: true);
			reader.Skip(sick);
			b.SetRegion("field");
			if (rotation != null) reader.Skip(rotation);
			if (schedule != null)
				foreach (string name in new[] { "WorkersSegment (1)", "WorkersSegment" }) reader.Read(schedule.Find(name));
			b.SetRegion(null);
			if (bars != null) {
				b.PushSection(rotation != null ? UiText.Of(rotation.GetComponent<TMPro.TMP_Text>()) : null, positions: false);
				reader.Read(bars);
				if (clear != null) reader.Read(clear);
				b.PopContext();
				reader.Skip(clear);
			}
			Headed(b, reader, Part("YieldFactorsArea"), Part("PanelTitleCropInformation"));
			// "Soil Mixture For" ends in the chosen crop's name, and with none chosen in nothing.
			var soil = Part("SOIL MIXTURE TEXT");
			bool chosen = UiText.Of(soil?.GetComponent<TMPro.TMP_Text>())?.Trim() != GameText.Get("CropInfoWindow_Header_SoilMixtureFor")?.Trim();
			Headed(b, reader, Part("SoilMixtureArea"), soil, chosen ? null : GameText.Get("SoilBonus"));
			b.SetRegion("yield");
			var yield = yields != null ? yields.Find("Yield Slider") : null;
			if (yield != null) {
				var tip = yield.GetComponentInChildren<CropYieldDetailsTooltipDataProvider>(false);
				var node = b.Line(yields, () => {
					string name = Spoken.Texts(yields.Find("TextGlow"));
					return name != null ? TextUtil.WithoutColon(name) + ": " + Spoken.Texts(yield) : Spoken.Texts(yield);
				});
				if (tip != null) node.WithValueDetails(tip);
			}
			b.SetRegion(null);
			Headed(b, reader, Part("StorageTemplate"), Part("Storage Title Bar Text"));
			b.SetRegion("actions");
			if (buttons != null) reader.Read(buttons);
			var previous = Part("ArrowLeft")?.GetComponent<Button>();
			var next = Part("ArrowRight")?.GetComponent<Button>();
			var title = previous != null ? previous.transform.parent.Find("Text") : null;
			if (title != null) reader.Skip(title);
			reader.Skip(previous, next);
			if (bar != null) reader.Read(bar);
			if (previous != null) b.Button(previous, () => Loc.T("panels.cycle.previous.field"));
			if (next != null) b.Button(next, () => Loc.T("panels.cycle.next.field"));
			// Whatever else the window shows.
			reader.Skip(bar, schedule, Part("YieldFactorsArea"), Part("SoilMixtureArea"), yields, Part("StorageTemplate"));
			reader.Read(window);
		}

		private static void Headed(GraphBuilder b, ViewReader reader, Transform part, Transform title, string name = null, bool open = false) {
			if (part == null || !part.gameObject.activeInHierarchy) return;
			var text = title != null ? title.GetComponent<TMPro.TMP_Text>() : null;
			string heading = name ?? (text != null ? TextUtil.WithoutColon(UiText.Of(text)) : null);
			if (open) b.PushContext(heading, positions: false);
			else b.PushSection(heading, positions: false);
			if (title != null) reader.Skip(title);
			reader.Read(part);
			b.PopContext();
		}

		// A crop field's yield factors are rows of a percentage, then a bar holding its name: one
		// line each, name first, with the row's tooltip (its effect on the yield).
		private static void CropRows(GraphBuilder b, ViewReader reader, Transform window) {
			foreach (var bar in window.GetComponentsInChildren<Slider>(false)) {
				if (bar.interactable) continue;
				var row = bar.transform.parent;
				if (row == null || row.GetComponentsInChildren<Slider>(false).Length != 1) continue;
				var tip = row.GetComponentInChildren<GenericTooltipDataProvider>(false);
				var label = UiText.First(bar);
				if (label == null) continue;
				reader.At(row, () => {
					var node = b.Line(row, () => {
						string name = UiText.Of(label);
						string rest = null;
						UiText.Under(row, _texts);
						foreach (var text in _texts)
							if (text != label && GraphBuilderControls.Shown(text) && !string.IsNullOrWhiteSpace(UiText.Of(text))) { rest = UiText.Of(text); break; }
						return Spoken.Join(name, rest);
					});
					if (tip != null) node.WithValueDetails(tip);
				});
			}
		}

		private static readonly List<Graphic> _texts = new List<Graphic>();

		// The folding sections there are, in the order the game draws them.
		private static List<(string key, GameObject part)> Sections(UIBuildingInfoWindow_New w) {
			var list = new List<(string key, GameObject part)>();
			void Add(string key, GameObject part) { if (part != null) list.Add((key, part)); }
			Add("occupancy", w.collapsibleParent_occupancy);
			Add("misc", w.collapsibleParent_misc);
			Add("storage", w.collapsibleParent_storage);
			Add("yearly", w.collapsibleParent_yearlyProduction);
			Add("efficiency", w.collapsibleParent_efficiency);
			list.Sort((a, z) => a.part.transform.GetSiblingIndex().CompareTo(z.part.transform.GetSiblingIndex()));
			return list;
		}

		internal static ViewReader Reader(GraphBuilder b) => new ViewReader(b)
			.On<UIBuildingInfoWindowSubWidgetManufacturingSliders>(widget => Recipes(b, widget))
			.On<UIBuildingInfoWindowSubWidgetManufactureItemIcon>(icon => {
				if (icon.button != null) b.Button(icon.button, () => ItemIcon(icon));
				else b.Line(icon, () => ItemIcon(icon));
			})
			// A pet's slot is made from a villager's and carries both.
			.On<UIPetResident>(slot => PetSlot(b, slot))
			.On<UIVillagerWindowResident>(row => Resident(b, row))
			.On<HunterWindowTrappingSubWidget>(widget => Trapping(b, widget))
			.On<UIBuildingInfoWidgetCompostYard>(widget => Compost(b, widget))
			.On<UIBuildingSubWidgetHeavyTools>(widget => HeavyTools(b, widget))
			.On<UIBuildingInfoWindowStorageModuleSlim>(grid => StorageGrid(b, grid))
			.On<UIBuildingInfoWindowStorageModuleItem>(item => StorageItem(b, item))
			.On<UIBuildingSubWidgetStorageBarrels>(widget => Barrels(b, widget))
			.On<UIForagingIcon>(icon => Forage(b, icon))
			.On<UIArboristInfo>(widget => Arborist(b, widget))
			.On<UIVillagerStorageWindow>(widget => VillagerStorage(b, widget))
			.On<UIBuildingInfoWindowWorkCampPanel>(widget => WorkCamp(b, widget))
			.On<UIRelicDisplayEntry>(entry => {
				if (entry.relic != null && entry.tooltip != null) 
					b.Line(entry, () => TooltipSources.FirstRow(entry.tooltip).name).With(FarthestSight.UI.GraphNodes.TooltipPart(() => RelicEffects(entry)));
			})
			.On<UICropDisease>(disease => {
				var tip = disease.tooltipDataProvider;
				if (tip == null) return;
				System.Func<string> name = () => tip.diseaseData?.diseaseName;
				b.Line(disease, name).With(FarthestSight.UI.GraphNodes.TooltipPart(() => TooltipReader.DescriptionOf(tip, name()))).WithDetails(Details.OfControl(tip));
			})
			.On<UIRelicSlot>(slot => RelicSlot(b, slot))
			.On<UISubWidgetTempleControls>(widget => Temple(b, widget))
			.On<UISubWidgetAcademyControls>(widget => Academy(b, widget))
			.On<UISubWidgetMonumentControls>(widget => Monument(b, widget))
			.On<UISubWidgetLivestockStatus>(widget => LivestockStatus(b, widget))
			.On<UISubWidgetLivestockControls>(widget => LivestockControls(b, widget));

		// A forager's choice of what to gather first: a switch per resource, named by the resource,
		// with how plentiful it is in the work area, which the game draws as up to three chevrons
		// ("Berries, abundance 2 of 3").
		private static void Forage(GraphBuilder b, UIForagingIcon icon) {
			var toggle = icon.prioritizedToggle;
			if (toggle == null) return;
			var node = b.Add(toggle, () => ControlNodes.Switch(toggle, () => toggle,
				() => Loc.T(toggle.isOn ? "panels.forage.first" : "panels.forage.not_first"), () => {
				string name = ItemNames.Of(icon.itemDisplayed) ?? TooltipSources.FirstRow(icon.tooltipProvider).name;
				// While none grows there the game's one mark is its "unavailable" picture.
				int level = icon.isUnavailable || icon.chevronImages == null ? 0 : icon.chevronImages.Count;
				return Spoken.Join(name, Loc.T("panels.forage.level", new { level }));
			}, () => toggle.isOn));
			if (icon.tooltipProvider != null) node.WithValueDetails(icon.tooltipProvider);
		}

		// A pet's place in its house: its name, what it is doing and, as pictures in the game, what is
		// wrong with it. An empty place does nothing.
		private static void PetSlot(GraphBuilder b, UIPetResident slot) {
			if (slot.petComp == null) {
				b.Line(slot, () => UiText.Of(slot.petValueText));
				return;
			}
			b.Button(slot.button, () => Spoken.Join(UiText.Of(slot.petValueText), ShownText(slot.petStatusText))).WithControlDetails(slot);
		}

		// A hunter's traps: how many to keep, a slider the game names only by its picture's tooltip, and
		// how well trapping pays in the work area, which it draws as one of four chevrons.
		private static void Trapping(GraphBuilder b, HunterWindowTrappingSubWidget widget) {
			var slider = widget.trapCountSlider;
			if (slider == null) return;
			System.Func<string> name = () => GameText.Get("UIWidget_AnimalTrapping")?.Split('\n')[0].Trim();
			var tip = widget.GetComponentInChildren<GenericTooltipDataProvider>(false);
			var node = b.Slider(slider, () => Spoken.Join(name(), Yield(widget)), () => UiText.Of(widget.countText));
			if (tip != null) node.WithValueDetails(tip);
		}

		// The game's list goes from the best yield to the worst.
		private static string Yield(HunterWindowTrappingSubWidget widget) {
			var levels = FfState.Manager?.animalManager?.trappingSettings.trapChevronDefs;
			var shown = widget.trapChevronImage != null ? widget.trapChevronImage.sprite : null;
			if (levels == null || shown == null) return null;
			int at = levels.FindIndex(level => level.spriteToUse == shown);
			return at < 0 ? null : Loc.T("panels.trapping.yield", new { level = levels.Count - at, count = levels.Count });
		}

		// An arborist's plant buttons, named by their tooltips, with the trees planted and when they
		// bear fruit ("Plant Apple Trees, Trees: 0, [Sept - Oct]").
		private static void Arborist(GraphBuilder b, UIArboristInfo widget) {
			var inside = new ViewReader(b);
			Fruit(inside, widget.fruitAppleTreeAmt, widget.fruitAppleTreeInfo);
			Fruit(inside, widget.fruitPeachTreeAmt, widget.fruitPeachTreeInfo);
			Fruit(inside, widget.fruitPearTreeAmt, widget.fruitPearTreeInfo);
			for (int i = 0; i < widget.transform.childCount; i++) inside.Read(widget.transform.GetChild(i));
		}

		private static void Fruit(ViewReader reader, TMPro.TMP_Text count, TMPro.TMP_Text season) {
			var button = count != null ? count.GetComponentInParent<Button>() : null;
			if (button == null) return;
			var tip = button.GetComponentInChildren<GenericTooltipDataProvider>(false);
			reader.Use(button, ControlNodes.Button(button, () => Spoken.Join(
				(tip != null ? TooltipSources.FirstRow(tip).name : null) ?? ControlLabels.Of(button),
				ShownText(count), ShownText(season)?.Trim('[', ']'))));
		}

		// A monument: each bonus it gives the town is a name with a sentence of what it does. The
		// military one has a banner to choose.
		private static void Monument(GraphBuilder b, UISubWidgetMonumentControls widget) {
			System.Func<string> banner = () => Banners.Of(widget.militaryMonument != null ? widget.militaryMonument.bannerIdentifier : null);
			var inside = Reader(b).Use(widget.changeBannerButton, Banners.Button(widget.changeBannerButton, "MilitaryMonument_ChangeBannerButton", banner, widget.changeBannerPanel));
			if (widget.changeBannerPanel != null) inside.At(widget.changeBannerPanel, () => Banners.Choice(b, widget.changeBannerPanel, banner, widget.changeBannerButton));
			foreach (Transform area in widget.GetComponentsInChildren<Transform>(false)) {
				if (area.name != "TextArea" || area.childCount < 2) continue;
				var name = area.GetChild(0).GetComponent<TMPro.TMP_Text>();
				var effect = area.GetChild(1).GetComponent<TMPro.TMP_Text>();
				if (name == null || effect == null) continue;
				inside.Skip(effect).At(name, () => b.Line(name, () => UiText.Of(name)).With(FarthestSight.UI.GraphNodes.TooltipPart(() => UiText.Of(effect))));
			}
			for (int i = 0; i < widget.transform.childCount; i++) inside.Read(widget.transform.GetChild(i));
		}

		// An academy: the paper it holds is a count on an icon, said with the item's name ("Paper
		// 0"); the game's warning when there is none follows.
		private static void Academy(GraphBuilder b, UISubWidgetAcademyControls widget) {
			var inside = new ViewReader(b);
			var count = widget.paperCountValue;
			var icon = count != null ? count.GetComponentInParent<Button>() : null;
			if (icon != null)
				inside.At(icon, () => {
					var node = b.Line(icon, () => {
						var manager = FfState.Manager;
						string name = manager != null && manager.workBucketManager != null ? ItemNames.Of(manager.workBucketManager.itemPaper) : null;
						return Spoken.Join(name != null ? name + " " + UiText.Of(count) : UiText.Of(count));
					});
					var warning = widget.paperMissingObj != null && widget.paperMissingObj.activeInHierarchy
						? widget.paperMissingObj.GetComponentInChildren<GenericTooltipDataProvider>(false) : null;
					if (warning != null) node.WithValueDetails(warning);
				});
			for (int i = 0; i < widget.transform.childCount; i++) inside.Read(widget.transform.GetChild(i));
		}

		// A temple: its religion's name is a field named by the game's rename button, which only
		// puts the cursor in the field; Enter types there directly.
		private static void Temple(GraphBuilder b, UISubWidgetTempleControls widget) {
			var inside = Reader(b);
			if (widget.nameInput != null)
				inside.Use(widget.nameInput, ControlNodes.TextField(widget.nameInput, () => GameText.Get("UITemple_Controls_Button_Rename")));
			if (widget.renameButton != null) inside.Skip(widget.renameButton);
			// The relics the town holds, a group at the end under the game's "Available Relics:". The
			// game draws them first; the slots they go in are what the player comes for.
			var relics = widget.relicDisplayEntryColumn1 != null ? widget.relicDisplayEntryColumn1.parent : null;
			TMPro.TMP_Text heading = null;
			foreach (var text in widget.GetComponentsInChildren<TMPro.TMP_Text>(true))
				if (text.name == "Available Relics Text") heading = text;
			inside.Skip(heading, relics);
			for (int i = 0; i < widget.transform.childCount; i++) inside.Read(widget.transform.GetChild(i));
			if (relics == null || heading == null) return;
			System.Func<int> held = () => FfState.Manager?.religionManager?.obtainedRelicsRO?.Count ?? 0;
			System.Func<string> title = () => TextUtil.WithoutColon(UiText.Of(heading));
			if (held() == 0) {
				b.Line(heading, () => Spoken.Join(title(), GameText.Get("UITemple_Controls_RelicSelection_None")));
				return;
			}
			var id = ControlId.Structural("temple.relics");
			b.BeginGroup(id, FarthestSight.UI.GraphNodes.Group(() => Spoken.Join(title(), held().ToString()), searchInside: true));
			if (b.IsExpanded(id)) {
				var list = Reader(b);
				for (int i = 0; i < relics.childCount; i++) list.Read(relics.GetChild(i));
			}
			b.EndGroup();
		}

		// What a relic does, as the game's tooltip on it says: the lines after its name.
		private static string RelicEffects(UIRelicDisplayEntry entry) =>
			TextUtil.StripRichText(string.Join(", ", entry.tooltip.toolTipRowKeyNames.GetRange(1, entry.tooltip.toolTipRowKeyNames.Count - 1)));

		private static string RelicEffects(string title, UIRelicSlot slot) {
			foreach (var entry in slot.GetComponentInParent<UISubWidgetTempleControls>()?.relicDisplayEntries ?? new List<UIRelicDisplayEntry>())
				if (entry != null && entry.gameObject.activeSelf && entry.relic != null && GameText.Get(entry.relic.titleTag) == title)
					return RelicEffects(entry);
			return null;
		}

		// A temple's relic slot: the game's list of relics to put in it, named by the relic there.
		// An empty slot is numbered; one the player cannot use yet adds the game's tooltip, which
		// says why (more priests, an upgrade, a recent change). Each relic in the list is read with
		// what it does, which the game shows on the relic's icon elsewhere in the panel.
		private static void RelicSlot(GraphBuilder b, UIRelicSlot slot) {
			var dropdown = slot.dropdown;
			bool usable = dropdown != null && dropdown.gameObject.activeInHierarchy && slot.button != null && slot.button.interactable;
			int number = slot.transform.GetSiblingIndex() + 1;
			// A relic in the slot is drawn as its icon; the game's list then shows a blank entry.
			// A slot that cannot be used adds the game's reason: locked after a change, too few priests.
			System.Func<string> why = () => usable || slot.tooltip == null ? null : TooltipSources.FirstRow(slot.tooltip).name;
			System.Func<string> name = () => slot.relic != null ? GameText.Get(slot.relic.titleTag)
				: Loc.T("panels.relic.slot", new { number });
			// One identity whatever the slot shows, so focus stays on it when a new relic locks it.
			var id = ControlId.Referenced(slot, "relicslot:" + slot.GetInstanceID());
			if (usable) {
				var node = ControlNodes.Dropdown(dropdown, name);
				// The game's last entry is a blank one it shows while a relic sits in the slot.
				node.OnActivate = () => {
					if (!Press.CanPress(dropdown)) { ControlNodes.Refuse(); return; }
					var options = new System.Collections.Generic.List<string>();
					for (int i = 0; i < dropdown.options.Count - 1; i++) options.Add(dropdown.options[i].text);
					int current = dropdown.value < options.Count ? dropdown.value : -1;
					Screens.ChoiceSubmenuScreen.Open(name(), options, current, index => {
						if (!Set.Dropdown(dropdown, index)) ControlNodes.Refuse();
					}, about: index => RelicEffects(options[index], slot));
				};
				b.AddItem(id, node);
			} else if (slot.button != null) {
				b.AddItem(id, ControlNodes.Button(slot.button, name).With(FarthestSight.UI.GraphNodes.TooltipPart(why)));
			}
		}

		// A work camp's balance between logs and stone: the slider's value is the two shares the game
		// shows at its ends ("Logs 2, Stone 1"), not its position. With one of them at none the game
		// hides both numbers and crosses that one out.
		private static void WorkCamp(GraphBuilder b, UIBuildingInfoWindowWorkCampPanel widget) {
			var inside = Reader(b);
			var slider = widget.t1ratioSlider;
			if (slider != null) {
				if (widget.t1logRatioText != null) inside.Skip(widget.t1logRatioText);
				if (widget.t1stoneRatioText != null) inside.Skip(widget.t1stoneRatioText);
				inside.Use(slider, ControlNodes.Slider(slider, null, () => {
					var items = FfState.Manager != null ? FfState.Manager.workBucketManager : null;
					return Spoken.Join(
						Share(items != null ? ItemNames.Of(items.itemLogs) : null, widget.cachedWorkCamp?.userDefinedLogRatio),
						Share(items != null ? ItemNames.Of(items.itemStone) : null, widget.cachedWorkCamp?.userDefinedStoneRatio));
				}));
			}
			for (int i = 0; i < widget.transform.childCount; i++) inside.Read(widget.transform.GetChild(i));
		}

		private static string Share(string name, float? value) =>
			value == null ? null : Spoken.Join((name + " " + value.Value.ToString("N0")).Trim());

		// ---- a build site ----

		// A build site: its builders, who is working on it, what it still needs under the game's
		// heading, its two switches, then the game's Salvage, which has only a picture and which it
		// draws first, beside the title. The title is the screen's name.
		private static void BuildSite(GraphBuilder b, ViewReader reader, UIBuildsiteWindow_New w) {
			if (w.titleText != null) reader.Skip(w.titleText);
			if (w.salvageButton != null) reader.Skip(w.salvageButton);
			var needs = w.requiredResourcesGrid != null ? w.requiredResourcesGrid.transform : null;
			var heading = w.requiredResourcesTitleText;
			if (needs != null && heading != null) {
				reader.Skip(heading);
				reader.At(needs, () => {
					// With everything delivered the list is empty.
					bool any = false;
					for (int i = 0; i < needs.childCount && !any; i++) any = needs.GetChild(i).gameObject.activeSelf;
					if (!any) return;
					b.SetRegion(null).PushSection(TextUtil.WithoutColon(UiText.Of(heading)));
					Reader(b).Read(needs);
					b.PopContext().SetRegion("site");
				});
			}
			b.SetRegion("site");
			Crew(b, reader, w.transform, () => GameText.Get("TutorialScreen_BuilderShortage_Title"), w.workersAssignedText, w.workersAvailableText,
				() => w.buildsiteResource != null ? w.buildsiteResource.storage : null);
		}

		// A site's workers: how many it may have as one stepper ("Builders, 2 / 4", Left and Right
		// pressing the game's minus and plus), then a group of the villagers working on it now. The
		// game has a button without a name for these, which opens the next one's panel at each press.
		private static void Crew(GraphBuilder b, ViewReader reader, Transform window, System.Func<string> name,
			TMPro.TMP_Text assigned, TMPro.TMP_Text available, System.Func<ReservableItemStorage> storage) {
			Button minus = null, plus = null;
			foreach (var button in window.GetComponentsInChildren<Button>(false))
				switch (button.name) {
					case "Decrement Builders Button": minus = button; break;
					case "Increment Builders Button": plus = button; break;
					case "Find Villager Button": reader.Skip(button); break;
				}
			if (minus == null || plus == null || assigned == null || available == null) return;
			var amount = assigned.transform.parent != null ? assigned.transform.parent.parent : null;
			if (amount == null) return;
			var tip = amount.GetComponentInChildren<GenericTooltipDataProvider>(false);
			reader.Skip(minus, plus);
			reader.At(amount, () => {
				var node = b.Stepper(name, () => UiText.Of(assigned) + " / " + UiText.Of(available), minus, plus);
				if (tip != null) node.WithValueDetails(tip);
				WorkingNow(b, storage);
			});
		}

		private static void WorkingNow(GraphBuilder b, System.Func<ReservableItemStorage> storage) {
			System.Func<string> label = () => Loc.T("panels.crew.now", new { count = Workers(storage()).Count });
			var workers = Workers(storage());
			if (workers.Count == 0) {
				b.Line("panel.crew", label);
				return;
			}
			var id = ControlId.Structural("panel.crew");
			b.BeginGroup(id, FarthestSight.UI.GraphNodes.Group(label, searchInside: true));
			if (b.IsExpanded(id))
				foreach (var worker in workers) {
					var villager = worker;
					var node = FarthestSight.UI.GraphNodes.Button(
						() => villager != null ? Spoken.Join(villager.villagerName, villager.GetStateString()) : null,
						// What the game's button does with the villager it picks: it cannot be told which.
						() => { if (villager != null) FfState.Manager?.inputManager?.InspectVillagerAtBuilding(villager); });
					b.AddItem(ControlId.Referenced(villager, "crew:" + villager.GetInstanceID()), node);
				}
			b.EndGroup();
		}

		// The villagers with a task at a site: the ones the game's button goes through.
		private static List<Villager> Workers(ReservableItemStorage storage) {
			var workers = new List<Villager>();
			if (storage == null) return workers;
			var reservers = new List<ISimpleReserver>();
			storage.GetReservers(ref reservers);
			foreach (var reserver in reservers) {
				var villager = reserver != null && !reserver.Equals(null) && reserver.gameObject != null ? reserver.gameObject.GetComponent<Villager>() : null;
				if (villager != null && !workers.Contains(villager)) workers.Add(villager);
			}
			return workers;
		}

		// ---- a villager ----

		// A villager's panel in three parts, for Ctrl+arrows: who they are and what they do, with the
		// share of their time spent working; the four needs, under the game's "Villager Needs"; then
		// their belongings. The game's button for their home has only a picture. A need is
		// "Hunger: 0%", the bar's share where the tooltip gives no number (happiness), with the
		// tooltip's breakdown on Space.
		private static void Villager(GraphBuilder b, ViewReader reader, UIVillagerWindow_New w) {
			// The name is the panel's title already: the field to change it, and the way to their home,
			// come after what they are doing.
			var bar = w.nameInputField != null ? w.nameInputField.transform.parent : null;
			if (bar != null) reader.Skip(bar);
			b.SetRegion("villager");
			var stats = w.villagerStatsParent;
			if (stats == null) return;
			// The game draws the share of time after the needs, but it belongs with the status.
			var time = w.timeInfoDataProvider;
			if (time != null) reader.Skip(time);
			reader.At(stats.transform, () => {
				// Its rows are shares of time; one of them is "Basic Needs", so say what of.
				if (time != null)
					b.Line(time, () => {
						var (name, value) = TooltipSources.FirstRow(time);
						return name != null ? GameText.Get("TownOverview_TimeManagement") + " " + name.TrimEnd() + " " + value : null;
					}).WithValueDetails(time);
				if (bar != null) {
					var top = Reader(b);
					if (w.villager != null) Name(top, w.nameInputField, w.editNameButton);
					VillagerButtons(top, w);
					top.Read(bar);
				}
				var needs = Reader(b);
				Need(b, needs, w.dietTooltipProvider, w.dietFillImage, invert: true);
				Need(b, needs, w.exposureTooltipProvider, w.exposureFillImage, invert: false);
				Need(b, needs, w.happinessTooltipProvider, w.happinessFillImage, invert: false);
				Need(b, needs, w.healthTooltipProvider, w.healthFillImage, invert: false);
				b.SetRegion(null).PushSection(GameText.Get("TownOverview_VillagerNeeds"));
				needs.Read(stats.transform);
				b.PopContext().SetRegion("villager");
			});
		}

		private static void VillagerButtons(ViewReader reader, UIVillagerWindow_New w) {
			foreach (var button in w.GetComponentsInChildren<Button>(false)) {
				// Following only moves the camera along.
				if (button.name == "FollowButton") reader.Skip(button);
				else if (button.name == "ShelterButton")
					reader.Use(button, ControlNodes.Button(button, () => GameText.Get("BuildersData_DisplayName_Shelter")));
			}
		}

		// A name the player can change: one field, and not also the game's button for it.
		private static void Name(ViewReader reader, TMPro.TMP_InputField field, Button edit) {
			if (field != null) reader.Use(field, ControlNodes.NameField(field, () => GameText.Get("AssignVillager_Name")));
			if (edit != null) reader.Skip(edit);
		}

		// Hunger's bar fills as the villager eats: the game's number is how hungry, the rest of it.
		private static void Need(GraphBuilder b, ViewReader reader, GenericTooltipDataProvider tip, Image fill, bool invert) {
			if (tip == null) return;
			reader.At(tip, () => b.Line(tip, () => {
				var (name, value) = TooltipSources.FirstRow(tip);
				if (value == null && fill != null) {
					float share = invert ? 1f - fill.fillAmount : fill.fillAmount;
					value = Loc.T("common.value.percent", new { value = Mathf.RoundToInt(share * 100f) });
				}
				return name != null && value != null ? name.TrimEnd() + " " + value.Trim() : name ?? value;
			}).WithValueDetails(tip));
		}

		// What a villager has, under the game's "Villager Storage": each kind is a group, closed until
		// Right opens it ("Clothing"); a kind with nothing is a line, its caption and the game's
		// "None". What the game marks as worn or broken is said on the closed group too: its mark
		// is there to be seen at a glance.
		private static void VillagerStorage(GraphBuilder b, UIVillagerStorageWindow widget) {
			var inside = new ViewReader(b).On<UIBuildingInfoWindowStorageModuleItem>(item => StorageItem(b, item));
			b.SetRegion(null).PushSection(UiText.Of(widget.storageNameValue));
			foreach (var grid in new[] { widget.clothingItemsGrid, widget.occupationItemsGrid, widget.foodItemsGrid, widget.carriedItemsGrid }) {
				if (grid == null || !grid.gameObject.activeInHierarchy) continue;
				var items = grid.transform;
				bool any = false;
				for (int i = 0; i < items.childCount && !any; i++) any = items.GetChild(i).gameObject.activeSelf;
				Graphic caption = null;
				UiText.Under(items.parent, _texts);
				foreach (var text in _texts)
					if (!text.transform.IsChildOf(items)) { caption = text; break; }
				if (caption == null) {
					inside.Read(items);
					continue;
				}
				var shown = caption;
				if (!any) {
					b.AddItem(ControlId.Referenced(grid, "storage.none:" + grid.GetInstanceID()),
						FarthestSight.UI.GraphNodes.Text(() => Spoken.Join(UiText.Of(shown), GameText.Get("UIMultiselectDropdown_None"))));
					continue;
				}
				var id = ControlId.Referenced(grid, "storage.kind:" + grid.GetInstanceID());
				b.BeginGroup(id, FarthestSight.UI.GraphNodes.Group(() => Spoken.Join(UiText.Of(shown) + " " + Total(items), MarkedItems(items)), searchInside: true));
				if (b.IsExpanded(id))
					for (int i = 0; i < items.childCount; i++) inside.Read(items.GetChild(i));
				b.EndGroup();
			}
			b.PopContext();
		}

		// The items under a grid that the game marks as worn or broken ("Worn Shoes"), or null.
		private static string MarkedItems(Transform items) {
			var said = new List<string>();
			foreach (var item in items.GetComponentsInChildren<UIBuildingInfoWindowStorageModuleItem>(false))
				if (Marked(item) && TooltipSources.FirstRow(item.tooltipDataProvider).name is string name) said.Add(name);
			return said.Count > 0 ? string.Join(", ", said) : null;
		}

		private static bool Marked(UIBuildingInfoWindowStorageModuleItem item) =>
			(item.warningIconParent != null && item.warningIconParent.activeInHierarchy)
			|| (item.brokenIconParent != null && item.brokenIconParent.activeInHierarchy);

		// ---- livestock and pets ----

		// A herd's state. The feed and herd icons are pictures with a sentence for a tooltip: not
		// lines of their own, but the details (Space) of the lines beside them.
		private static void LivestockStatus(GraphBuilder b, UISubWidgetLivestockStatus widget) {
			var inside = new ViewReader(b);
			var feedTip = widget.feedTooltipProvider;
			var herdTip = widget.herdSizeImg != null ? widget.herdSizeImg.GetComponentInParent<GenericTooltipDataProvider>() : null;
			if (herdTip == widget.transform.GetComponent<GenericTooltipDataProvider>()) herdTip = null;
			if (feedTip != null) inside.Skip(feedTip);
			if (herdTip != null) inside.Skip(herdTip);
			if (feedTip != null)
				foreach (var text in new[] { widget.fodderQualityValueText, widget.feedStoresValueText })
					if (text != null) inside.At(text, () => b.Text(text).WithValueDetails(feedTip));
			for (int i = 0; i < widget.transform.childCount; i++) inside.Read(widget.transform.GetChild(i));
		}

		// A herd's or a kennel's buttons, named as the game names them where it has a name (the
		// generic reader finds it from the tooltip), and the number chosen for the open one of herd
		// size, slaughter or dividing, named by that button.
		private static void LivestockControls(GraphBuilder b, UISubWidgetLivestockControls widget) {
			var inside = new ViewReader(b).On<UIPetResident>(slot => PetSlot(b, slot));
			// A kennel's two buttons are pictures with only an explanation: they do what a barn's do.
			if (widget is UISubWidgetKennelControls) {
				inside.Use(widget.divideHerdButton, ControlNodes.Button(widget.divideHerdButton, () => GameText.Get("UIWidget_LivestockControls_DivideHerd")));
				inside.Use(widget.herdSizeButton, ControlNodes.Button(widget.herdSizeButton, () => GameText.Get("UIWidget_LivestockControls_HerdSize")));
			}
			Count(inside, widget.herdSizeSlider, widget.herdSizeText, widget.herdSizeButton);
			Count(inside, widget.slaughterCountSlider, widget.slaughterCountText, widget.slaughterButton);
			Count(inside, widget.divideHerdSlider, null, widget.divideHerdButton);
			var focus = widget.focusGrazingButton;
			if (focus != null)
				inside.Use(focus, Jump(focus, () => {
					var herd = widget.livestockBuilding != null ? widget.livestockBuilding.herd : null;
					return herd != null && herd.grazingLocationSet ? herd.grazingBounds.center : (Vector3?)null;
				}));
			for (int i = 0; i < widget.transform.childCount; i++) inside.Read(widget.transform.GetChild(i));
		}

		private static void Count(ViewReader reader, Slider slider, TMPro.TMP_Text shown, Button opener) {
			if (slider == null) return;
			if (shown != null) reader.Skip(shown);
			reader.Use(slider, ControlNodes.Slider(slider, () => opener != null ? ControlLabels.Of(opener) : null,
				shown != null ? (System.Func<string>)(() => UiText.Of(shown)) : null));
		}

		// A storehouse's barrels. The game's stocking button is a switch, named by the barrels'
		// title and bonus ("Barrels, Spoilage Reduction, Bonus Per Barrel: 4%"); then the total bonus;
		// then the barrels in one line: how many of the places hold one, and each one's wear.
		private static void Barrels(GraphBuilder b, UIBuildingSubWidgetStorageBarrels widget) {
			var store = widget.storageBuilding;
			var button = widget.stockBarrelsButton;
			System.Func<string> title = () => Spoken.Join(ShownText(widget.titleText), ShownText(widget.descText)?.Replace('\n', ' '));
			if (button != null && button.gameObject.activeInHierarchy && store != null) {
				var node = b.Toggle(button, () => widget.storageBuilding != null && !widget.storageBuilding.userDefinedStopStockingBarrels, title);
				if (widget.stockBarrelsTooltipProvider != null) node.WithValueDetails(widget.stockBarrelsTooltipProvider);
			} else if (widget.titleText != null) {
				b.Line(widget.titleText, title);
			}
			var amount = widget.amountText;
			if (amount != null) {
				var tip = amount.GetComponentInParent<GenericTooltipDataProvider>();
				b.Line(amount, () => Spoken.Join(tip != null ? TooltipSources.FirstRow(tip).name : null, ShownText(amount)));
			}
			var entries = widget.barrelEntryList;
			if (entries == null || entries.Count == 0 || store == null) return;
			var first = entries[0];
			var wearTip = first != null ? first.GetComponentInChildren<GenericTooltipDataProvider>(false) : null;
			b.Line(widget.barrelEntryParent, () => {
				var parts = new List<string>();
				foreach (var entry in widget.barrelEntryList)
					if (entry != null && entry.gameObject.activeInHierarchy && ShownText(entry.wearText) is string wear) parts.Add(wear);
				string name = wearTip != null ? TooltipSources.FirstRow(wearTip).name : null;
				return Spoken.Join(name, widget.storageBuilding != null ? widget.storageBuilding.numBarrelsInUse + "/" + widget.storageBuilding.maxBarrels : null,
					parts.Count > 0 ? string.Join(", ", parts) : null);
			});
		}

		// ---- what a building stores ----

		// One kind of goods a building holds ("Raw Materials") is a group, closed until Right opens
		// it. In a storehouse the kind is also a switch for all its items at once (on, some, off),
		// which Enter presses, and each item one for itself. A home's goods come from the game as one
		// long list with no kinds: they are put under the kinds the game gives its items. A list with
		// no name in any other building is short, and stays a list. A kind says how much of it is
		// there ("Food 150"), and what is in stock comes before what is not.
		private static void StorageGrid(GraphBuilder b, UIBuildingInfoWindowStorageModuleSlim grid) {
			var inside = new ViewReader(b).On<UIBuildingInfoWindowStorageModuleItem>(item => StorageItem(b, item));
			var title = grid.titleObj;
			var name = grid.storageNameValue;
			if (title == null || name == null || !title.activeInHierarchy || string.IsNullOrWhiteSpace(UiText.Of(name))) {
				if (grid.building is Residence) ByKind(b, grid, inside);
				else Children(inside, grid.transform);
				return;
			}
			inside.Skip(title);
			var items = grid.GetComponentsInChildren<UIBuildingInfoWindowStorageModuleItem>(false);
			System.Func<string> label = () => UiText.Of(name) + " " + Total(grid.transform);
			var boxes = grid.checkBoxCanvasGroup;
			NodeVtable header = null;
			if (boxes != null && boxes.alpha > 0.05f && boxes.interactable) {
				header = ControlNodes.Switch(boxes,
					() => Shown(grid.checkedObj) ?? Shown(grid.mixedObj) ?? Shown(grid.emptyObj),
					() => Shown(grid.checkedObj) != null ? Loc.T("panels.storage.allowed")
						: Loc.T(Shown(grid.mixedObj) != null ? "panels.storage.some" : "panels.storage.forbidden"),
					label, () => Shown(grid.checkedObj) != null ? true : Shown(grid.mixedObj) != null ? (bool?)null : false);
				header.SearchInside = true;
			}
			var id = ControlId.Referenced(grid, "storage.grid:" + grid.GetInstanceID());
			if (items.Length == 0) {
				// The game's word for an empty list goes with its name.
				b.AddItem(id, header ?? FarthestSight.UI.GraphNodes.Text(() => Spoken.Join(UiText.Of(name),
					grid.emptyObject != null && grid.emptyObject.activeInHierarchy ? Spoken.Texts(grid.emptyObject.transform) : null)));
				return;
			}
			b.BeginGroup(id, header ?? FarthestSight.UI.GraphNodes.Group(label, searchInside: true));
			if (b.IsExpanded(id)) {
				foreach (var item in items) if (Count(item) > 0) StorageItem(b, item);
				foreach (var item in items) if (Count(item) == 0) StorageItem(b, item);
				Children(inside.Skip(items), grid.transform);
			}
			b.EndGroup();
		}

		// How many of an item the game draws: "20", or "20/50" of the most the building holds.
		internal static int Count(UIBuildingInfoWindowStorageModuleItem item) {
			string text = item.countDisplayText != null && item.countDisplayText.gameObject.activeInHierarchy ? UiText.Of(item.countDisplayText) : null;
			if (text == null) return 0;
			int slash = text.IndexOf('/');
			return int.TryParse((slash >= 0 ? text.Substring(0, slash) : text).Trim(), out int count) ? count : 0;
		}

		private static int Total(Transform items) {
			int total = 0;
			foreach (var item in items.GetComponentsInChildren<UIBuildingInfoWindowStorageModuleItem>(false)) total += Count(item);
			return total;
		}

		private static void Children(ViewReader reader, Transform parent) {
			for (int i = 0; i < parent.childCount; i++) reader.Read(parent.GetChild(i));
		}

		private static void ByKind(GraphBuilder b, UIBuildingInfoWindowStorageModuleSlim grid, ViewReader inside) {
			var kinds = new List<string>();
			var items = new Dictionary<string, List<UIBuildingInfoWindowStorageModuleItem>>();
			foreach (var item in grid.GetComponentsInChildren<UIBuildingInfoWindowStorageModuleItem>(false)) {
				string kind = item.item != null ? item.item.categoryLocTag : null;
				string named = string.IsNullOrEmpty(kind) || kind == "none" ? "" : kind;
				if (!items.TryGetValue(named, out var list)) {
					items[named] = list = new List<UIBuildingInfoWindowStorageModuleItem>();
					kinds.Add(named);
				}
				list.Add(item);
			}
			if (kinds.Count == 0) {
				Children(inside, grid.transform);
				return;
			}
			foreach (string kind in kinds) {
				string tag = kind;
				var id = ControlId.Structural("storage.kind:" + tag);
				if (tag != "") b.BeginGroup(id, FarthestSight.UI.GraphNodes.Group(() => {
					int total = 0;
					foreach (var item in items[tag]) if (item != null) total += Count(item);
					return GameText.Get(tag) + " " + total;
				}, searchInside: true));
				if (tag == "" || b.IsExpanded(id)) {
					foreach (var item in items[tag]) if (Count(item) > 0) StorageItem(b, item);
					foreach (var item in items[tag]) if (Count(item) == 0) StorageItem(b, item);
				}
				if (tag != "") b.EndGroup();
			}
		}

		// An item's name and count ("Grain 120"). Where the building takes it or not by the
		// player's choice, the item is that switch: Enter presses the game's box. Space is the
		// game's click on the item itself, which opens its numbers and storage limits where the
		// building has them; else the game's tooltip.
		private static void StorageItem(GraphBuilder b, UIBuildingInfoWindowStorageModuleItem item) {
			System.Func<string> label = () => {
				// A worn or broken item is named so by its tooltip ("Worn Shoes").
				string name = (Marked(item) ? TooltipSources.FirstRow(item.tooltipDataProvider).name : null)
					?? ItemNames.Of(item.item) ?? TooltipSources.FirstRow(item.tooltipDataProvider).name;
				string count = item.countDisplayText != null && item.countDisplayText.gameObject.activeInHierarchy ? UiText.Of(item.countDisplayText) : null;
				return name != null && count != null ? name + " " + count : name ?? count;
			};
			var box = item.checkbox;
			var button = item.button;
			bool limits = button != null && button.enabled && button.interactable;
			NodeVtable node;
			if (box != null && box.activeInHierarchy && item.allowedBox != null && item.disallowedBox != null)
				node = b.Add(box.transform, () => ControlNodes.Switch(box.transform,
					() => Shown(item.allowedBox) ?? Shown(item.disallowedBox),
					() => Loc.T(item.IsChecked() ? "panels.storage.allowed" : "panels.storage.forbidden"), label, () => item.IsChecked()));
			else if (limits)
				node = b.Button(button, label);
			else
				node = b.Line(item, label);
			if (limits) node.WithDetails(Details.OfWindow(button));
			else if (item.tooltipDataProvider != null) node.WithValueDetails(item.tooltipDataProvider);
		}

		// The object's own button, while the game shows it.
		private static Button Shown(GameObject o) =>
			o != null && o.activeInHierarchy ? o.GetComponent<Button>() : null;

		// Heavy tools: the game's button switches their use on and off. One switch, named by the
		// item with how many are stocked and their wear ("Heavy Tools x1 100%"), then the game's
		// line on what they are doing.
		private static void HeavyTools(GraphBuilder b, UIBuildingSubWidgetHeavyTools widget) {
			var button = widget.toggleHeavyToolsButton;
			if (button != null) {
				b.Toggle(button, () => widget.building != null && widget.building.userEnabledHeavyTools, () => Spoken.Join(
					Spoken.Join(ShownText(widget.itemNameText)) is string tools
						? tools + (ShownText(widget.itemQuantityText) is string count ? " " + count : "")
						: null,
					widget.slider != null && widget.slider.gameObject.activeInHierarchy ? ShownText(widget.sliderValueText) : null));
				// The bar's tooltip is left out: the game's text there is the barrels' ("Barrel
				// Durability Remaining").
			}
			if (widget.descText != null) b.Text(widget.descText);
		}

		private static string ShownText(Graphic text) =>
			text != null && text.gameObject.activeInHierarchy ? UiText.Of(text) : null;

		// ---- a compost yard ----

		// The piles under their heading, a line each ("Compost Pile Status, Empty 0%"); the
		// Auto-Compost choice named by its switch, and shown only while the switch is on, as the
		// game shows it.
		private static void Compost(GraphBuilder b, UIBuildingInfoWidgetCompostYard widget) {
			var inside = new ViewReader(b).On<UIBuildingInfoWidgetCompostPile>(pile => b.Line(pile, () => Spoken.Join(
				pile.statusText != null && pile.statusText.gameObject.activeInHierarchy ? UiText.Of(pile.statusText) : null,
				UiText.Of(pile.valueText))));
			// A lone colon beside the switch: the switch's tooltip is its name.
			foreach (var text in widget.GetComponentsInChildren<UnityEngine.UI.Graphic>(false))
				if ((text is TMPro.TMP_Text || text is UnityEngine.UI.Text) && UiText.Of(text)?.Trim() == ":") inside.Skip(text);
			var toggle = widget.autoCompostToggle;
			var dropdown = widget.autoCompostDropdown;
			if (dropdown != null) {
				if (widget.compostDropdownGroup != null && widget.compostDropdownGroup.alpha < 0.05f) inside.Skip(dropdown);
				else inside.Use(dropdown, ControlNodes.Dropdown(dropdown, () => toggle != null ? ControlLabels.Of(toggle) : null));
			}
			var piles = widget.compostPileWidgetLayout != null ? widget.compostPileWidgetLayout.transform : null;
			if (piles != null && piles.parent != null) {
				TMPro.TMP_Text title = null;
				foreach (var text in piles.parent.GetComponentsInChildren<TMPro.TMP_Text>(false))
					if (!text.transform.IsChildOf(piles) && TextUtil.EndsWithColon(UiText.Of(text))) { title = text; break; }
				if (title != null) {
					inside.Skip(title);
					var heading = title;
					inside.At(piles, () => {
						b.PushSection(TextUtil.WithoutColon(UiText.Of(heading)), positions: false);
						for (int i = 0; i < piles.childCount; i++) inside.Read(piles.GetChild(i));
						b.PopContext();
					});
				}
			}
			for (int i = 0; i < widget.transform.childCount; i++) inside.Read(widget.transform.GetChild(i));
		}

		// ---- recipes ----

		private static void Recipes(GraphBuilder b, UIBuildingInfoWindowSubWidgetManufacturingSliders widget) {
			// The ratio column's heading ("Production Ratio") goes with each slider's number.
			var ratio = RatioHeading(widget);
			for (int i = 0; i < widget.manuDefEntries.Count; i++) {
				int index = i;
				var entry = widget.manuDefEntries[i];
				if (entry.producedItemsRow == null) continue;
				System.Func<string> label = () => {
					if (index >= widget.manuDefEntries.Count) return null;
					return Recipe(widget.manuDefEntries[index]);
				};
				var slider = entry.sliderWidget != null ? entry.sliderWidget.slider : null;
				if (slider != null && slider.gameObject.activeInHierarchy)
					b.Slider(slider, label, () => (ratio != null ? TextUtil.StripRichText(UiText.Of(ratio)) + " " : "") + UiText.Of(entry.sliderWidget.numBatchesText));
				else
					b.Line(entry.producedItemsRow.transform, label);
			}
			if (widget.productionHaltedObj != null && widget.productionHaltedObj.activeInHierarchy)
				b.Line(widget.productionHaltedObj.transform, () => GameText.Get("ResourcesWindow_ProductionDetails_Status_Halted"));
		}

		private static Graphic RatioHeading(UIBuildingInfoWindowSubWidgetManufacturingSliders widget) {
			if (widget.productionRatioParent == null) return null;
			UiText.Under(widget.productionRatioParent.transform, _texts);
			foreach (var text in _texts)
				if (widget.productionRatioColumn == null || !text.transform.IsChildOf(widget.productionRatioColumn)) return text;
			return null;
		}

		// "Tools 1 from Iron 4, Coal 1, Work Rate: 0%", and the materials there is not enough of
		// after the game's word for it ("Production Halted: Iron, Coal"), once, not after each.
		private static string Recipe(UIBuildingInfoWindowSubWidgetManufacturingSliders.ManuDefEntry entry) {
			string made = Icons(entry.producedItemWidgets, halted: false);
			string from = Icons(entry.sourceItemWidgets, halted: false);
			string rate = entry.workRateImage != null ? TooltipSources.FirstRow(entry.workRateImage.GetComponent<GenericTooltipDataProvider>()).name : null;
			string recipe = from != null ? Loc.T("panels.recipe", new { made, from }) : made;
			string missing = Missing(entry.sourceItemWidgets);
			return Spoken.Join(recipe, rate, missing != null ? GameText.Get("ResourcesWindow_ProductionDetails_Status_Halted") + ": " + missing : null);
		}

		private static string Icons(List<UIBuildingInfoWindowSubWidgetManufactureItemIcon> icons, bool halted) {
			if (icons == null) return null;
			var parts = new List<string>();
			foreach (var icon in icons)
				if (icon != null && icon.gameObject.activeInHierarchy) {
					string said = halted ? ItemIcon(icon) : Named(icon);
					if (!string.IsNullOrEmpty(said)) parts.Add(said);
				}
			return parts.Count == 0 ? null : string.Join(", ", parts);
		}

		// The materials whose icon carries the game's halted mark: not enough of them to begin.
		private static string Missing(List<UIBuildingInfoWindowSubWidgetManufactureItemIcon> icons) {
			if (icons == null) return null;
			var parts = new List<string>();
			foreach (var icon in icons)
				if (icon != null && icon.gameObject.activeInHierarchy && Halted(icon)) {
					string name = Name(icon);
					if (!string.IsNullOrEmpty(name) && !parts.Contains(name)) parts.Add(name);
				}
			return parts.Count == 0 ? null : string.Join(", ", parts);
		}

		private static string Name(UIBuildingInfoWindowSubWidgetManufactureItemIcon icon) =>
			ItemNames.Of(icon.currentItem) ?? TooltipSources.FirstRow(icon.tooltipProvider).name;

		private static bool Halted(UIBuildingInfoWindowSubWidgetManufactureItemIcon icon) =>
			icon.stoppedProductionObj != null && icon.stoppedProductionObj.activeInHierarchy;

		// Its name and its count ("Iron 4").
		private static string Named(UIBuildingInfoWindowSubWidgetManufactureItemIcon icon) {
			string name = Name(icon);
			string count = icon.itemCountText != null && icon.itemCountText.gameObject.activeInHierarchy ? UiText.Of(icon.itemCountText) : null;
			return name != null && count != null ? name + " " + count : name ?? count;
		}

		private static string ItemIcon(UIBuildingInfoWindowSubWidgetManufactureItemIcon icon) =>
			Spoken.Join(Named(icon), Halted(icon) ? GameText.Get("ResourcesWindow_ProductionDetails_Status_Halted") : null);

		// ---- workers and residents ----

		private static bool Vacant(UIVillagerWindowResident row) =>
			row.contextObject == null && (row.button == null || !row.button.interactable)
			&& (row.fillVacancyParent == null || !row.fillVacancyParent.activeInHierarchy);

		// The empty places of the same list that say what this one does. The game lays them out in
		// rows of two, or straight in the list.
		private static List<UIVillagerWindowResident> Alike(UIVillagerWindowResident row) {
			var list = row.transform.parent;
			if (list.name.StartsWith("ResidentGridRow") && list.parent != null) list = list.parent;
			var alike = new List<UIVillagerWindowResident>();
			string said = UiText.Of(row.residentValueText);
			foreach (var other in list.GetComponentsInChildren<UIVillagerWindowResident>(false))
				if (Vacant(other) && UiText.Of(other.residentValueText) == said) alike.Add(other);
			return alike;
		}

		private static void Resident(GraphBuilder b, UIVillagerWindowResident row) {
			System.Func<string> label = () => Spoken.Join(
				UiText.Of(row.residentValueText),
				row.residentStatusText != null && row.residentStatusText.gameObject.activeInHierarchy ? UiText.Of(row.residentStatusText) : null,
				row.productionHaltedImage != null && row.productionHaltedImage.gameObject.activeInHierarchy ? GameText.Get("ResourcesWindow_ProductionDetails_Status_Halted") : null);
			// A place with no one in it, which the game draws greyed: one line for all that say the
			// same ("Slot Disabled x4"), with the game's reason.
			if (Vacant(row)) {
				var alike = Alike(row);
				if (alike[0] != row) return;
				string said = UiText.Of(row.residentValueText);
				b.Line("panel.slots:" + row.transform.parent.GetInstanceID() + ":" + said, () =>
					alike.Count > 1 ? Localization.Plurals.Text("plurals.times", alike.Count, new { name = said, count = alike.Count }) : said)
					.WithValueDetails(row);
				return;
			}
			// What is wrong with the villager is spoken: the game shows each as a picture in the slot,
			// with its own tooltip. The game's summary of them is on Space.
			NodeVtable node;
			if (row.fillVacancyParent != null && row.fillVacancyParent.activeInHierarchy && row.fillVacancyButton != null)
				node = b.Button(row.fillVacancyButton, label);
			else if (row.button != null)
				node = b.Button(row.button, label);
			else
				node = b.Line(row, label);
			node.WithControlDetails(row);
			// The game's own button to take the worker out, beside the name, which it does not name. The
			// rows move up at once, so the button is then the next soldier's: that is said.
			var fire = row.fireVillagerButtonObj != null && row.fireVillagerButtonObj.activeInHierarchy
				? row.fireVillagerButtonObj.GetComponentInChildren<Button>() : null;
			if (fire != null) {
				System.Func<string> dismiss = () => Loc.T("panels.dismiss", new { name = UiText.Of(row.residentValueText) });
				b.Button(fire, dismiss).WithResult(() => Spoken.Join(SoldiersNow(), fire.isActiveAndEnabled ? dismiss() : null));
			}
		}
	}
}
