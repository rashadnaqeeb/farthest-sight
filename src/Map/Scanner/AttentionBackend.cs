using System;
using System.Collections.Generic;
using FarthestSight.UI.Controls;

namespace FarthestSight.Map.Scanner {
	/// <summary>
	/// Buildings with a problem: the states the game shows as warning icons over a building, read
	/// from the building's widget blackboard, which the icons themselves follow.
	///
	/// In "all" a building is one entry naming every problem it has ("Well, unreachable, no
	/// workers"); under each problem it has an entry of its own.
	/// </summary>
	internal sealed class AttentionBackend: IScanBackend {
		public sealed class Problem {
			public string Key;
			public string LabelKey;
			public Func<BuildingWidgetBlackboard, bool> Has;
		}

		/// <summary>The problems, in the order they are listed and spoken: the urgent first.</summary>
		public static readonly Problem[] Problems = {
			new Problem { Key = "fire", LabelKey = "scanner.attention.fire", Has = b => b.isOnFire },
			new Problem { Key = "condemned", LabelKey = "scanner.attention.condemned", Has = b => b.isCondemned },
			new Problem { Key = "abandoned", LabelKey = "scanner.attention.abandoned", Has = b => b.isAbandoned },
			new Problem { Key = "abandonment", LabelKey = "scanner.attention.abandonment", Has = b => b.isAtRiskOfAbandonment && !b.isAbandoned },
			new Problem { Key = "path", LabelKey = "scanner.attention.path", Has = b => b.hasNoValidPath || b.hasNoValidWorkerPath },
			new Problem { Key = "workers", LabelKey = "scanner.attention.workers", Has = b => b.hasNoWorkers },
			new Problem { Key = "cannot_work", LabelKey = "scanner.attention.cannot_work", Has = b => b.cannotWork },
			new Problem { Key = "fuel", LabelKey = "scanner.attention.fuel", Has = b => b.hasNoHeatingFuel },
			new Problem { Key = "food", LabelKey = "scanner.attention.food", Has = b => b.hasNoFood },
			new Problem { Key = "water", LabelKey = "scanner.attention.water", Has = b => b.hasNoWater },
			new Problem { Key = "tools", LabelKey = "scanner.attention.tools", Has = b => b.noTools || b.noHeavyTools },
			new Problem { Key = "storage", LabelKey = "scanner.attention.storage", Has = b => b.hasFullStorage },
			new Problem { Key = "rats", LabelKey = "scanner.attention.rats", Has = b => b.isInfestedWithRats || b.isHeavilyInfestedWithRats },
			new Problem { Key = "funds", LabelKey = "scanner.attention.funds", Has = b => b.hasNoFunds || b.unpaidExpenses },
		};

		public string Name => "attention";

		public IEnumerable<ScanEntry> Scan() {
			var resources = Game.FfState.Manager?.resourceManager;
			if (resources == null) yield break;
			var labels = new string[Problems.Length];
			for (int i = 0; i < Problems.Length; i++) labels[i] = Loc.T(Problems[i].LabelKey);
			var has = new List<int>();
			// Most buildings with a problem are alike ("Shelter, no water"): each line is put
			// together once a scan, not once a building.
			var lines = new Dictionary<string, string>();
			foreach (var building in resources.allBuildingsRO) {
				var board = building != null ? building.buildingWidgetBlackboard : null;
				if (board == null) continue;
				has.Clear();
				for (int i = 0; i < Problems.Length; i++)
					if (Problems[i].Has(board)) has.Add(i);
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
