using System.Collections.Generic;
using FarthestSight.Game;
using UnityEngine;

namespace FarthestSight.UI.Tooltips {
	/// <summary>
	/// The game's tooltips that are not rows of text but a small panel of their own: a crop disease,
	/// what a planting lost and gained, what the coming harvest's estimate is made of, a villager and
	/// their illnesses. Each is written here as the panel lays it out, a paragraph a row, with the
	/// panel's own labels. What the panel hides when it is zero is left out here too.
	/// </summary>
	internal static class SpecialTooltips {
		/// <summary>The provider of one of these kinds on an object, or null.</summary>
		internal static ITooltipDataProvider On(Transform t) {
			foreach (var provider in t.GetComponents<ITooltipDataProvider>())
				if (Reads(provider)) return provider;
			return null;
		}

		internal static bool Reads(ITooltipDataProvider provider) =>
			provider is CropDiseaseTooltipDataProvider || provider is CropRecordTooltipDataProvider
			|| provider is CropYieldDetailsTooltipDataProvider || provider is ResidentDiseaseTooltipDataProvider
			|| provider is VillagerTooltipDataProvider
			// Field maintenance has the component too, empty: its own description is another tooltip.
			|| provider is CropInfoTooltipDataProvider crop && !string.IsNullOrEmpty(crop.displayName);

		/// <summary>What a line that is only this tooltip's icon is called.</summary>
		internal static string Name(ITooltipDataProvider provider) {
			switch (provider) {
				case CropDiseaseTooltipDataProvider disease: return disease.diseaseData?.diseaseName;
				case CropInfoTooltipDataProvider crop: return crop.displayName;
				case CropRecordTooltipDataProvider _: return GameText.Get("CropFieldWindow_PlantingInfo");
				case CropYieldDetailsTooltipDataProvider _: return GameText.Get("CropInfoWindow_Header_YieldFactors");
				case ResidentDiseaseTooltipDataProvider _: return TextUtil.WithoutColon(GameText.Get("VillagerWindow_AilmentsLabel"));
				case VillagerTooltipDataProvider villager:
					villager.PreSendProviderToReceiver();
					return villager.nameString;
				default: return null;
			}
		}

		/// <summary>The tooltip's text, a paragraph a row, or null when it has none now.</summary>
		internal static string Text(ITooltipDataProvider provider) {
			switch (provider) {
				case CropDiseaseTooltipDataProvider disease: return Disease(disease.diseaseData);
				case CropRecordTooltipDataProvider record: return Record(record);
				case CropInfoTooltipDataProvider crop: return Crop(crop);
				case CropYieldDetailsTooltipDataProvider yield: return Yield(yield.yieldEstimates);
				case ResidentDiseaseTooltipDataProvider illnesses: return Illnesses(illnesses);
				case VillagerTooltipDataProvider villager: return Villager(villager, true);
				default: return null;
			}
		}

		private static string Disease(UICropDiseaseData data) {
			if (data == null) return null;
			var rows = new Rows();
			rows.Add(data.diseaseName);
			rows.Add("CropFieldWindow_DiseaseCropsLabel", data.crops);
			rows.Add("CropFieldWindow_InfestationLabel", data.infestation);
			rows.Add("CropFieldWindow_DiseaseCropsLossLabel", data.cropLoss);
			rows.Add("CropFieldWindow_DiseaseSpreadChanceLabel", data.diseaseSpreadValue);
			rows.Add(data.diseaseDescription);
			return rows.Text;
		}

		// What a crop needs and stands, as the panel writes it (CropInfoTooltip): marks out of ten, the
		// days from sowing to rotting, and what a planting takes from the field's fertility.
		private static string Crop(CropInfoTooltipDataProvider crop) {
			crop.PreSendProviderToReceiver();
			var rows = new Rows();
			rows.Add(crop.displayName);
			if (crop.locked) rows.Add(GameText.Get("CropInfoWindow_CropTooltip_LockedByTech"));
			rows.Add("CropInfoWindow_CropYield", Mark(crop.yieldVal));
			rows.Add("CropInfoWindow_Growtime", crop.growTimeInDays.ToString());
			rows.Add("CropInfoWindow_FrostTolerance", Mark(crop.frostVal));
			rows.Add("CropInfoWindow_HeatTolerance", Mark(crop.heatStressVal));
			rows.Add("CropInfoWindow_DroughtTolerance", Mark(crop.droughtVal));
			rows.Add("CropInfoWindow_RockinessResilience", Mark(crop.rockinessVal));
			rows.Add("CropInfoWindow_WeedSuppression", Mark(crop.weedVal));
			rows.Add("CropInfoWindow_ImpactsFertility", Percent(crop.fertilityVal / 100f));
			rows.Add("CropInfoWindow_FertilityDependence", Mark(crop.fertilityDependenceVal));
			rows.Add(crop.description);
			return rows.Text;
		}

		private static string Mark(float share) => Mathf.Clamp(Mathf.RoundToInt(share * 10f), 0, 10) + "/10";

		private static string Record(CropRecordTooltipDataProvider record) {
			var data = record.deathData;
			if (data == null) return null;
			var rows = new Rows();
			rows.Add("CropInfoWindow_SelectedCrop", record.cropDisplayName);
			rows.Amount("CropInfoWindow_Label_Fertility", data.fertility);
			rows.Amount("CropInfoWindow_Label_WeedLevelYieldFactor", data.weeds);
			rows.Amount("CropInfoWindow_Label_RockinessYieldFactor", data.rocks);
			rows.Amount("CropInfoWindow_Label_SoilBonusYieldFactor", data.sandClay);
			rows.Amount("CropInfoWindow_Label_DiseaseYieldFactor", data.disease);
			rows.Amount("CropInfoWindow_PlantingTooltip_Frost", data.frost);
			rows.Amount("CropFieldWindow_HeatStress", data.heatStress);
			rows.Amount("CropInfoWindow_PlantingTooltip_Rotted", data.rotted);
			rows.Amount("ReportWindow_Wildlife", data.eaten);
			rows.Amount("UITemple_Relic_04", data.stHadia);
			// The panel's sums, as it makes them (CropRecordTooltip).
			int[] both = { data.fertility, data.weeds, data.rocks, data.sandClay, data.disease };
			int[] losses = { data.eaten, data.rotted, data.frost, data.heatStress };
			int minus = 0, plus = Mathf.Max(0, data.stHadia);
			foreach (int amount in both) {
				minus += Mathf.Min(0, amount);
				plus += Mathf.Max(0, amount);
			}
			foreach (int amount in losses) minus += Mathf.Min(0, amount);
			rows.Add("CropFieldWindow_StandardYield", record.standardYield.ToString());
			rows.Add("CropInfoWindow_ImpactOnYield", plus.ToString());
			rows.Add("CropInfoWindow_Label_NegativeFactors", minus.ToString());
			rows.Add("CropFieldWindow_TotalYield", (record.standardYield + minus + plus).ToString());
			return rows.Text;
		}

		private static string Yield(UICropYieldEstimates data) {
			if (data == null) return null;
			var rows = new Rows();
			rows.Add("CropInfoWindow_SelectedCrop", data.selectedCropText);
			rows.Share("CropInfoWindow_Label_FertilityYieldFactor", data.fertilityPct, data.fertilityAmt);
			rows.Share("CropInfoWindow_Label_WeedLevelYieldFactor", data.weedsPct, data.weedsAmt);
			rows.Share("CropInfoWindow_PlantingTooltip_Rockiness", data.rockinessPct, data.rockinessAmt);
			rows.Share("CropInfoWindow_Label_SoilBonusYieldFactor", data.soilPct, data.soilAmt);
			if (data.diseaseAmt != 0) rows.Share("CropInfoWindow_Label_DiseaseYieldFactor", data.diseasePct, data.diseaseAmt);
			if (data.stHadiaAmt > 0) rows.Amount("UITemple_Relic_04", data.stHadiaAmt);
			int minus = 0, plus = Mathf.Max(0, data.stHadiaAmt);
			foreach (int amount in new[] { data.fertilityAmt, data.weedsAmt, data.rockinessAmt, data.soilAmt, data.diseaseAmt }) {
				minus += Mathf.Min(0, amount);
				plus += Mathf.Max(0, amount);
			}
			rows.Add("CropInfoWindow_Label_AverageYield", data.maxAmt.ToString());
			rows.Add("CropInfoWindow_ImpactOnYield", plus.ToString());
			rows.Add("CropInfoWindow_Label_NegativeFactors", minus.ToString());
			rows.Add("CropInfoWindow_Header_EstimatedYield", data.totalAmt.ToString());
			return rows.Text;
		}

		// The panel has room for six; the mod reads them all.
		private static string Illnesses(ResidentDiseaseTooltipDataProvider provider) {
			provider.PreSendProviderToReceiver();
			try {
				if (provider.entriesRO == null) return null;
				var rows = new Rows();
				foreach (var entry in provider.entriesRO) {
					rows.Add(entry.name);
					rows.Add("DiseaseTooltip_AilmentType", entry.type);
					rows.Add("DiseaseTooltip_SpreadRate", entry.spreadRate);
					rows.Add(entry.description);
				}
				return rows.Text;
			} finally {
				provider.PreHideToolTip();
			}
		}

		/// <summary>A villager's summary. Its four bars are read as the percentages the game gives
		/// them where it writes them out.</summary>
		internal static string Villager(VillagerTooltipDataProvider provider, bool illnesses) {
			provider.PreSendProviderToReceiver();
			try {
				if (string.IsNullOrEmpty(provider.nameString)) return null;
				var rows = new Rows();
				rows.Add(provider.nameString);
				rows.Add("VillagerWindow_Occupation", provider.occupationString);
				rows.Add("VillagerWindow_StatusLabel", provider.stateString);
				rows.Add("VillagerWindow_AgeLabel", provider.ageString);
				rows.Add("VillagerWindow_EducationLabel", provider.educationString);
				rows.Add("VillagerWindow_HealthLabel", Percent(provider.healthValue));
				rows.Add("VillagerWindow_HappinessLabel", Percent(provider.happinessValue));
				rows.Add("VillagerWindow_WarmthLabel", Percent(provider.exposureValue));
				rows.Add("VillagerWindow_DietLabel", Percent(provider.dietValue));
				if (illnesses) AddAilments(rows, provider);
				return rows.Text;
			} finally {
				provider.PreHideToolTip();
			}
		}

		/// <summary>The line of a villager's summary that says what they are sick with, or null.</summary>
		internal static string Ailments(VillagerTooltipDataProvider provider) {
			provider.PreSendProviderToReceiver();
			try {
				var rows = new Rows();
				if (!string.IsNullOrEmpty(provider.nameString)) AddAilments(rows, provider);
				return rows.Text;
			} finally {
				provider.PreHideToolTip();
			}
		}

		private static void AddAilments(Rows rows, VillagerTooltipDataProvider provider) {
			if (provider.immuneSystem == null || !provider.immuneSystem.IsSick()) return;
			var names = new List<string>();
			foreach (var disease in provider.immuneSystem.presentDiseases) names.Add(GameText.Get(disease.diseaseDef.displayName));
			rows.Add("VillagerWindow_AilmentsLabel", string.Join(", ", names));
		}

		internal static string Percent(float share) => Loc.T("common.value.percent", new { value = Mathf.RoundToInt(share * 100f) });

		// The rows of a panel: a label and its value on one line, "Affected: Turnips, Cabbages".
		private sealed class Rows {
			private readonly List<string> _rows = new List<string>();

			internal string Text => _rows.Count == 0 ? null : string.Join("\n\n", _rows);

			internal void Add(string text) {
				if (!string.IsNullOrWhiteSpace(text)) _rows.Add(text.Trim());
			}

			internal void Add(string term, string value) {
				if (string.IsNullOrWhiteSpace(value)) return;
				string label = GameText.Get(term)?.Trim();
				if (string.IsNullOrEmpty(label)) _rows.Add(value.Trim());
				else _rows.Add((TextUtil.EndsWithColon(label) ? label : label + ":") + " " + value.Trim());
			}

			internal void Amount(string term, int amount) {
				if (amount != 0) Add(term, amount.ToString());
			}

			internal void Share(string term, float share, int amount) => Add(term, Percent(share) + ", " + amount);
		}
	}
}
