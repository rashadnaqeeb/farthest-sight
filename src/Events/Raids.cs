using System.Collections.Generic;
using System.Linq;
using FarthestSight.Events.Core;
using FarthestSight.Game;
using FarthestSight.Map;
using FarthestSight.Map.Scanner;
using FarthestSight.UI.Controls;
using TMPro;
using UnityEngine;

namespace FarthestSight.Events {
	/// <summary>
	/// Raids, from the moment the game shows one. The game puts "Raiders are approaching" on its top
	/// bar for ten seconds, an arrow at the screen's edge for each party, which points at it through
	/// the fog, and its banner on the minimap. Said here:
	/// - the game's line with where each party is, seen from the town: "Raiders are approaching, 190 ne of town";
	/// - where a party is as it comes within 100, 50 and 25 cells of the town;
	/// - the top bar's other alerts ("Your village is under attack"), when they come up;
	/// - the banner at the top of the screen: how the raid went ("Victory"), or the town's new tier.
	/// How many raiders there are is the game's own notification, once one is seen (<see cref="Blurbs"/>).
	///
	/// Only what the game's arrows show is told: not a party that waits for its ransom, was paid,
	/// or has begun to flee; nor a camp's own raiders.
	///
	/// All of it is read a few times a second and compared with the last time, so there is nothing
	/// to unhook.
	/// </summary>
	internal static class Raids {
		private static readonly EventDef Party = new EventDef("raiders", "mod", "events.notification", priority: -10);
		// The game takes the alert down and puts it up again as raiders come in and out of sight.
		private static readonly EventDef Alert = new EventDef("alert", "game", "events.notification", priority: -8, ongoingSeconds: 60);
		private static readonly EventDef Banner = new EventDef("banner", "game", "events.notification", priority: -6);

		private const float Every = 0.25f;

		// The distances from the town, in cells, at which a party is told of again.
		private static readonly int[] Steps = { 100, 50, 25 };

		// For each party told of, by the game's number for it, how many of the steps it has passed.
		private static readonly Dictionary<int, int> _passed = new Dictionary<int, int>();

		private static float _next;
		private static string _alert;
		private static int _banner;

		internal static void Tick() {
			if (Time.unscaledTime < _next) return;
			_next = Time.unscaledTime + Every;
			Parties();
			Alerts();
			Banners();
		}

		private static void Parties() {
			var raids = FfState.Manager?.combatManager?.raidIncursionTrackersRO;
			if (raids == null || raids.Count == 0) return;
			var town = MapGrid.Home();
			var from = MapGrid.Center(town);
			List<Vector2Int> fresh = null, nearer = null;
			foreach (var raid in raids) {
				if (raid == null || raid.isRaidCampIncurson) continue;
				foreach (var party in raid.activeRaiderGroupsRO) {
					if (party == null || !Shown(party)) continue;
					party.GetClosestEnemyPosition(from, out var at, ignoreDefending: true);
					var cell = at == Vector3.zero ? null : MapGrid.CellOf(at);
					if (cell == null) continue;
					int distance = Mathf.Abs(cell.Value.x - town.x) + Mathf.Abs(cell.Value.y - town.y);
					int passed = Steps.Count(step => distance <= step);
					bool known = _passed.TryGetValue(party.groupID, out int before);
					if (known && passed <= before) continue;
					_passed[party.groupID] = passed;
					if (known) (nearer ??= new List<Vector2Int>()).Add(cell.Value);
					else (fresh ??= new List<Vector2Int>()).Add(cell.Value);
				}
			}
			if (fresh != null) Say(GameText.Get(Approaching), town, fresh);
			if (nearer != null) Say(GameText.Get("UnitWidgetDisplayName_Raider"), town, nearer);
		}

		// As the game's arrows have it (UIAttackHUDUI.GetEnemyPositions).
		private static bool Shown(RaiderGroup party) =>
			!party.waitingOnRansomResult && !party.ransomStavedOff && party.percGroupLeftNotRetreating > 0.9f;

		private static void Say(string what, Vector2Int town, List<Vector2Int> cells) {
			var geometry = MapScanner.Instance.Nav.Geometry;
			var home = new ScanPos(town.x, town.y);
			var ways = cells.Select(cell => geometry.CompassString(home, new ScanPos(cell.x, cell.y))).Distinct();
			GameEvents.Raise(Party, Loc.T("events.raid", new { what, ways = string.Join(", ", ways) }), null, new EventPlace(cells[0].x, cells[0].y));
			// And the scanner's beep toward it from the cursor (asked by the owner): the game's own
			// sounds of a raid are heard from the camera, far from the cursor.
			if (!GameEvents.Quiet) MapScanner.Instance.Cue(new ScanPos(cells[0].x, cells[0].y));
		}

		private const string Approaching = "UITopBar_EarlyAttackAlertDescription";

		// The top bar's alert, less the one said with the way to the raiders.
		private static void Alerts() {
			string now = Hud.TopBar.Attack();
			if (now == _alert) return;
			_alert = now;
			if (now != null && now != GameText.Get(Approaching)) GameEvents.Raise(Alert, now, null, null);
		}

		// The banner the game fades in at the top of the screen. Its words are put in as it is shown,
		// so they are read one look after it is first there.
		private static void Banners() {
			var bar = Hud.TopBar.Bar;
			var parent = bar != null && bar.isTriumphBannerActive ? bar.triumphBannerParent : null;
			int count = parent != null ? parent.transform.childCount : 0;
			var banner = count > 0 ? parent.transform.GetChild(count - 1) : null;
			int id = banner != null ? banner.GetInstanceID() : 0;
			if (id == 0) {
				_banner = 0;
				return;
			}
			if (id == _banner) return;
			if (id != -_banner) {
				_banner = -id;
				return;
			}
			_banner = id;
			var said = banner.GetComponentsInChildren<TMP_Text>(false).Select(text => UiText.Of(text)).Where(text => !string.IsNullOrWhiteSpace(text)).Distinct();
			GameEvents.Raise(Banner, Spoken.Join(said.ToArray()), null, null);
		}

		/// <summary>Another settlement, or none.</summary>
		internal static void Reset() {
			_passed.Clear();
			_next = 0f;
			_alert = null;
			_banner = 0;
		}
	}
}
