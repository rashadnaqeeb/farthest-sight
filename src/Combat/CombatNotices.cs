using System.Collections.Generic;
using FarthestSight.Events;
using FarthestSight.Events.Core;
using FarthestSight.Game;
using FarthestSight.Map;
using UnityEngine;

namespace FarthestSight.Combat {
	/// <summary>
	/// What a fight does that the game shows only in pictures, or not at all, spoken queued:
	/// - each of the player's soldiers wounded or killed, by name, as the game raises it
	///   (<c>VillagerWoundedEvent</c>, <c>VillagerDiedEvent</c>);
	/// - a party of raiders turning to flee, in the game's own words, which it has but never shows
	///   ("14 raiders are retreating!"), when the game counts the party as beaten;
	/// - a company starting to fight after a quiet spell.
	///
	/// The game's two events are listened to from the first frame of a settlement and let go in
	/// <see cref="Dispose"/>; the rest is read a few times a second.
	/// </summary>
	internal static class CombatNotices {
		private static readonly EventDef Casualty = new EventDef("casualty", "mod", "events.notification", priority: -4);
		private static readonly EventDef Retreat = new EventDef("retreat", "mod", "events.notification", priority: -7);
		private static readonly EventDef Engaged = new EventDef("engaged", "mod", "events.notification", priority: -6);

		private const float Every = 0.25f;
		// A company that has fought nobody for this long is quiet: its next fight is told again.
		private const float QuietSeconds = 20f;

		private static EventManager _listening;
		private static float _next;
		private static readonly HashSet<int> _fled = new HashSet<int>();                       // parties told of, by the game's number
		private static readonly Dictionary<string, float> _fighting = new Dictionary<string, float>(); // company id, when last seen fighting (game time)

		internal static void Tick() {
			Listen();
			if (!SettlementMap.Loaded || Time.unscaledTime < _next) return;
			_next = Time.unscaledTime + Every;
			Parties();
			Companies();
		}

		// ---- wounds and deaths ----

		private static void Listen() {
			var events = SettlementMap.Loaded ? UnitySingletonPersistent<EventManager>.Instance : null;
			if (events == _listening) return;
			Unlisten();
			if (events == null) return;
			events.AddListener<VillagerWoundedEvent>(OnWounded);
			events.AddListener<VillagerDiedEvent>(OnDied);
			_listening = events;
		}

		private static void Unlisten() {
			if (_listening == null) return;
			try {
				_listening.RemoveListener<VillagerWoundedEvent>(OnWounded);
				_listening.RemoveListener<VillagerDiedEvent>(OnDied);
			} catch (System.Exception e) {
				Main.Log?.Error("[combat] letting go of the game's events: " + e.Message);
			}
			_listening = null;
		}

		private static void OnWounded(VillagerWoundedEvent e) {
			try {
				if (e?.villager == null || !e.isWounded || !Units.IsSoldier(e.villager)) return;
				Tell(Casualty, Loc.T("combat.notice.wounded", new { name = e.villager.villagerName }), e.villager.transform.position);
			} catch (System.Exception ex) {
				LogOnce.Error("[combat] wounded notice", ex);
			}
		}

		private static void OnDied(VillagerDiedEvent e) {
			try {
				if (e?.villager == null || !Units.IsSoldier(e.villager)) return;
				// Killed in a fight, or of its wounds after; other deaths are the game's own notification.
				string reason = e.deathReason;
				if (reason != GameText.Get("VillagerDeathReason_Combat") && reason != GameText.Get("VillagerDeathReason_Wounds")) return;
				Tell(Casualty, Loc.T("combat.notice.killed", new { name = e.villager.villagerName }), e.villager.transform.position);
			} catch (System.Exception ex) {
				LogOnce.Error("[combat] death notice", ex);
			}
		}

		// ---- raiders fleeing ----

		// A party the game has counted as beaten (RaiderGroup.hasDepleted: most of it dead or
		// fleeing), with raiders still alive on the way out. Not a camp's own raiders, and not a
		// party paid to go.
		private static void Parties() {
			var raiders = FfState.Manager?.combatManager?.raidersRO;
			if (raiders == null) return;
			Dictionary<int, List<Raider>> fleeing = null;
			HashSet<int> beaten = null;
			foreach (var raider in raiders) {
				var party = raider != null ? raider.raiderGroup : null;
				if (party == null || !party.hasDepleted || _fled.Contains(party.groupID)) continue;
				if (party.ransomStavedOff || (party.tracker != null && party.tracker.isRaidCampIncurson)) continue;
				(beaten ??= new HashSet<int>()).Add(party.groupID);
				if (raider.isDead || raider.combatComp == null || !raider.combatComp.isRetreating) continue;
				fleeing ??= new Dictionary<int, List<Raider>>();
				if (!fleeing.TryGetValue(party.groupID, out var list)) fleeing[party.groupID] = list = new List<Raider>();
				list.Add(raider);
			}
			if (beaten == null) return;
			foreach (int id in beaten) {
				_fled.Add(id);
				if (fleeing == null || !fleeing.TryGetValue(id, out var list)) continue;
				string text = list.Count == 1 ? GameText.Get("Blurb_Combat_EnemyRetreating_Raider_Entry")
					: Format(GameText.Get("Blurb_Combat_EnemyRetreating_Raider_Entry_C"), list.Count);
				Vector3 sum = Vector3.zero;
				foreach (var r in list) sum += r.transform.position;
				Tell(Retreat, text, sum / list.Count);
			}
		}

		private static string Format(string text, int count) {
			if (string.IsNullOrEmpty(text)) return null;
			try {
				return string.Format(text, count);
			} catch (System.FormatException) {
				return text;
			}
		}

		// ---- companies engaging ----

		private static void Companies() {
			var villagers = FfState.Manager?.resourceManager?.villagersRO;
			if (villagers == null) return;
			float now = Time.time;
			Dictionary<string, Villager> started = null;
			HashSet<string> fighting = null;
			foreach (var villager in villagers) {
				if (villager == null || !(villager.occupation is VillagerOccupationSoldier soldier)) continue;
				var company = soldier.militaryCompany;
				var combat = villager.combatComp;
				if (company == null || combat == null || !combat.hasValidTarget) continue;
				string id = company.identifier ?? company.name;
				if (id == null || (fighting != null && fighting.Contains(id))) continue;
				(fighting ??= new HashSet<string>()).Add(id);
				if (!_fighting.TryGetValue(id, out float last) || now - last > QuietSeconds || now < last)
					(started ??= new Dictionary<string, Villager>())[id] = villager;
				_fighting[id] = now;
			}
			if (started == null) return;
			foreach (var pair in started) {
				var company = (pair.Value.occupation as VillagerOccupationSoldier)?.militaryCompany;
				if (company == null) continue;
				Tell(Engaged, Loc.T("combat.notice.engaged", new { company = company.name }), pair.Value.transform.position);
			}
		}

		private static void Tell(EventDef def, string text, Vector3 at) {
			var cell = MapGrid.CellOf(at);
			GameEvents.Raise(def, text, null, cell != null ? new EventPlace(cell.Value.x, cell.Value.y) : (EventPlace?)null);
		}

		/// <summary>Another settlement, or none.</summary>
		internal static void Reset() {
			_fled.Clear();
			_fighting.Clear();
			_next = 0f;
		}

		internal static void Dispose() {
			Unlisten();
			Reset();
		}
	}
}
