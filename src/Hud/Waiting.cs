using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Map;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Hud {
	/// <summary>
	/// The icons the game keeps at the side of the screen for what waits on the player, as the HUD's
	/// stop "Waiting" (the owner's name, 2026-12-22): an invading army the player told to wait, new
	/// arrivals at the gate, a trader at the trading post, and the standing warnings (soldiers
	/// unpaid, predators attacking, buildings destroyed). Each is named by the game's title for it,
	/// and Enter is the icon's click: the ransom window, the arrivals window, or the game's popup,
	/// which <see cref="WaitingPopupScreen"/> reads.
	///
	/// The icons have no tooltip; their title is what the game's popup shows on top.
	/// </summary>
	internal static class Waiting {
		/// <summary>The game's notifications display, a child of its window canvas; null outside a
		/// settlement. Its children are asked, never the scene.</summary>
		internal static UIBlurbDisplay Display {
			get {
				var canvas = FfState.Manager?.uiManager?.windowCanvas;
				if (canvas == null) return null;
				var root = canvas.transform;
				for (int i = 0; i < root.childCount; i++) {
					var found = root.GetChild(i).GetComponent<UIBlurbDisplay>();
					if (found != null) return found;
				}
				return null;
			}
		}

		/// <summary>The icons shown now, in the game's order.</summary>
		internal static List<UICriticalBlurb> Icons(UIBlurbDisplay display) {
			var icons = new List<UICriticalBlurb>();
			var group = display != null ? display.criticalBlurbGroup : null;
			if (group == null) return icons;
			for (int i = 0; i < group.childCount; i++) {
				var icon = group.GetChild(i).GetComponent<UICriticalBlurb>();
				if (icon != null && icon.gameObject.activeInHierarchy && icon.expandButton != null) icons.Add(icon);
			}
			return icons;
		}

		internal static void RegisterHud() {
			SettlementMap.Hud.Add("waiting", 120, b => {
				var display = Display;
				var icons = Icons(display);
				if (icons.Count == 0) return;
				b.PushList(Loc.T("hud.waiting"));
				foreach (var icon in icons) {
					var i = icon;
					b.Button(i.expandButton, () => Name(display, i));
				}
				b.PopContext();
			});
		}

		// The game's title, and how many when the icon stands for several (traders). The army's
		// icon and the arrivals' have no title of their own: they are named by the window they open.
		private static string Name(UIBlurbDisplay display, UICriticalBlurb icon) {
			string title;
			if (ReferenceEquals(icon, display.invadingArmyNotification))
				title = GameText.Get(FfState.Manager?.combatManager != null && !FfState.Manager.combatManager.isInvadingArmyMostRecentRansomRequest
					? "UIRansomEventWindow_RaidersTitle" : "UIRansomEventWindow_Title");
			else if (ReferenceEquals(icon, display.immigrationNotification))
				title = GameText.Get("UITriggeredImmigrationEventWindow_Title");
			else {
				title = icon.title;
				if (string.IsNullOrWhiteSpace(title) && icon.blurbContainer != null) title = icon.blurbContainer.GetLocalizedTitle();
			}
			title = TextUtil.StripRichText(title);
			int count = icon.GetCount();
			return count > 1 ? Spoken.Join(title, count.ToString()) : title;
		}
	}

	/// <summary>
	/// The game's popup for a side icon (<c>UIBlurbDisplay.criticalPopup</c>): its title as the
	/// screen's name, its text, then Find and Rebuild All when the game shows them. Find moves the
	/// game's camera to what the warning is about, stepping through them on each press; the cursor
	/// goes there too, by the scanner's jump, so Backspace brings it back. Escape is the icon's
	/// click again, which is how the game closes the popup.
	/// </summary>
	internal sealed class WaitingPopupScreen: ViewScreen<Transform> {
		public override string Key => "settlement.waiting.popup";
		// Under the building panels: Find selects a building and its panel opens over the popup.
		public override int Layer => Layers.Panel - 5;

		protected override Transform Locate() => null;

		protected override Transform Resolve() {
			if (FfState.Scene != FfState.GameScene) return null;
			var display = Waiting.Display;
			return display != null ? display.criticalPopup : null;
		}

		protected override bool IsShown(Transform view) => view.gameObject.activeInHierarchy;

		protected override string Title(Transform view) => UiText.Of(Waiting.Display?.criticalPopupTitle);

		protected override object Subject(Transform view) => Waiting.Display?.criticalPopupBlurbContainer;

		protected override void Close(Transform view) {
			var display = Waiting.Display;
			if (display == null) return;
			var shown = display.criticalPopupBlurbContainer;
			foreach (var icon in Waiting.Icons(display))
				if (shown != null && ReferenceEquals(icon.blurbContainer, shown)) {
					ControlNodes.Click(icon.expandButton);
					return;
				}
			// Its icon gone: the game's own way of putting the popup away.
			display.OpenCriticalBlurbPopup(null);
		}

		protected override void Build(GraphBuilder b, Transform view) {
			var display = Waiting.Display;
			if (display == null) return;
			b.BeginStop("popup");
			if (display.criticalPopupText != null) b.Text(display.criticalPopupText);
			var find = display.criticalFindButton;
			if (find != null && GraphBuilderControls.Shown(find))
				b.AddItem(ControlNodes.Id(find), GraphNodes.Button(() => Loc.T("hud.waiting.find"), () => Find(find)));
			var rebuild = display.criticalRebuildAllButton;
			if (rebuild != null) b.Button(rebuild, () => GameText.Get("UIBlurb_RebuildAllButton"));
		}

		// The game's Find, then the cursor to where it sent the camera.
		private static void Find(Button find) {
			var camera = FfState.Manager?.cameraManager;
			Vector3? before = camera != null ? camera.desiredTarget : (Vector3?)null;
			ControlNodes.Click(find);
			if (camera == null || before == null || camera.desiredTarget == before.Value) return;
			var cell = MapGrid.CellOf(camera.desiredTarget);
			if (cell == null) return;
			Map.Scanner.MapScanner.Instance.JumpCursor(new Map.Scanner.ScanPos(cell.Value.x, cell.Value.y));
		}
	}
}
