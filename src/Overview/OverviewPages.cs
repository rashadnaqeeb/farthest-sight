using FarthestSight.Game;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine.UI;

namespace FarthestSight.Overview {
	/// <summary>How each page of the town overview is read.</summary>
	internal static class OverviewPages {
		internal static ViewReader Reader(GraphBuilder b, UITownOverview.OverviewTab tab, UnityEngine.GameObject content) {
			var reader = new ViewReader(b);
			// The town centre's upgrade: requirements and cost said with their rows.
			Panels.PanelSections.Upgrades(b, reader, content.transform);
			var slim = content.GetComponent<UIResourcesInStorageWindow_Slim>();
			if (slim != null) {
				// The view options are buttons with a check mark: read as switches.
				Check(b, reader, slim.showEmptyItemsButton, slim.showEmptyItemsCheckmark);
				Check(b, reader, slim.showEmptyItemsLastButton, slim.showEmptyItemsLastCheckmark);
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
			var node = buttons ? b.Stepper(label, value, entry.assignedDownButton, entry.assignedUpButton)
				: b.Line(entry, () => Spoken.Join(label(), value()));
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

		// The laborers kept back when professions refill on their own: a number with the game's minus
		// and plus, named by its tooltip (the game draws "MIN").
		private static void LeastLaborers(GraphBuilder b, TMPro.TMP_Text shown) {
			var part = shown.GetComponentInParent<UIProfessionListWindowEntry>();
			if (part == null) return;
			Button minus = null, plus = null;
			foreach (var button in part.GetComponentsInChildren<Button>(false))
				for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
					switch (button.onClick.GetPersistentMethodName(i)) {
						case nameof(UIProfessionListWindow.OnLaborerMinDecreaseeClick): minus = button; break;
						case nameof(UIProfessionListWindow.OnLaborerMinIncreaseClick): plus = button; break;
					}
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
		// Inside: each year the game shows as a line ("Year I, Beans March to May"), the diseases,
		// then the game's buttons. The game shows one year until its Expand button is pressed, and
		// then swaps that button for one with no name that folds the years away again: the pair is
		// one switch, "Expand, off". Years are edited in the field's own panel, which Go to Crop
		// Field opens; the summary's Clear Selected Crop has nothing to act on here and is left out.
		private static void CropField(GraphBuilder b, UICropSummarySection section) {
			var field = section.dataHandler != null && !section.dataHandler.Equals(null) ? section.dataHandler.gameObject : null;
			// By the field, not the row: the game hands its rows out again as fields come and go.
			var id = ControlId.Referenced(section, "crops.field:" + (field != null ? field.GetInstanceID() : section.GetInstanceID()));
			b.BeginGroup(id, GraphNodes.Group(() => CropFieldName(section)));
			if (b.IsExpanded(id)) {
				if (section.scheduleBars != null)
					foreach (var bar in section.scheduleBars) {
						if (bar == null || !bar.gameObject.activeInHierarchy) continue;
						var year = bar;
						b.Line(year, () => Panels.CropRotation.YearLine(year));
					}
				if (section.diseasePanel != null) new ViewReader(b).Read(section.diseasePanel);
				Button expand = null, retract = null;
				foreach (var button in section.GetComponentsInChildren<Button>(true)) {
					if (button.name == "ExpandButton") expand = button;
					else if (button.name == "RetractButton") retract = button;
				}
				if (expand != null && retract != null) {
					Button more = expand, fewer = retract;
					b.AddItem(ControlId.Referenced(more, "crops.expand:" + more.GetInstanceID()), ControlNodes.Switch(more,
						() => fewer.gameObject.activeInHierarchy ? fewer : more,
						() => ControlNodes.State(fewer.gameObject.activeInHierarchy),
						() => ControlLabels.Of(more)));
				}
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
			if (button != null) b.Button(button, label);
			else b.Line(item, label);
		}
	}
}
