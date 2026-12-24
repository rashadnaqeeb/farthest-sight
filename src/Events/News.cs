using System;
using System.Collections.Generic;
using FarthestSight.Events.Core;
using FarthestSight.Game;
using FarthestSight.Map;
using FarthestSight.Map.Scanner;
using FarthestSight.Settings;
using FarthestSight.UI.Controls;
using HarmonyLib;
using UnityEngine;

namespace FarthestSight.Events {
	/// <summary>
	/// What happens in a settlement that the game does not notify of, picked by the owner: it shows
	/// these only as a change on the map, an icon over a building, or a figure in a report. Each has
	/// a switch in the mod's settings, on by default.
	///
	/// This is what comes as an event: a building built or upgraded, a harvest in, a point explored
	/// (patches, since the game's own events do not say which building or field, or are missing), and
	/// goods stolen or spoiled, a trader gone, a pasture bare, a villager wounded (the game's event
	/// bus). What has to be watched for is <see cref="Watch"/>. Both are undone in <see cref="Dispose"/>.
	/// </summary>
	internal static class News {
		private const string HarmonyId = "farthestsight.events.news";

		internal static readonly EventDef Built = Def("built");
		internal static readonly EventDef Upgraded = Def("upgraded");
		internal static readonly EventDef Stopped = Def("stopped");
		internal static readonly EventDef Full = Def("storage_full");
		internal static readonly EventDef FireOut = Def("fire_out");
		internal static readonly EventDef Stolen = Def("stolen");
		internal static readonly EventDef Spoiled = Def("spoiled");
		internal static readonly EventDef Rats = Def("rats");
		internal static readonly EventDef TraderLeft = Def("trader_left");
		internal static readonly EventDef Harvest = Def("harvest");
		// A bare pasture grows back a little and is eaten bare again.
		internal static readonly EventDef Pasture = Def("pasture", repeatSeconds: 300);
		internal static readonly EventDef Explored = Def("explored");
		internal static readonly EventDef Marks = Def("marks");
		internal static readonly EventDef Beds = Def("beds");
		internal static readonly EventDef Wounded = Def("wounded");

		private static readonly EventDef[] All = {
			Built, Upgraded, Stopped, Full, FireOut, Stolen, Spoiled, Rats, TraderLeft, Harvest, Pasture, Explored, Marks, Beds, Wounded,
		};

		private static readonly Dictionary<EventDef, BoolSetting> _switches = new Dictionary<EventDef, BoolSetting>();

		private static HarmonyLib.Harmony _harmony;
		private static EventManager _listening;

		private static readonly Gathered _stolen = new Gathered(Stolen, "ReportWindow_Stolen", 5);
		private static readonly Gathered _spoiled = new Gathered(Spoiled, "ReportWindow_Spoiled", 3);

		// Walls are built a piece at a time: by the game's tag for the kind, what has been finished.
		private static readonly Dictionary<string, Pieces> _walls = new Dictionary<string, Pieces>();

		private sealed class Pieces {
			public string Name;
			public int Count;
			public float Last;
			public EventPlace? Place;
		}

		private static EventDef Def(string key, double repeatSeconds = 0) =>
			new EventDef(key, "mod", "events.settings." + key, repeatSeconds: repeatSeconds);

		internal static void RegisterSettings(CategorySetting category) {
			foreach (var def in All) {
				var setting = new BoolSetting(def.Key, def.LabelKey, def.DefaultOn, def.LabelKey);
				_switches[def] = setting;
				category.Add(setting);
			}
		}

		internal static bool Enabled(EventDef def) => !_switches.TryGetValue(def, out var setting) || setting.Value;

		internal static void Install() {
			if (_harmony != null) return;
			_harmony = new HarmonyLib.Harmony(HarmonyId);
			try {
				Patch(typeof(Building), nameof(Building.ConstructionComplete), postfix: nameof(BuildingDone));
				Patch(typeof(Graveyard), nameof(Graveyard.OnBuildSiteFinished), postfix: nameof(GraveyardDone));
				Patch(typeof(SplineRoadContainer), nameof(SplineRoadContainer.CompleteRoad), prefix: nameof(RoadDone));
				Patch(typeof(BridgeContainer), nameof(BridgeContainer.CompleteBridgeConstruction), postfix: nameof(BridgeDone));
				Patch(typeof(CropfieldPlantingScheduledItem), nameof(CropfieldPlantingScheduledItem.End), prefix: nameof(HarvestDone));
				Patch(typeof(ExploreFlagResource), nameof(ExploreFlagResource.OnEmptyCallback), postfix: nameof(FlagDone));
			} catch (Exception e) {
				Main.Log?.Error("[events] news patches failed: " + e);
				Unpatch();
			}
		}

		private static void Patch(Type type, string method, string prefix = null, string postfix = null) =>
			_harmony.Patch(AccessTools.DeclaredMethod(type, method),
				prefix != null ? new HarmonyMethod(typeof(News), prefix) : null,
				postfix != null ? new HarmonyMethod(typeof(News), postfix) : null);

		private static void Unpatch() {
			if (_harmony == null) return;
			try {
				_harmony.UnpatchSelf();
			} catch (Exception e) {
				Main.Log?.Error("[events] news unpatch failed: " + e);
			}
			_harmony = null;
		}

		/// <summary>Every frame, of a settlement or not.</summary>
		internal static void Tick(bool settlement) {
			Listen(settlement);
			if (!settlement) return;
			_stolen.Tick();
			_spoiled.Tick();
			Walls();
			Watch.Tick();
		}

		/// <summary>Another settlement, or none.</summary>
		internal static void Reset() {
			_stolen.Clear();
			_spoiled.Clear();
			_walls.Clear();
			Watch.Reset();
		}

		internal static void Dispose() {
			Unpatch();
			Listen(false);
			Reset();
			_switches.Clear();
		}

		/// <summary>The cell of a thing on the map.</summary>
		internal static EventPlace? At(Component thing) {
			var cell = thing != null ? MapGrid.CellOf(thing.transform.position) : null;
			return cell != null ? new EventPlace(cell.Value.x, cell.Value.y) : (EventPlace?)null;
		}

		// Everything here runs inside the game's own calls: a failure is logged, never thrown into them.
		private static void Guard(string what, Action act) {
			long started = Hitches.Start();
			try {
				act();
			} catch (Exception e) {
				LogOnce.Error("[events] " + what, e);
			} finally {
				Hitches.End("event", what, started);
			}
		}

		// ---- building ----

		// Buildings the game finishes: put up, rebuilt, upgraded or set down elsewhere, not loaded.
		private static void BuildingDone(Building __instance, ConstructionType type) => Guard("built", () => {
			// Pieces of a road or a bridge, which is told of whole.
			if (__instance is SplineRoadBuildPoint || __instance is BridgeBuildPoint || __instance is SplineRoadBuilding || __instance is BridgeBuilding) return;
			bool upgrade = type == ConstructionType.UPGRADE || type == ConstructionType.AUTO_UPGRADE;
			if (!upgrade && type != ConstructionType.CONSTRUCT && type != ConstructionType.REBUILD && type != ConstructionType.RELOCATE) return;
			// The town's new tier is on the banner (Raids).
			if (upgrade && __instance is TownCenter) return;
			string name = SettlementScan.Name(__instance);
			if (string.IsNullOrEmpty(name)) return;
			if (__instance is Wall && !upgrade) {
				if (!_walls.TryGetValue(__instance.tag, out var pieces)) _walls[__instance.tag] = pieces = new Pieces { Place = At(__instance) };
				pieces.Name = name;
				pieces.Count++;
				pieces.Last = Time.time;
				return;
			}
			Done(upgrade, name, At(__instance));
		});

		private static void Done(bool upgrade, string name, EventPlace? place) =>
			GameEvents.Raise(upgrade ? Upgraded : Built, Loc.T(upgrade ? "events.upgraded" : "events.built", new { name }), null, place);

		// A wall is told of once: when none of its kind is left to build, or no piece has been
		// finished for a while.
		private const float WallSeconds = 60;

		private static void Walls() {
			if (_walls.Count == 0) return;
			List<string> done = null;
			foreach (var wall in _walls) {
				float since = Time.time - wall.Value.Last;
				if (since < 1 || since < WallSeconds && LeftToBuild(wall.Key)) continue;
				(done ??= new List<string>()).Add(wall.Key);
			}
			if (done == null) return;
			foreach (string tag in done) {
				var wall = _walls[tag];
				_walls.Remove(tag);
				string name = wall.Count > 1 ? Loc.T("events.repeated", new { text = wall.Name, count = wall.Count }) : wall.Name;
				Done(false, name, wall.Place);
			}
		}

		private static bool LeftToBuild(string tag) {
			foreach (var site in Watch.Sites()) {
				var prefab = site.constructionData.prefabToConstruct;
				if (prefab != null && prefab.CompareTag(tag)) return true;
			}
			return false;
		}

		private static void GraveyardDone(Graveyard __instance) => Guard("graveyard built", () =>
			Done(false, GameText.Get("BuildersData_DisplayName_Graveyard"), At(__instance)));

		// Before the call: it ends the upgrade it is asked about. The game completes roads again as a save loads.
		private static void RoadDone(SplineRoadContainer __instance, string debugID) => Guard("road built", () => {
			if (debugID != nameof(SplineRoadContainer.BuildPointConstructionComplete)) return;
			Done(__instance.IsUpgrading(), CellReadout.RoadName(__instance), At(__instance));
		});

		private static void BridgeDone(BridgeContainer __instance) => Guard("bridge built", () => {
			var bridge = __instance.bridgeBuilding;
			if (bridge != null && !GameEvents.Quiet) Done(false, SettlementScan.Name(bridge), At(bridge));
		});

		// ---- fields and flags ----

		// Before the call, which goes on to the next planting. A cover crop yields nothing, and a lost
		// crop is the game's own notification.
		private static void HarvestDone(CropfieldPlantingScheduledItem __instance) => Guard("harvest", () => {
			var field = __instance.cropField;
			if (field == null || field.reportsRO == null || field.reportsRO.Count == 0) return;
			int count = field.reportsRO[0].numHarvested;
			if (count <= 0) return;
			// The crop as the game finds it for its own event.
			var record = ObjectDataStore.GetDataRecord<VegetableFieldsRecord>(__instance.recordName);
			foreach (var pair in ObjectDataStore.GetDataRecord<ResourcesRecord>(record.resourceName).itemsToQtyDict) {
				string goods = Costs.Amount(count, pair.Key.descriptionSingularLocTag, pair.Key.descriptionLocTag);
				GameEvents.Raise(Harvest, Loc.T("events.harvest", new { goods }), null, At(field));
				return;
			}
		});

		private static void FlagDone(ExploreFlagResource __instance) => Guard("explored", () =>
			GameEvents.Raise(Explored, Loc.T("events.settings.explored"), null, At(__instance)));

		// ---- the game's events ----

		private static void Listen(bool settlement) {
			var events = settlement ? UnitySingletonPersistent<EventManager>.Instance : null;
			if (events == _listening) return;
			if (_listening != null) {
				_listening.RemoveListener<ItemStolenEvent>(OnStolen);
				_listening.RemoveListener<ItemSpoiledEvent>(OnSpoiled);
				_listening.RemoveListener<TradeWagonLeftEvent>(OnTraderLeft);
				_listening.RemoveListener<GrazingAreaDepletedEvent>(OnPasture);
				_listening.RemoveListener<VillagerWoundedEvent>(OnWounded);
			}
			_listening = events;
			if (events == null) return;
			events.AddListener<ItemStolenEvent>(OnStolen);
			events.AddListener<ItemSpoiledEvent>(OnSpoiled);
			events.AddListener<TradeWagonLeftEvent>(OnTraderLeft);
			events.AddListener<GrazingAreaDepletedEvent>(OnPasture);
			events.AddListener<VillagerWoundedEvent>(OnWounded);
		}

		private static void OnStolen(ItemStolenEvent e) => Guard("stolen", () =>
			_stolen.Add(e.itemStolen, (int)e.itemStolen.numberOfItems, At(e.objStolenFrom as Component)));

		private static void OnSpoiled(ItemSpoiledEvent e) => Guard("spoiled", () => _spoiled.Add(e.item, (int)e.numSpoiled, null));

		private static void OnTraderLeft(TradeWagonLeftEvent e) => Guard("trader left", () =>
			GameEvents.Raise(TraderLeft, Loc.T("events.trader_left", new { name = e.tradeWagon.merchantName }), null, At(e.tradeWagon)));

		// Only while the herd is out: nothing grows in winter. The game has this notification's text
		// and never shows it.
		private static void OnPasture(GrazingAreaDepletedEvent e) => Guard("pasture", () => {
			var home = e.herd?.homeBuilding;
			if (home == null || !e.herd.isWithinGrazingSeason) return;
			GameEvents.Raise(Pasture, Spoken.Join(SettlementScan.Name(home), GameText.Get("Blurb_GrazingAreaDepleted_Title")),
				GameText.Get("Blurb_GrazingAreaDepleted_Desc01"), At(home));
		});

		// The player's soldiers are told of with the rest of a fight (CombatNotices).
		private static void OnWounded(VillagerWoundedEvent e) => Guard("wounded", () => {
			if (e.villager == null || !e.isWounded || Combat.Units.IsSoldier(e.villager)) return;
			GameEvents.Raise(Wounded, Loc.T("combat.notice.wounded", new { name = e.villager.villagerName }), null, At(e.villager));
		});

		/// <summary>Goods lost a few at a time, told of together once no more have gone for a moment:
		/// "Stolen: 5 Logs, 3 Bread", under the annual report's heading for them.</summary>
		private sealed class Gathered {
			private readonly EventDef _def;
			private readonly string _heading;
			private readonly float _wait;
			private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();
			private readonly Dictionary<string, string> _singular = new Dictionary<string, string>();
			private float _last;
			private EventPlace? _place;

			public Gathered(EventDef def, string heading, float wait) {
				_def = def;
				_heading = heading;
				_wait = wait;
			}

			public void Add(Item item, int count, EventPlace? place) {
				if (item == null || count <= 0) return;
				_counts.TryGetValue(item.descriptionLocTag, out int before);
				_counts[item.descriptionLocTag] = before + count;
				_singular[item.descriptionLocTag] = item.descriptionSingularLocTag;
				_place ??= place;
				_last = Time.unscaledTime;
			}

			public void Tick() {
				if (_counts.Count == 0 || Time.unscaledTime - _last < _wait) return;
				var goods = new List<string>();
				foreach (var pair in _counts) goods.Add(Costs.Amount(pair.Value, _singular[pair.Key], pair.Key));
				GameEvents.Raise(_def, GameText.Get(_heading) + " " + Spoken.Join(goods), null, _place);
				Clear();
			}

			public void Clear() {
				_counts.Clear();
				_singular.Clear();
				_place = null;
			}
		}
	}
}
