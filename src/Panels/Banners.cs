using FarthestSight.Game;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Panels {
	/// <summary>
	/// The banners of military companies and of the military monument. The game draws them, with no
	/// names: each is a pattern of two colors, described here ("blue with two white chevrons").
	/// </summary>
	internal static class Banners {
		/// <summary>The banner drawn by this picture, or null for one the mod does not know.</summary>
		internal static string Of(Sprite picture) {
			if (picture == null) return null;
			foreach (var company in GlobalAssets.militaryCompanySetupData.militaryCompanyData)
				if (company.bannerSprite == picture) return Of(company.identifier);
			return null;
		}

		/// <summary>The banner by the game's id for it, "MilitaryCompany_07".</summary>
		internal static string Of(string id) {
			if (string.IsNullOrEmpty(id)) return null;
			return Localization.LocTables.GetOrDefault("panels", "panels.banner." + id.Substring(id.LastIndexOf('_') + 1), null);
		}

		/// <summary>The button that opens the choice, with the banner there is now.</summary>
		internal static NodeVtable Button(UnityEngine.UI.Button button, string key, System.Func<string> now) =>
			ControlNodes.Button(button, () => Spoken.Join(GameText.Get(key), now()));

		/// <summary>The choice: the game's two arrows and the picture between them are one stepper,
		/// then its Confirm, which says the banner taken, and Exit.</summary>
		internal static void Choice(GraphBuilder b, UIChangeBanner panel, System.Func<string> now) {
			if (!panel.gameObject.activeInHierarchy) return;
			var reader = new ViewReader(b).Skip(panel.cycleLeft, panel.cycleRight);
			b.Stepper(() => GameText.Get("MilitaryMonument_ChangeBannerButton"), () => Of(panel.bannerImg.sprite), panel.cycleLeft, panel.cycleRight);
			reader.Use(panel.confirmButton, ControlNodes.Button(panel.confirmButton).WithResult(now));
			reader.Read(panel.transform);
		}
	}
}
