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
			b.BeginStop("panel");
			var reader = Reader(b);
			// A building's panel: each of the game's folding sections is a Tab stop of its own,
			// its header first.
			if (view is UIBuildingInfoWindow_New top) Top(b, reader, top);
			if (view is UIBuildingInfoWindow_New building)
				foreach (var (key, part) in Sections(building)) {
					if (part == null) continue;
					var root = part.transform;
					reader.At(root, () => {
						if (Empty(root)) return;
						b.BeginStop(key);
						var inside = Reader(b);
						if (key == "occupancy") Occupancy(b, inside, building);
						if (building.shelterNeedsDisplay != null) Titled(b, inside, building.shelterNeedsDisplay.transform);
						if (building.stateBreakdownGraph != null) Titled(b, inside, building.stateBreakdownGraph.transform);
						Upgrades(b, inside, root);
						inside.Read(root);
						// What the panel holds after the section is the panel's again.
						b.BeginStop("panel");
					});
				}
			// A resource's name, a field only a pet's window lets the player change: greyed, it only
			// repeats the panel's title.
			if (view is UIHarvestableResourceWindow harvest && harvest.nameInputField != null && !harvest.nameInputField.interactable)
				reader.Skip(harvest.nameInputField);
			else if (view is UIHarvestableResourceWindow pet) Name(reader, pet.nameInputField, pet.editNameButton);
			if (view is UIVillagerWindow_New villager) Villager(b, reader, villager);
			if (view is UIBuildsiteWindow_New site) BuildSite(b, reader, site);
			if (view is UICropInfoWindowGameLayer) {
				CropRows(b, reader, view.transform);
				CropRotation.Declare(b, reader, view.transform);
			}
			Upgrades(b, reader, view.transform);
			if (view is UIHarvestableResourceWindow dig)
				Crew(b, reader, view.transform, () => GameText.Get("UIFertilityHUD_Title_NumWorkers"), dig.excavatorsAssignedText, dig.excavatorsAvailableText,
					() => dig.resource != null ? dig.resource.storage : null);
			reader.Read(view.transform);
			if (view is UIBuildsiteWindow_New { salvageButton: not null } built)
				b.Button(built.salvageButton, () => GameText.Get("BuildingInfo_ButtonSalvage"));
			// A service building: the homes it reaches.
			if (view is UIBuildingInfoWindow_New && view.targetObject != null) {
				var target = view.targetObject.GetComponent<Building>();
				// Back in the panel's own stop, after the folding sections' stops.
				if (target != null) b.BeginStop("panel").Line("panel.coverage", () => Map.Coverage.Panel(target));
			}
		}

		// A folding section that shows nothing but its heading ("Details" with no one working yet).
		private static bool Empty(Transform section) {
			UiText.Under(section, _texts);
			if (_texts.Count > 1) return false;
			return section.GetComponentInChildren<GenericTooltipDataProvider>(false) == null;
		}

		// The top of a building's panel. The build menu's category icon is left out: it says which
		// tab of the build menu the building is in. So is the heading over the description. The
		// production switch is on while the building works: the game's own switch is the reverse,
		// on when work is stopped, and is named by its long tooltip in some buildings.
		private static void Top(GraphBuilder b, ViewReader reader, UIBuildingInfoWindow_New w) {
			reader.Skip(w.buildingCategoryImage);
			// The building's name, a field the game shows greyed where the building cannot be
			// renamed: then it only repeats the panel's title.
			if (w.nameInputField != null && !w.nameInputField.interactable) reader.Skip(w.nameInputField);
			// A storehouse's help switch, which shows the game's hint on storage limits.
			if (w.helpToggle != null) reader.Use(w.helpToggle, ControlNodes.Toggle(w.helpToggle, () => GameText.Get("Label_Hints")));
			if (w.descriptionText != null) reader.Skip(w.descriptionText.transform.parent.Find("Building Info Title Text"));
			Desirability(b, reader, w);
			// The arrows beside the title, which select the previous or next building of this kind.
			if (w.cycleBuildingsLeft != null) reader.Use(w.cycleBuildingsLeft, ControlNodes.Button(w.cycleBuildingsLeft, () => Loc.T("panels.cycle.previous")));
			if (w.cycleBuildingsRight != null) reader.Use(w.cycleBuildingsRight, ControlNodes.Button(w.cycleBuildingsRight, () => Loc.T("panels.cycle.next")));
			var production = w.productionToggle;
			if (production != null)
				reader.Use(production, ControlNodes.Toggle(production, () => !production.isOn, () => GameText.Get("BuildingWindow_Tab_Production")));
		}

		// A group of bars under a title ("Basic Needs:", "State Breakdown:"): the title is said on
		// entering its bars, so each bar is heard with it ("Basic Needs, Food: 40%"). "also" is a
		// bar that belongs with them and stands outside the group.
		internal static void Titled(GraphBuilder b, ViewReader reader, Transform group, Component also = null) {
			var title = group.Find("Title Text")?.GetComponent<TMPro.TMP_Text>();
			if (title == null) return;
			bool any = false;
			for (int i = 0; i < group.childCount && !any; i++) {
				var child = group.GetChild(i);
				any = child != title.transform && child.gameObject.activeSelf && child.GetComponent<GenericTooltipDataProvider>() != null;
			}
			if (!any) return;
			reader.At(group, () => {
				b.PushContext(TextUtil.WithoutColon(UiText.Of(title)), positions: false);
				Reader(b).Skip(title).Read(group);
				if (also != null) Reader(b).Read(also.transform);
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
			}).WithDetails(Details.OfControl(tip)));
		}

		// A workplace's workers: the section's heading, the count and the game's minus and plus as one
		// stepper ("Occupancy, 2/4, 3 open"). The game names neither button.
		private static void Occupancy(GraphBuilder b, ViewReader reader, UIBuildingInfoWindow_New building) {
			var info = building.occupancyInfo;
			if (info == null || info.professionInfoObject == null || !info.professionInfoObject.activeInHierarchy) return;
			var count = info.professionCountText;
			var minus = info.decrementCountButton;
			var plus = info.incrementCountButton;
			if (count == null || minus == null || plus == null) return;
			var heading = info.professionInfoObject.transform.parent.Find("SlotControls/Label");
			var name = heading != null ? heading.GetComponent<TMPro.TMP_Text>() : null;
			if (name != null) reader.Skip(name);
			// The game's count is who works there out of the most it can take; the buttons open and
			// close places, which the count does not show.
			reader.At(info.professionInfoObject.transform, () => b.Stepper(
				() => name != null ? UiText.Of(name) : null,
				() => Spoken.Join(UiText.Of(count), info.assignments != null ? Loc.T("panels.occupancy.slots", new { count = info.assignments.GetCurrentSlotCount() }) : null),
				minus, plus));
		}

		// An upgrade's requirements, cost and bonuses: each column's heading said with its rows
		// ("Upgrade Cost, 10 Wood Planks"), not as a line of its own.
		internal static void Upgrades(GraphBuilder b, ViewReader reader, Transform window) {
			foreach (var panel in window.GetComponentsInChildren<UIBuildingProgressionSimple>(false))
				foreach (var part in new[] { panel.upgradeReqsParent, panel.upgradeMaterialsParent, panel.upgradeBonusParent }) {
					if (part == null) continue;
					var column = part.transform;
					var title = Title(column);
					if (title == null) continue;
					// The heading is said on entering its rows, so each row is heard with it.
					reader.At(column, () => {
						b.PushContext(TextUtil.WithoutColon(UiText.Of(title)), positions: false);
						Reader(b).Skip(title).Read(column);
						b.PopContext();
					});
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

		// A crop field's yield factors are rows of a percentage, then a bar holding its name: one
		// line each, name first, with the row's tooltip (its effect on the yield) on Space.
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
					if (tip != null) node.WithDetails(Details.OfControl(tip));
				});
			}
		}

		private static readonly List<Graphic> _texts = new List<Graphic>();

		private static IEnumerable<(string key, GameObject part)> Sections(UIBuildingInfoWindow_New w) {
			yield return ("occupancy", w.collapsibleParent_occupancy);
			yield return ("efficiency", w.collapsibleParent_efficiency);
			yield return ("misc", w.collapsibleParent_misc);
			yield return ("storage", w.collapsibleParent_storage);
			yield return ("yearly", w.collapsibleParent_yearlyProduction);
		}

		internal static ViewReader Reader(GraphBuilder b) => new ViewReader(b)
			.On<UIBuildingInfoWindowSubWidgetManufacturingSliders>(widget => Recipes(b, widget))
			.On<UIBuildingInfoWindowSubWidgetManufactureItemIcon>(icon => {
				if (icon.button != null) b.Button(icon.button, () => ItemIcon(icon));
				else b.Line(icon, () => ItemIcon(icon));
			})
			.On<UIVillagerWindowResident>(row => Resident(b, row))
			.On<UIBuildingInfoWidgetCompostYard>(widget => Compost(b, widget))
			.On<UIBuildingSubWidgetHeavyTools>(widget => HeavyTools(b, widget))
			.On<UIBuildingInfoWindowStorageModuleSlim>(grid => StorageGrid(b, grid))
			.On<UIBuildingSubWidgetStorageBarrels>(widget => Barrels(b, widget))
			.On<UIForagingIcon>(icon => Forage(b, icon))
			.On<UIArboristInfo>(widget => Arborist(b, widget))
			.On<UIVillagerStorageWindow>(widget => VillagerStorage(b, widget))
			.On<UIBuildingInfoWindowWorkCampPanel>(widget => WorkCamp(b, widget))
			.On<UIRelicSlot>(slot => RelicSlot(b, slot))
			.On<UISubWidgetTempleControls>(widget => Temple(b, widget))
			.On<UISubWidgetAcademyControls>(widget => Academy(b, widget))
			.On<UISubWidgetLivestockStatus>(widget => LivestockStatus(b, widget))
			.On<UISubWidgetLivestockControls>(widget => LivestockControls(b, widget));

		// A forager's choice of what to gather first: a switch per resource, named by the resource,
		// with how plentiful it is in the work area, which the game draws as up to three chevrons
		// ("Berries, abundance 2 of 3").
		private static void Forage(GraphBuilder b, UIForagingIcon icon) {
			var toggle = icon.prioritizedToggle;
			if (toggle == null) return;
			var node = b.Toggle(toggle, () => {
				string name = ItemNames.Of(icon.itemDisplayed) ?? TooltipSources.FirstRow(icon.tooltipProvider).name;
				// While none grows there the game's one mark is its "unavailable" picture.
				int level = icon.isUnavailable || icon.chevronImages == null ? 0 : icon.chevronImages.Count;
				return Spoken.Join(name, Loc.T("panels.forage.level", new { level }));
			});
			if (icon.tooltipProvider != null) node.WithDetails(Details.OfControl(icon.tooltipProvider));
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
				ShownText(count), ShownText(season))));
		}

		// An academy: the paper it holds is a count on an icon, said with the item's name ("Paper
		// 0"); the game's warning when there is none is on Space.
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
					if (warning != null) node.WithDetails(Details.OfControl(warning));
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
			// The relics the town holds, under the game's "Available Relics:", which it draws after
			// them in its layout.
			var relics = widget.relicDisplayEntryColumn1 != null ? widget.relicDisplayEntryColumn1.parent : null;
			TMPro.TMP_Text heading = null;
			foreach (var text in widget.GetComponentsInChildren<TMPro.TMP_Text>(true))
				if (text.name == "Available Relics Text") heading = text;
			if (relics != null && heading != null) {
				inside.Skip(heading);
				inside.At(relics, () => {
					b.Text(heading);
					var list = Reader(b);
					for (int i = 0; i < relics.childCount; i++) list.Read(relics.GetChild(i));
				});
			}
			for (int i = 0; i < widget.transform.childCount; i++) inside.Read(widget.transform.GetChild(i));
		}

		// A temple's relic slot: the game's list of relics to put in it, named by the relic there.
		// An empty slot is numbered; one the player cannot use yet is named by its tooltip, which
		// says why (more priests, an upgrade, a recent change).
		private static void RelicSlot(GraphBuilder b, UIRelicSlot slot) {
			var dropdown = slot.dropdown;
			bool usable = dropdown != null && dropdown.gameObject.activeInHierarchy && slot.button != null && slot.button.interactable;
			int number = slot.transform.GetSiblingIndex() + 1;
			// A relic in the slot is drawn as its icon; the game's list then shows a blank entry.
			// A slot that cannot be used adds the game's reason: locked after a change, too few priests.
			System.Func<string> why = () => usable || slot.tooltip == null ? null : TooltipSources.FirstRow(slot.tooltip).name;
			System.Func<string> name = () => slot.relic != null ? Spoken.Join(GameText.Get(slot.relic.titleTag), why())
				: usable ? Loc.T("panels.relic.slot", new { number }) : why();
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
					});
				};
				b.AddItem(id, node);
			} else if (slot.button != null) {
				b.AddItem(id, ControlNodes.Button(slot.button, name));
			}
		}

		// A work camp's balance between logs and stone: the slider's value is the two shares the game
		// shows at its ends ("Logs 2, Stone 1"), not its position.
		private static void WorkCamp(GraphBuilder b, UIBuildingInfoWindowWorkCampPanel widget) {
			var inside = Reader(b);
			var slider = widget.t1ratioSlider;
			if (slider != null) {
				if (widget.t1logRatioText != null) inside.Skip(widget.t1logRatioText);
				if (widget.t1stoneRatioText != null) inside.Skip(widget.t1stoneRatioText);
				inside.Use(slider, ControlNodes.Slider(slider, null, () => {
					var items = FfState.Manager != null ? FfState.Manager.workBucketManager : null;
					return Spoken.Join(
						Share(items != null ? ItemNames.Of(items.itemLogs) : null, widget.t1logRatioText),
						Share(items != null ? ItemNames.Of(items.itemStone) : null, widget.t1stoneRatioText));
				}));
			}
			for (int i = 0; i < widget.transform.childCount; i++) inside.Read(widget.transform.GetChild(i));
		}

		private static string Share(string name, TMPro.TMP_Text value) {
			string shown = ShownText(value);
			return shown == null ? null : name != null ? name + " " + shown : shown;
		}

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
					b.SetRegion(null).PushContext(TextUtil.WithoutColon(UiText.Of(heading)));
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
				if (tip != null) node.WithDetails(Details.OfControl(tip));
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
			foreach (var button in w.GetComponentsInChildren<Button>(false)) {
				// Following only moves the camera along.
				if (button.name == "FollowButton") reader.Skip(button);
				else if (button.name == "ShelterButton")
					reader.Use(button, ControlNodes.Button(button, () => GameText.Get("BuildersData_DisplayName_Shelter")));
			}
			if (w.villager != null) Name(reader, w.nameInputField, w.editNameButton);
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
					}).WithDetails(Details.OfControl(time));
				var needs = Reader(b);
				Need(b, needs, w.dietTooltipProvider, w.dietFillImage, invert: true);
				Need(b, needs, w.exposureTooltipProvider, w.exposureFillImage, invert: false);
				Need(b, needs, w.happinessTooltipProvider, w.happinessFillImage, invert: false);
				Need(b, needs, w.healthTooltipProvider, w.healthFillImage, invert: false);
				b.SetRegion(null).PushContext(GameText.Get("TownOverview_VillagerNeeds"));
				needs.Read(stats.transform);
				b.PopContext().SetRegion("villager");
			});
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
			}).WithDetails(Details.OfControl(tip)));
		}

		// What a villager has, under the game's "Villager Storage": each kind is a group, closed until
		// Right opens it ("Clothing"); a kind with nothing is a line, its caption and the game's
		// "None". What the game marks as worn or broken is said on the closed group too: its mark
		// is there to be seen at a glance.
		private static void VillagerStorage(GraphBuilder b, UIVillagerStorageWindow widget) {
			var inside = new ViewReader(b).On<UIBuildingInfoWindowStorageModuleItem>(item => StorageItem(b, item));
			b.SetRegion(null).PushContext(UiText.Of(widget.storageNameValue));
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
				b.BeginGroup(id, FarthestSight.UI.GraphNodes.Group(() => Spoken.Join(UiText.Of(shown), MarkedItems(items)), searchInside: true));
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
					if (text != null) inside.At(text, () => b.Text(text).WithDetails(Details.OfControl(feedTip)));
			for (int i = 0; i < widget.transform.childCount; i++) inside.Read(widget.transform.GetChild(i));
		}

		// A herd's or a kennel's buttons, named as the game names them where it has a name (the
		// generic reader finds it from the tooltip), and the number chosen for the open one of herd
		// size, slaughter or dividing, named by that button.
		private static void LivestockControls(GraphBuilder b, UISubWidgetLivestockControls widget) {
			var inside = new ViewReader(b);
			Count(inside, widget.herdSizeSlider, widget.herdSizeText, widget.herdSizeButton);
			Count(inside, widget.slaughterCountSlider, widget.slaughterCountText, widget.slaughterButton);
			Count(inside, widget.divideHerdSlider, null, widget.divideHerdButton);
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
			System.Func<string> title = () => Spoken.Join(ShownText(widget.titleText), ShownText(widget.descText));
			if (button != null && button.gameObject.activeInHierarchy && store != null) {
				var node = b.Toggle(button, () => widget.storageBuilding != null && !widget.storageBuilding.userDefinedStopStockingBarrels, title);
				if (widget.stockBarrelsTooltipProvider != null) node.WithDetails(Details.OfControl(widget.stockBarrelsTooltipProvider));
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
		// no name in any other building is short, and stays a list.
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
			bool any = false;
			foreach (var item in grid.GetComponentsInChildren<UIBuildingInfoWindowStorageModuleItem>(false)) any |= item != null;
			var boxes = grid.checkBoxCanvasGroup;
			NodeVtable header = null;
			if (boxes != null && boxes.alpha > 0.05f && boxes.interactable) {
				header = ControlNodes.Switch(boxes,
					() => Shown(grid.checkedObj) ?? Shown(grid.mixedObj) ?? Shown(grid.emptyObj),
					() => Shown(grid.checkedObj) != null ? ControlNodes.State(true)
						: Shown(grid.mixedObj) != null ? Loc.T("panels.storage.some") : ControlNodes.State(false),
					() => UiText.Of(name));
				header.SearchInside = true;
			}
			var id = ControlId.Referenced(grid, "storage.grid:" + grid.GetInstanceID());
			if (!any) {
				// The game's word for an empty list goes with its name.
				b.AddItem(id, header ?? FarthestSight.UI.GraphNodes.Text(() => Spoken.Join(UiText.Of(name),
					grid.emptyObject != null && grid.emptyObject.activeInHierarchy ? Spoken.Texts(grid.emptyObject.transform) : null)));
				return;
			}
			b.BeginGroup(id, header ?? FarthestSight.UI.GraphNodes.Group(() => UiText.Of(name), searchInside: true));
			if (b.IsExpanded(id)) Children(inside, grid.transform);
			b.EndGroup();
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
				if (tag != "") b.BeginGroup(id, FarthestSight.UI.GraphNodes.Group(() => GameText.Get(tag), searchInside: true));
				if (tag == "" || b.IsExpanded(id))
					foreach (var item in items[tag]) StorageItem(b, item);
				if (tag != "") b.EndGroup();
			}
		}

		// An item's name and count ("Grain 120"). Where the building takes it or not by the
		// player's choice, the item is that switch: Enter presses the game's box. Backspace is the
		// game's click on the item itself, which opens its storage limits where the building has
		// them.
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
					() => ControlNodes.State(item.IsChecked()), label));
			else if (limits)
				node = b.Button(button, label);
			else
				node = b.Line(item, label);
			if (limits && node.OnActivate != null && box != null && box.activeInHierarchy) node.OnSecondary = () => ControlNodes.Click(button);
			if (item.tooltipDataProvider != null) node.WithDetails(Details.OfControl(item.tooltipDataProvider));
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
				var node = b.Toggle(button, () => widget.building != null && widget.building.userEnabledHeavyTools, () => Spoken.Join(
					Spoken.Join(ShownText(widget.itemNameText)) is string tools
						? tools + (ShownText(widget.itemQuantityText) is string count ? " " + count : "")
						: null,
					widget.slider != null && widget.slider.gameObject.activeInHierarchy ? ShownText(widget.sliderValueText) : null));
				// What the tools' bar counts down is on the bar's own tooltip.
				var wear = widget.slider != null && widget.slider.transform.parent != null
					? widget.slider.transform.parent.GetComponentInChildren<GenericTooltipDataProvider>(false) : null;
				if (wear != null) node.WithControlDetails(wear);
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
						b.PushContext(TextUtil.WithoutColon(UiText.Of(heading)), positions: false);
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
					b.Slider(slider, label, () => (ratio != null ? UiText.Of(ratio) + " " : "") + UiText.Of(entry.sliderWidget.numBatchesText));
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

		private static void Resident(GraphBuilder b, UIVillagerWindowResident row) {
			System.Func<string> label = () => Spoken.Join(
				UiText.Of(row.residentValueText),
				row.residentStatusText != null && row.residentStatusText.gameObject.activeInHierarchy ? UiText.Of(row.residentStatusText) : null,
				row.productionHaltedImage != null && row.productionHaltedImage.gameObject.activeInHierarchy ? GameText.Get("ResourcesWindow_ProductionDetails_Status_Halted") : null);
			// What is wrong with the villager, why the slot is empty, then the game's summary of them:
			// the game shows each as a picture in the slot, with its own tooltip.
			NodeVtable node;
			if (row.fillVacancyParent != null && row.fillVacancyParent.activeInHierarchy && row.fillVacancyButton != null)
				node = b.Button(row.fillVacancyButton, label);
			else if (row.button != null)
				node = b.Button(row.button, label);
			else
				node = b.Line(row, label);
			node.WithControlDetails(row);
			// The game's own button to take the worker out, beside the name.
			var fire = row.fireVillagerButtonObj != null && row.fireVillagerButtonObj.activeInHierarchy
				? row.fireVillagerButtonObj.GetComponentInChildren<Button>() : null;
			if (fire != null) b.Button(fire);
		}
	}
}
