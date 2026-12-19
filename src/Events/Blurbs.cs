using System;
using System.Collections;
using System.Collections.Generic;
using FarthestSight.Events.Core;
using HarmonyLib;
using UnityEngine;

namespace FarthestSight.Events {
	/// <summary>
	/// The game's notifications ("blurbs": a death, a fire, a trader, a shortage), spoken as the
	/// game shows them. Every one passes through <c>UIBlurbDisplay.InstantiateNewBlurb</c>, and the
	/// game checks its own notification switches before calling it, so what arrives there is what
	/// the player left on. The title is spoken; the description is kept in the history after it.
	/// The place is the cell of the thing the notification is about.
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
				string description = blurbContainer.GetLocalizedDescription();
				GameEvents.Raise(GameEvents.Notification, title, description, Place(blurbContainer));
			} catch (Exception e) {
				LogOnce.Error("[events] blurb", e);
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
