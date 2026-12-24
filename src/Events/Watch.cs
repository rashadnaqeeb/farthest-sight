using System;
using System.Collections.Generic;
using System.Linq;
using FarthestSight.Events.Core;
using FarthestSight.Game;
using FarthestSight.Map.Scanner;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Events {
	/// <summary>
	/// The news the game raises no event for, looked for once a second: a building that stops working,
	/// whose storage is full, that rats have got into, a healer out of beds, a fire put out, and the
	/// last of the player's marked work done. The building's states are those of the icons the game
	/// shows over it, as the scanner's Needs Attention has them (<see cref="AttentionBackend"/>).
	///
	/// A workshop short of iron stops and starts with every bar: a state is told of once it has lasted,
	/// and again only after it has been gone a good while. Those times are the game's, so they pass
	/// faster at a higher speed and not at all while paused. What stands when a settlement opens is not
	/// news.
	/// </summary>
	internal static class Watch {
		private const float Every = 1;
		// A day is five seconds: two days, twelve days.
		private const float LastsSeconds = 10;
		private const float GoneSeconds = 60;
		private const float OpeningSeconds = 15;
		// A building that burned down is still there for a second after its fire is gone.
		private const float FireSeconds = 3;

		// Why a building does not work, of the scanner's problems. One without workers, over its limit
		// or switched off is the player's own doing.
		private static readonly AttentionBackend.Problem[] Stops =
			AttentionBackend.Problems.Where(p => p.Key == "cannot_work" || p.Key == "tools" || p.Key == "path" || p.Key == "funds").ToArray();
		private static readonly AttentionBackend.Problem Storage = AttentionBackend.Problems.First(p => p.Key == "storage");
		private static readonly AttentionBackend.Problem Rats = AttentionBackend.Problems.First(p => p.Key == "rats");

		private sealed class State {
			public float On;
			public float Off = -1;
			public bool Told;
			public int Seen;
		}

		// By building and kind of news.
		private static readonly Dictionary<(int, EventDef), State> _states = new Dictionary<(int, EventDef), State>();
		// Burning buildings: 0 while they burn, then when the fire went out.
		private static readonly Dictionary<int, float> _fires = new Dictionary<int, float>();
		// What was marked a second ago. Objects, not ids: that one is gone is the news.
		private static List<GameObject> _marked = new List<GameObject>();

		private static float _next;
		private static float _opened = -1;
		private static int _round;

		internal static void Reset() {
			_states.Clear();
			_fires.Clear();
			_marked.Clear();
			_opened = -1;
		}

		internal static void Tick() {
			if (Time.unscaledTime < _next || FfState.Manager?.resourceManager == null) return;
			_next = Time.unscaledTime + Every;
			if (_opened < 0) _opened = Time.time;
			long started = Hitches.Start();
			try {
				Buildings();
				Marks();
			} finally {
				Hitches.End("event", "watch", started);
			}
		}

		// ---- buildings ----

		private static void Buildings() {
			_round++;
			var icons = AttentionBackend.Icons();
			foreach (var building in FfState.Manager.resourceManager.allBuildingsRO) {
				var board = building != null ? building.buildingWidgetBlackboard : null;
				if (board == null) continue;
				Fire(building, board);
				UIBuildingWidgetSettings? shown = icons.TryGetValue(AttentionBackend.Tag(building), out var kind) ? kind : (UIBuildingWidgetSettings?)null;
				// The game notifies of these three itself, and each stops the work too.
				bool lost = board.isOnFire || board.isCondemned || board.isAbandoned;
				Follow(building, News.Stopped, !lost && Stops.Any(p => Has(p, board, shown)), () => Why(board, shown));
				Follow(building, News.Full, !lost && Has(Storage, board, shown), () => Loc.T(Storage.LabelKey));
				Follow(building, News.Rats, Has(Rats, board, shown), () => Loc.T(Rats.LabelKey));
				if (building is HealersHouse healer)
					Follow(building, News.Beds, healer.maxPatientCount > 0 && healer.numPatients >= healer.maxPatientCount, () => Loc.T("events.beds"));
			}
			// Buildings that are gone.
			foreach (var key in _states.Where(pair => pair.Value.Seen != _round).Select(pair => pair.Key).ToList()) _states.Remove(key);
		}

		private static bool Has(AttentionBackend.Problem problem, BuildingWidgetBlackboard board, UIBuildingWidgetSettings? shown) =>
			problem.Has(board) && (problem.Shown == null || shown != null && problem.Shown(shown.Value));

		// "cannot work, Missing Source Item(s): Iron, Coal": the scanner's words, and the reasons the
		// game's icon gives below its first line.
		private static string Why(BuildingWidgetBlackboard board, UIBuildingWidgetSettings? shown) {
			var parts = new List<string>();
			foreach (var stop in Stops) {
				if (!Has(stop, board, shown)) continue;
				parts.Add(Loc.T(stop.LabelKey));
				if (stop.Key != "cannot_work" || string.IsNullOrEmpty(board.cannotWorkReason)) continue;
				var lines = board.cannotWorkReason.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
				parts.AddRange(lines.Length > 1 ? lines.Skip(1) : lines);
			}
			return Spoken.Join(parts);
		}

		private static void Follow(Building building, EventDef def, bool has, Func<string> what) {
			var key = (building.GetInstanceID(), def);
			float now = Time.time;
			if (!_states.TryGetValue(key, out var state)) {
				if (!has) return;
				_states[key] = state = new State { On = now };
			}
			state.Seen = _round;
			if (!has) {
				if (state.Off < 0) state.Off = now;
				if (!state.Told || now - state.Off >= GoneSeconds) _states.Remove(key);
				return;
			}
			state.Off = -1;
			if (state.Told) return;
			if (now - _opened < OpeningSeconds) {
				state.Told = true;
				return;
			}
			if (now - state.On < LastsSeconds) return;
			state.Told = true;
			GameEvents.Raise(def, Spoken.Join(SettlementScan.Name(building), what()), null, News.At(building));
		}

		private static void Fire(Building building, BuildingWidgetBlackboard board) {
			int id = building.GetInstanceID();
			if (board.isOnFire) {
				_fires[id] = 0;
				return;
			}
			if (_fires.Count == 0 || !_fires.TryGetValue(id, out float went)) return;
			if (went <= 0) {
				_fires[id] = Time.time;
				return;
			}
			if (Time.time - went < FireSeconds) return;
			_fires.Remove(id);
			GameEvents.Raise(News.FireOut, Loc.T("events.fire_out", new { name = SettlementScan.Name(building) }), null, News.At(building));
		}

		// ---- marked work ----

		/// <summary>The settlement's build sites, salvage among them.</summary>
		internal static IEnumerable<BuildSite> Sites() {
			var sites = FfState.Manager?.resourceManager?.buildSiteByType;
			if (sites == null) yield break;
			foreach (var list in sites.Values)
				foreach (var site in list)
					if (site != null) yield return site;
		}

		// When nothing marked is left, and the last of it was done rather than unmarked: a thing done
		// is gone, or picked empty.
		private static void Marks() {
			var now = Marked();
			if (now.Count == 0 && _marked.Exists(thing => thing == null || !thing.activeInHierarchy || Picked(thing.GetComponent<Resource>())))
				GameEvents.Raise(News.Marks, Loc.T("events.settings.marks"), null, null);
			_marked = now;
		}

		// All the player has marked to harvest, clear or salvage. The game keeps one list of what is
		// marked, with what a work camp or a build site is clearing for itself, and goods on the ground,
		// which villagers carry off unasked: those are left out.
		private static List<GameObject> Marked() {
			var marked = new List<GameObject>();
			var game = FfState.Manager;
			List<Rect> ground = null;
			foreach (var site in Sites()) {
				if (site.constructionData.constructionType != ConstructionType.SALVAGE) (ground ??= new List<Rect>()).Add(site.rect);
				else if (site.constructionData.sceneObject != null) marked.Add(site.constructionData.sceneObject);
			}
			var works = game.workBucketManager;
			var bucket = works != null ? works.GetWorkBucket(works, WorkBucketIdentifier.MarkedAvailableForHighlight) : null;
			if (bucket == null) return marked;
			float border = game.buildManager.clearResourcesBorderWidth;
			foreach (var thing in bucket.workObjsRO) {
				if (!(thing is Resource resource) || resource == null || resource is DroppedResource || Picked(resource)) continue;
				if (resource.setToBeCleared) {
					if (resource.availableAtWorkCamps && !resource.available) continue;
					var at = resource.transform.position;
					if (ground != null && ground.Exists(rect => at.x >= rect.xMin - border && at.x <= rect.xMax + border && at.z >= rect.yMin - border && at.z <= rect.yMax + border)) continue;
				} else if (!resource.IsSetToBeHarvested()) continue;
				marked.Add(resource.gameObject);
			}
			return marked;
		}

		// A bush keeps its mark once it is picked, for the next season.
		private static bool Picked(Resource resource) =>
			resource is ForageableResource forage && !forage.setToBeCleared
				&& forage.widgetBlackboard is ResourceWidgetBlackboard board && board.resourceCount <= 0;
	}
}
