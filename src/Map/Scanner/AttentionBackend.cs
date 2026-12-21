using System;
using System.Collections.Generic;
using FarthestSight.UI.Controls;

namespace FarthestSight.Map.Scanner {
	/// <summary>
	/// Buildings with a problem: the states the game shows as warning icons over a building, read
	/// from the building's widget blackboard, which the icons themselves follow. The blackboard says
	/// "no water" of a statue too: a table of the game's says which icons each kind of building
	/// shows, and only those are problems.
	///
	/// In "all" a building is one entry naming every problem it has ("Well, unreachable, no
	/// workers"); under each problem it has an entry of its own.
	/// </summary>
	internal sealed class AttentionBackend: IScanBackend {
		public sealed class Problem {
			public string Key;
			public string LabelKey;
			public Func<BuildingWidgetBlackboard, bool> Has;
			/// <summary>Whether the game shows its icon on this kind of building; null when it shows
			/// it on every kind.</summary>
			public Func<UIBuildingWidgetSettings, bool> Shown;
		}

		/// <summary>The problems, in the order they are listed and spoken: the urgent first.</summary>
		public static readonly Problem[] Problems = {
			new Problem { Key = "fire", LabelKey = "scanner.attention.fire", Has = b => b.isOnFire },
			new Problem { Key = "condemned", LabelKey = "scanner.attention.condemned", Has = b => b.isCondemned, Shown = s => s.alertIfCondemned },
			new Problem { Key = "abandoned", LabelKey = "scanner.attention.abandoned", Has = b => b.isAbandoned, Shown = s => s.alertIfAbandoned },
			new Problem { Key = "abandonment", LabelKey = "scanner.attention.abandonment", Has = b => b.isAtRiskOfAbandonment && !b.isAbandoned, Shown = s => s.alertIfAbandoned },
			new Problem { Key = "path", LabelKey = "scanner.attention.path", Has = b => b.hasNoValidPath || b.hasNoValidWorkerPath, Shown = s => s.alertIfNoPath },
			new Problem { Key = "workers", LabelKey = "scanner.attention.workers", Has = b => b.hasNoWorkers, Shown = s => s.alertIfNoWorkers },
			new Problem { Key = "cannot_work", LabelKey = "scanner.attention.cannot_work", Has = b => b.cannotWork },
			new Problem { Key = "fuel", LabelKey = "scanner.attention.fuel", Has = b => b.hasNoHeatingFuel, Shown = s => s.alertIfNoFirewood },
			new Problem { Key = "food", LabelKey = "scanner.attention.food", Has = b => b.hasNoFood, Shown = s => s.alertIfNoFood && !SettingsManager.cstmDisableHunger },
			new Problem { Key = "water", LabelKey = "scanner.attention.water", Has = b => b.hasNoWater, Shown = s => s.alertIfNoWater },
			new Problem { Key = "tools", LabelKey = "scanner.attention.tools", Has = b => b.noTools || b.noHeavyTools },
			new Problem { Key = "storage", LabelKey = "scanner.attention.storage", Has = b => b.hasFullStorage, Shown = s => s.alertIfFullStorage },
			new Problem { Key = "rats", LabelKey = "scanner.attention.rats", Has = b => b.isInfestedWithRats || b.isHeavilyInfestedWithRats },
			new Problem { Key = "funds", LabelKey = "scanner.attention.funds", Has = b => b.hasNoFunds || b.unpaidExpenses, Shown = s => s.alertNoFunds || s.alertIfUnpaidExpenses },
			new Problem { Key = "entertainment", LabelKey = "scanner.attention.entertainment", Has = b => b.hasNoEntertainment, Shown = s => s.alertNoEntertainment },
			new Problem { Key = "limit", LabelKey = "scanner.attention.limit", Has = b => b.productionHalted },
			new Problem { Key = "off", LabelKey = "scanner.attention.off", Has = b => b.productionHasStopped },
		};

		public string Name => "attention";

		public IEnumerable<ScanEntry> Scan() {
			var resources = Game.FfState.Manager?.resourceManager;
			if (resources == null) yield break;
			var labels = new string[Problems.Length];
			for (int i = 0; i < Problems.Length; i++) labels[i] = Loc.T(Problems[i].LabelKey);
			var icons = Icons();
			var has = new List<int>();
			// Most buildings with a problem are alike ("Shelter, no water"): each line is put
			// together once a scan, not once a building.
			var lines = new Dictionary<string, string>();
			foreach (var building in resources.allBuildingsRO) {
				var board = building != null ? building.buildingWidgetBlackboard : null;
				if (board == null) continue;
				has.Clear();
				bool known = icons.TryGetValue(Tag(building), out var shown);
				for (int i = 0; i < Problems.Length; i++)
					if (Problems[i].Has(board) && (Problems[i].Shown == null || known && Problems[i].Shown(shown))) has.Add(i);
				if (has.Count == 0) continue;
				var cell = MapGrid.CellOf(building.transform.position);
				if (cell == null) continue;
				var at = new ScanPos(cell.Value.x, cell.Value.y);
				string name = SettlementScan.Name(building);
				string key = "attention:" + building.GetInstanceID();
				string every = name + "\n" + string.Join(",", has);
				if (!lines.TryGetValue(every, out string all)) {
					var parts = new List<string> { name };
					foreach (int i in has) parts.Add(labels[i]);
					lines[every] = all = Spoken.Join(parts);
				}
				yield return Entry(building, at, ScanTaxonomy.All, all, key, subcategoryOnly: false);
				foreach (int i in has) {
					string one = name + "\n" + i;
					if (!lines.TryGetValue(one, out string line))
						lines[one] = line = Loc.T("scanner.attention.entry", new { name, problem = labels[i] });
					yield return Entry(building, at, Problems[i].Key, line, key, subcategoryOnly: true);
				}
			}
		}

		// The icons of each kind of building, by the tag the game looks them up with
		// (UIBuildingSubWidgetAlerts.Init). Not its own lookup, which an open overlay changes.
		private static Dictionary<string, UIBuildingWidgetSettings> Icons() {
			var icons = new Dictionary<string, UIBuildingWidgetSettings>();
			var assets = Game.FfState.Manager?.assetMapManager;
			var kinds = assets != null && assets.uiAssetMap != null && assets.uiAssetMap.widgetMap != null ? assets.uiAssetMap.widgetMap.buildingWidgets : null;
			if (kinds == null) return icons;
			foreach (var kind in kinds)
				if (!string.IsNullOrEmpty(kind.buildingTag) && !icons.ContainsKey(kind.buildingTag)) icons.Add(kind.buildingTag, kind.simpleWidgetSettings);
			return icons;
		}

		private static string Tag(Building building) {
			var own = building.GetComponent<CETagComponent>();
			return own != null && !string.IsNullOrEmpty(own.widgetTag) ? own.widgetTag : building.tag;
		}

		private ScanEntry Entry(Building building, ScanPos at, string subcategory, string item, string key, bool subcategoryOnly) => new ScanEntry {
			Position = at,
			Backend = this,
			Data = building,
			Category = SettlementScan.Attention,
			Subcategory = subcategory,
			SubcategoryOnly = subcategoryOnly,
			ItemName = item,
			Key = key,
		};

		public bool Validate(ScanEntry entry, ScanPos? cursor) {
			var building = entry.Data as Building;
			return building != null && building.gameObject.activeInHierarchy;
		}

		public string FormatName(ScanEntry entry) => entry.ItemName;
	}
}
