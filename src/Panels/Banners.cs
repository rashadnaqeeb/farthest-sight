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

		/// <summary>The button that opens the choice, with the banner there is now. Focus goes to the
		/// choice.</summary>
		internal static NodeVtable Button(UnityEngine.UI.Button button, string key, System.Func<string> now, UIChangeBanner panel) =>
			ControlNodes.Button(button, () => Spoken.Join(GameText.Get(key), now())).ThenFocusId(() =>
				panel == null ? null : PanelSections.Notice(panel.noValidBuildingsToTransferTo, panel.cycleRight));

		/// <summary>The choice: the game's two arrows and the picture between them are one stepper,
		/// then its Confirm, which says the banner taken, and Exit. When the choice closes, focus goes
		/// back to the button that opened it.</summary>
		internal static void Choice(GraphBuilder b, UIChangeBanner panel, System.Func<string> now, UnityEngine.UI.Button opener) {
			if (!panel.gameObject.activeInHierarchy) return;
			var reader = new ViewReader(b).Skip(panel.cycleLeft, panel.cycleRight);
			b.Stepper(() => GameText.Get("MilitaryMonument_ChangeBannerButton"), () => Of(panel.bannerImg.sprite), panel.cycleLeft, panel.cycleRight);
			System.Func<UnityEngine.Component> back = () => panel.gameObject.activeInHierarchy ? null : opener;
			// The opener says the banner there is now; where the choice stays open, the result does.
			reader.Use(panel.confirmButton, ControlNodes.Button(panel.confirmButton)
				.WithResult(() => panel.gameObject.activeInHierarchy ? now() : null).ThenFocus(back));
			reader.Use(panel.cancelTransferButton, ControlNodes.Button(panel.cancelTransferButton).ThenFocus(back));
			reader.Read(panel.transform);
		}
	}
}
