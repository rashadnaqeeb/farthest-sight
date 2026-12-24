using System;
using System.Collections.Generic;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Map.Scanner {
	/// <summary>
	/// Buildings and crop fields with a problem: the states the game shows as warning icons over a building, read
	/// from the building's widget blackboard, which the icons themselves follow. The blackboard says
	/// "no water" of a statue too: a table of the game's says which icons each kind of building
	/// shows, and only those are problems.
	///
	/// In "all" a building is one entry naming every problem it has ("Well, unreachable, no
	/// workers"); under each problem, whose name was just said, it is its name
	/// alone.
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

		/// <summary>A crop field's: the game's icons over it, named by its notifications.</summary>
		public sealed class FieldProblem {
			public string Key;
			public Func<string> Label;
			public Func<CropFieldWidgetBlackboard, bool> Has;
		}

		public static readonly FieldProblem[] FieldProblems = {
			new FieldProblem { Key = "disease", Label = Title("Blurb_CropsDeath_Disease_Title"), Has = b => b.hasLostCropsToDisease },
			new FieldProblem { Key = "wildlife", Label = Title("Blurb_CropsDeath_Wildlife_Title"), Has = b => b.hasLostCropsToWildlife },
			new FieldProblem { Key = "rot", Label = Title("Blurb_CropsDeath_Rot_Title"), Has = b => b.hasLostCropsToRot },
			new FieldProblem { Key = "frost", Label = Title("Blurb_CropsDeath_Frost_Title"), Has = b => b.hasLostCropsToFrost },
			new FieldProblem { Key = "heat", Label = Title("Blurb_CropsDeath_HeatStress_Title"), Has = b => b.hasLostCropsToHeatStress },
			new FieldProblem { Key = "drought", Label = Title("Blurb_CropsDeath_Drought_Title"), Has = b => b.hasLostCropsToDrought },
			new FieldProblem { Key = "fertility", Label = () => Loc.T("scanner.attention.fertility"), Has = b => b.hasLowFertility },
			new FieldProblem { Key = "rotation", Label = Title("BlurbType_CropField_MissingRotation"), Has = b => b.hasEmptyCropSeason },
		};

		// "Crops Lost to Rot!", without the call.
		private static Func<string> Title(string key) => () => Game.GameText.Get(key)?.Trim('!', '！', '¡', ' ', '\u00a0', '\u202f');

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
				foreach (int i in has) yield return Entry(building, at, Problems[i].Key, name, key, subcategoryOnly: true);
			}
			foreach (var entry in Fields()) yield return entry;
		}

		private IEnumerable<ScanEntry> Fields() {
			var resources = Game.FfState.Manager?.resourceManager;
			if (resources == null || resources.cropFieldsRO == null) yield break;
			string name = Game.GameText.Get("BuildersData_DisplayName_CropField");
			var labels = new string[FieldProblems.Length];
			for (int i = 0; i < labels.Length; i++) labels[i] = FieldProblems[i].Label();
			foreach (var field in resources.cropFieldsRO) {
				var board = field != null ? field.widgetBlackboard : null;
				var cell = board != null ? MapGrid.CellOf(field.transform.position) : null;
				if (cell == null) continue;
				var at = new ScanPos(cell.Value.x, cell.Value.y);
				string key = "attention:" + field.GetInstanceID();
				var parts = new List<string> { name };
				for (int i = 0; i < labels.Length; i++) {
					if (!FieldProblems[i].Has(board)) continue;
					parts.Add(labels[i]);
					yield return Entry(field, at, FieldProblems[i].Key, name, key, subcategoryOnly: true);
				}
				if (parts.Count > 1) yield return Entry(field, at, ScanTaxonomy.All, Spoken.Join(parts), key, subcategoryOnly: false);
			}
		}

		// The icons of each kind of building, by the tag the game looks them up with
		// (UIBuildingSubWidgetAlerts.Init). Not its own lookup, which an open overlay changes.
		internal static Dictionary<string, UIBuildingWidgetSettings> Icons() {
			var icons = new Dictionary<string, UIBuildingWidgetSettings>();
			var assets = Game.FfState.Manager?.assetMapManager;
			var kinds = assets != null && assets.uiAssetMap != null && assets.uiAssetMap.widgetMap != null ? assets.uiAssetMap.widgetMap.buildingWidgets : null;
			if (kinds == null) return icons;
			foreach (var kind in kinds)
				if (!string.IsNullOrEmpty(kind.buildingTag) && !icons.ContainsKey(kind.buildingTag)) icons.Add(kind.buildingTag, kind.simpleWidgetSettings);
			return icons;
		}

		internal static string Tag(Building building) {
			var own = building.GetComponent<CETagComponent>();
			return own != null && !string.IsNullOrEmpty(own.widgetTag) ? own.widgetTag : building.tag;
		}

		private ScanEntry Entry(Component thing, ScanPos at, string subcategory, string item, string key, bool subcategoryOnly) => new ScanEntry {
			Position = at,
			Backend = this,
			Data = thing,
			Category = SettlementScan.Attention,
			Subcategory = subcategory,
			SubcategoryOnly = subcategoryOnly,
			ItemName = item,
			Key = key,
		};

		public bool Validate(ScanEntry entry, ScanPos? cursor) {
			var thing = entry.Data as Component;
			return thing != null && thing.gameObject.activeInHierarchy;
		}

		public string FormatName(ScanEntry entry) => entry.ItemName;
	}
}
