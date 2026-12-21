using System;
using System.Collections;
using System.Collections.Generic;
using FarthestSight.Events.Core;
using HarmonyLib;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Events {
	/// <summary>
	/// The game's notifications ("blurbs": a death, a fire, a trader, a shortage), spoken as the
	/// game shows them. Every one passes through <c>UIBlurbDisplay.InstantiateNewBlurb</c>, and the
	/// game checks its own notification switches before calling it, so what arrives there is what
	/// the player left on. The title is spoken; the description is kept in the history after it.
	/// The place is the cell of the thing the notification is about.
	///
	/// The game's hints and its short feedback messages after an action come the same way.
	///
	/// The game calls the method a second time for a notification that waited for room on the
	/// screen: that call is not spoken again. The patch is undone in <see cref="Dispose"/>.
	/// </summary>
	internal static class Blurbs {
		private const string HarmonyId = "farthestsight.events.blurbs";
		private static HarmonyLib.Harmony _harmony;

		internal static void Install() {
			if (_harmony != null) return;
			_harmony = new HarmonyLib.Harmony(HarmonyId);
			try {
				var method = AccessTools.Method(typeof(UIBlurbDisplay), nameof(UIBlurbDisplay.InstantiateNewBlurb));
				_harmony.Patch(method, prefix: new HarmonyMethod(typeof(Blurbs), nameof(Prefix)));
				var raid = AccessTools.Method(typeof(UIRaiderPreparationWarningWindow), nameof(UIRaiderPreparationWarningWindow.Init));
				_harmony.Patch(raid, postfix: new HarmonyMethod(typeof(Blurbs), nameof(RaidPostfix)));
				var feedback = AccessTools.Method(typeof(UIDirectFeedback), nameof(UIDirectFeedback.Init));
				_harmony.Patch(feedback, postfix: new HarmonyMethod(typeof(Blurbs), nameof(FeedbackPostfix)));
				var hint = AccessTools.Method(typeof(UIHintMessage), nameof(UIHintMessage.Initalize));
				_harmony.Patch(hint, postfix: new HarmonyMethod(typeof(Blurbs), nameof(HintPostfix)));
			} catch (Exception e) {
				Main.Log?.Error("[events] blurb patch failed: " + e);
				Dispose();
			}
		}

		internal static void Dispose() {
			if (_harmony == null) return;
			try {
				_harmony.UnpatchSelf();
			} catch (Exception e) {
				Main.Log?.Error("[events] blurb unpatch failed: " + e);
			}
			_harmony = null;
		}

		private static void Prefix(UIBlurbDisplay __instance, BlurbContainer blurbContainer) {
			// Timed: this runs inside the game's own update, where the tick's timing does not see it.
			long started = Hitches.Start();
			try {
				if (blurbContainer == null || __instance == null || !__instance.gameObject.activeInHierarchy) return;
				// A notification that waited is handed over again when room frees: said already.
				var waiting = __instance.waitingBlurbQ;
				if (waiting != null && waiting.Count > 0 && ReferenceEquals(waiting[0], blurbContainer)) return;
				blurbContainer.UpdateArgs();
				string title = blurbContainer.GetLocalizedTitle();
				if (string.IsNullOrWhiteSpace(title)) return;
				// An update of a notification already up (a fight still going on) replaces it in
				// place: said again only when its title changes. One that adds to a count (another
				// death) is a new event.
				var shown = Matching(__instance, blurbContainer);
				if (shown != null && blurbContainer.blurbConsolidationType == BlurbConsolidationType.OVERWRITE
					&& shown.GetLocalizedTitle() == title) return;
				// A fight's notification is raised with one blow alone; the one on the screen, which
				// takes the blow in after this, has the whole fight.
				var told = blurbContainer;
				if (shown is CombatBlurbContainer) {
					told = shown;
					told.UpdateArgs();
				}
				string description = told.GetLocalizedDescription();
				GameEvents.Raise(blurbContainer is CombatBlurbContainer ? GameEvents.Fight : GameEvents.Notification,
					title, description, Place(blurbContainer), subject: blurbContainer.consolidateId);
			} catch (Exception e) {
				LogOnce.Error("[events] blurb", e);
			} finally {
				Hitches.End("event", "blurb", started);
			}
		}

		// The game's warning that raiders are preparing. Said from the call that fills it: with the
		// game's pause on raids switched off it opens and closes at once.
		private static void RaidPostfix(UIRaiderPreparationWarningWindow __instance) {
			// Timed: this runs inside the game's own update, where the tick's timing does not see it.
			long started = Hitches.Start();
			try {
				var text = __instance.windowText;
				string title = FarthestSight.Game.GameText.Get("UIRaiderPreparationWarningWindow_Title");
				// With the game's pause on raids the window stays up, and its screen reads it.
				GameEvents.Raise(GameEvents.Raid, Spoken.Join(title, text != null ? UiText.Of(text) : null), null, null, silent: __instance.isOpen);
			} catch (Exception e) {
				LogOnce.Error("[events] raid warning", e);
			} finally {
				Hitches.End("event", "raid warning", started);
			}
		}

		// The game's short messages after an action of the player's ("Not enough gold"). Placing
		// says its own refusals already (the map's placement modes), so those two are left out.
		private static void FeedbackPostfix(UIDirectFeedback __instance, UIDirectFeedbackDefinition def) {
			// Timed: this runs inside the game's own update, where the tick's timing does not see it.
			long started = Hitches.Start();
			try {
				if (def == null || string.IsNullOrEmpty(def.message)) return;
				var map = FarthestSight.Game.FfState.Manager?.assetMapManager?.uiAssetMap;
				if (map != null && (def == map.invalidBuildingPlacementFeedback || def == map.cantBuildInFogOfWarFeedback)) return;
				string text = UiText.Of(__instance.text);
				if (string.IsNullOrWhiteSpace(text)) return;
				GameEvents.Raise(GameEvents.Feedback, text, null, null);
			} catch (Exception e) {
				LogOnce.Error("[events] feedback", e);
			} finally {
				Hitches.End("event", "feedback", started);
			}
		}

		// The game's hints ("Your villagers need firewood"), shown at the side as the game decides,
		// under its own hint settings. The place is the first thing the hint points at.
		private static void HintPostfix(UIHintMessage __instance, UIHintMessageEntry messageEntry) {
			// Timed: this runs inside the game's own update, where the tick's timing does not see it.
			long started = Hitches.Start();
			try {
				string text = __instance.text != null ? UiText.Of(__instance.text) : null;
				if (string.IsNullOrWhiteSpace(text)) return;
				EventPlace? place = null;
				var at = Where(messageEntry?.objectsAffectedRO);
				var cell = at != null ? Map.MapGrid.CellOf(at.Value) : null;
				if (cell != null) place = new EventPlace(cell.Value.x, cell.Value.y);
				GameEvents.Raise(GameEvents.Hint, text, null, place);
			} catch (Exception e) {
				LogOnce.Error("[events] hint", e);
			} finally {
				Hitches.End("event", "hint", started);
			}
		}

		// The notification on the screen, waiting, or standing as an icon, that this one would merge into.
		private static BlurbContainer Matching(UIBlurbDisplay display, BlurbContainer container) {
			if (display.activeBlurbQ != null)
				foreach (var blurb in display.activeBlurbQ)
					if (blurb != null && blurb.blurbContainer != null && blurb.blurbContainer.IsMatchingBlurb(container)) return blurb.blurbContainer;
			if (display.waitingBlurbQ != null)
				foreach (var waiting in display.waitingBlurbQ)
					if (waiting != null && waiting.IsMatchingBlurb(container)) return waiting;
			var definition = container.blurbDefinition;
			if (definition != null && display.blurbDefToCriticalBlurbDict != null
				&& display.blurbDefToCriticalBlurbDict.TryGetValue(definition, out var critical)
				&& critical != null && critical.blurbContainer != null && critical.blurbContainer.IsMatchingBlurb(container))
				return critical.blurbContainer;
			return null;
		}

		// The fields the game's notification kinds keep what they are about in.
		private static readonly string[] PlaceFields = {
			"singleBuilding", "singleVillager", "singleObject", "singleTradeWagon", "singleHerd", "singleContainer",
			"buildingList", "villagerList", "gameObjectList", "tradeWagonList", "herdList", "deathContainers",
			"enemyUnitsInCombat", "datas",
		};

		/// <summary>The cell of what a notification is about, or null.</summary>
		private static EventPlace? Place(BlurbContainer container) {
			var t = Traverse.Create(container);
			foreach (string name in PlaceFields) {
				var field = t.Field(name);
				if (!field.FieldExists()) continue;
				var at = Where(field.GetValue());
				if (at == null) continue;
				var cell = Map.MapGrid.CellOf(at.Value);
				if (cell != null) return new EventPlace(cell.Value.x, cell.Value.y);
			}
			return null;
		}

		private static Vector3? Where(object thing) {
			switch (thing) {
				case null: return null;
				case Component component: return component != null ? component.transform.position : (Vector3?)null;
				case GameObject obj: return obj != null ? obj.transform.position : (Vector3?)null;
				case Herd herd: return herd.homeBuilding != null ? herd.homeBuilding.transform.position : (Vector3?)null;
				case string _: return null;
				case IList list:
					foreach (var item in list) {
						var at = Where(item);
						if (at != null) return at;
					}
					return null;
			}
			// A record of the game's own (a death, a field): its place or the object it names.
			var t = Traverse.Create(thing);
			foreach (string name in new[] { "deathLocation", "position", "cropfield", "cropField", "building" }) {
				var member = t.Property(name);
				if (!member.PropertyExists()) member = t.Field(name);
				if (!member.FieldExists() && !member.PropertyExists()) continue;
				var value = member.GetValue();
				if (value is Vector3 v) return v;
				var at = Where(value);
				if (at != null) return at;
			}
			return null;
		}
	}
}
