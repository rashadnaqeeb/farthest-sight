using FarthestSight.Game;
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
				Check(b, reader, slim.showCategoriesButton, slim.showCategoriesCheckmark);
				Check(b, reader, slim.inlineCategoriesButton, slim.inlineCategoriesCheckmark);
			}
			// Settlement items: each category as its name and total, then its items, an item as its
			// name and count. The game shows an icon and the count; Enter shows its details below.
			reader.On<UIResourcesInStorageWindowCategory>(category => {
				var title = category.categoryText != null ? category.categoryText.transform.parent : null;
				if (title != null) b.Line(title, () => Spoken.Join(UiText.Of(category.categoryText), UiText.Of(category.categoryTotalCount)));
				foreach (var item in category.uiItems)
					if (item != null && item.gameObject.activeInHierarchy) StorageItem(b, item);
			});
			reader.On<UIResourcesInStorageWindowItem>(item => StorageItem(b, item));

			var professions = content.GetComponent<UIProfessionListWindow>();
			reader.On<UIProfessionListWindowEntry>(entry => {
				Profession(b, entry);
				// The laborers' row holds the switch for refilling professions on its own.
				var auto = professions != null ? professions.autoSwapButton : null;
				if (auto != null && auto.transform.IsChildOf(entry.transform) && professions.autoSwapCheckbox != null) {
					var row = auto.transform.parent;
					b.Toggle(auto, () => professions.autoSwapCheckbox.gameObject.activeSelf, () => Spoken.Texts(row));
				}
			});
			return reader;
		}

		private static void Check(GraphBuilder b, ViewReader reader, Button button, Image mark) {
			if (button == null || mark == null) return;
			// A box beside its words ("Auto-Refill Professions"): the row is the switch.
			var row = button.transform.parent;
			if (row != null && row.GetComponentsInChildren<Selectable>(true).Length == 1 && string.IsNullOrWhiteSpace(ControlLabels.Of(button))) {
				reader.At(row, () => b.Toggle(button, () => mark.gameObject.activeSelf, () => Spoken.Texts(row)));
				return;
			}
			reader.At(button, () => b.Toggle(button, () => mark.gameObject.activeSelf));
		}

		// A profession: its name, then assigned of the places for it, and the bedridden among them.
		// Left and Right press the game's minus and plus.
		private static void Profession(GraphBuilder b, UIProfessionListWindowEntry entry) {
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
			if (buttons) b.Stepper(label, value, entry.assignedDownButton, entry.assignedUpButton);
			else b.Line(entry, () => Spoken.Join(label(), value()));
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
