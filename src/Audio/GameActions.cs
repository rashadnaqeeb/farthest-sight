using System;
using FarthestSight.Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace FarthestSight.Audio {
	/// <summary>
	/// The game's side of the interface sounds (<see cref="InterfaceSounds"/>), as patches.
	///
	/// What the game does: a sale, a salvage, an upgrade is told where the game carries it out, so
	/// that it sounds the same from every button that leads there and only when it was accepted.
	/// These run in the settlement's own course too (an automatic upgrade), so they count only for
	/// the length of a press of the player's (<see cref="During"/>).
	///
	/// What the game sounds itself: a voice, a selection effect, a building set down stand, and the
	/// mod adds nothing to them. Two of its sounds are too short to hear, the general click and the
	/// build menu closing, and give way to the mod's.
	/// </summary>
	internal static class GameActions {
		private const string HarmonyId = "farthestsight.audio.actions";

		private static HarmonyLib.Harmony _harmony;
		private static int _acting;
		private static bool _selecting;
		private static int _placingMutedUntil = -1;

		/// <summary>Run something the player's key does to the game.</summary>
		internal static void During(Action act) {
			_acting++;
			try {
				act();
			} finally {
				_acting--;
			}
		}

		/// <summary>The next moment's building sound of the game's gives way to one of the mod's that
		/// says more (land flattened).</summary>
		internal static void MutePlacing() => _placingMutedUntil = Time.frameCount + 3;

		private static AudioAssetMap Clips => FfState.Manager?.assetMapManager?.audioAssetMap;

		/// <summary>After a click on a control: some of the game's buttons play a sound straight from
		/// the scene, with no code in between. The windows' buttons on the bottom bar have the general
		/// click, which gives way to the window's sound.</summary>
		internal static void Clicked(Component control) {
			var button = control as Button;
			if (button == null) return;
			for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++) {
				var source = button.onClick.GetPersistentTarget(i) as AudioSource;
				if (source == null || source.clip == null) continue;
				if (source.clip == Clips?.buttonClick01 && button.transform.parent != null && button.transform.parent.name == "Menus") source.Stop();
				else InterfaceSounds.GameSounded();
			}
		}

		internal static void Install() {
			if (_harmony != null) return;
			_harmony = new HarmonyLib.Harmony(HarmonyId);
			Patch(typeof(MiscUtilities), nameof(MiscUtilities.DebugPlay), prefix: nameof(Playing));
			Patch(typeof(AudioManager), "PlayClip", prefix: nameof(Voice));
			Patch(typeof(EffectsAssetMap), "OnObjectSelected", prefix: nameof(SelectStart), finalizer: nameof(SelectEnd));
			Patch(typeof(EffectsAssetMap), "SpawnSfx", prefix: nameof(Effect));

			Patch(typeof(Building), "OnDeleteConfirmed", postfix: nameof(Salvaged));
			Patch(typeof(BuildSiteResource), "OnConfirmDelete", postfix: nameof(Salvaged));
			Patch(typeof(CropInfoWindowDataHandler), "OnConfirmDelete", postfix: nameof(Salvaged));
			Patch(typeof(TransportWagon), nameof(TransportWagon.Salvage), postfix: nameof(Salvaged));
			Patch(typeof(BuildingRuins), nameof(BuildingRuins.Clear), postfix: nameof(Cleared));
			Patch(typeof(BuildingRuins), nameof(BuildingRuins.Rebuild), postfix: nameof(Ordered));
			Patch(typeof(BuildingUpkeepResource), nameof(BuildingUpkeepResource.RepairNow), postfix: nameof(Ordered));
			Patch(typeof(Building), nameof(Building.UpgradeBuilding), prefix: nameof(UpgradeStart), postfix: nameof(UpgradeEnd));

			Patch(typeof(TradingPost), nameof(TradingPost.BuyItems), postfix: nameof(Bought));
			Patch(typeof(TradingPost), nameof(TradingPost.SellItems), prefix: nameof(SellStart), postfix: nameof(SellEnd));
			Patch(typeof(ReligionManager), nameof(ReligionManager.UnlockRelicFromMerchant), postfix: nameof(Traded));
			Patch(typeof(TradingPost), nameof(TradingPost.SetUserDefinedTargetStockAmount), prefix: nameof(StockStart), postfix: nameof(StockEnd));

			Patch(typeof(CompostYard), nameof(CompostYard.ApplyCompostToField), postfix: nameof(Composted));
			Patch(typeof(Cropfield), nameof(Cropfield.IncrementSand), prefix: nameof(SoilStart), postfix: nameof(SoilEnd));
			Patch(typeof(Cropfield), nameof(Cropfield.IncrementClay), prefix: nameof(SoilStart), postfix: nameof(SoilEnd));

			Patch(typeof(UIHarvestableResourceWindow), "MarkResourceForHarvest", postfix: nameof(MarkedHere));
			Patch(typeof(UIHarvestableResourceWindow), "RemoveAsTarget", postfix: nameof(UnmarkedHere));
			Patch(typeof(UIHarvestableResourceWindow), "MarkResourceForClear", postfix: nameof(Cleared));
		}

		// Each on its own: one the game has moved costs one sound.
		private static void Patch(Type type, string method, string prefix = null, string postfix = null, string finalizer = null) {
			try {
				_harmony.Patch(AccessTools.DeclaredMethod(type, method), Mine(prefix), Mine(postfix), finalizer: Mine(finalizer));
			} catch (Exception e) {
				Main.Log?.Error("[sounds] " + type.Name + "." + method + " could not be patched: " + e.Message);
			}
		}

		private static HarmonyMethod Mine(string name) => name != null ? new HarmonyMethod(typeof(GameActions), name) : null;

		internal static void Dispose() {
			_harmony?.UnpatchSelf();
			_harmony = null;
			_acting = 0;
			_selecting = false;
			_placingMutedUntil = -1;
		}

		// ---- the game's own sounds ----

		private static bool Playing(AudioSource audioSource) {
			var clips = Clips;
			var clip = audioSource != null ? audioSource.clip : null;
			if (clips == null || clip == null) return true;
			if (clip == clips.buildingsWindowClose) return false;
			if (clip == clips.buttonClick01 && _acting > 0) return false;
			if (clip == clips.placeBuilding && Time.frameCount <= _placingMutedUntil) return false;
			if (clip == clips.placeBuilding || clip == clips.buildingsWindowOpen || clip == clips.professionIncrementClick) InterfaceSounds.GameSounded();
			return true;
		}

		// The people's and pets' voices, a company's charge and the town centre's confirmation share a
		// source, which the game leaves alone while it still speaks.
		private static void Voice(AudioManager __instance, AudioSource source) {
			var voice = __instance.portraitAudioSource;
			if (voice != null && source == voice && !voice.isPlaying) InterfaceSounds.GameSounded();
		}

		private static void SelectStart() => _selecting = true;

		private static void SelectEnd() => _selecting = false;

		private static void Effect() {
			if (_selecting) InterfaceSounds.GameSounded();
		}

		// ---- what the player's press did ----

		private static void Salvaged() { if (_acting > 0) InterfaceSounds.Salvage(); }

		private static void Cleared() { if (_acting > 0) InterfaceSounds.Clear(); }

		private static void Ordered() { if (_acting > 0) InterfaceSounds.ConstructionOrder(); }

		// The game's own conditions: it says nothing when it does not upgrade.
		private static void UpgradeStart(Building __instance, out bool __state) =>
			__state = __instance.buildingUpgradeInfo != null && !__instance.isOnFire && !__instance.isRelocating && __instance.buildingUpgradeInfo.canUpgradeNow;

		private static void UpgradeEnd(bool __state) { if (__state) Ordered(); }

		private static void Traded() { if (_acting > 0) InterfaceSounds.TradeComplete(); }

		private static void Bought(bool __result) {
			if (__result) Traded();
			else if (_acting > 0) InterfaceSounds.ActionRefused();
		}

		private static uint Held(TradingPost post, Item item) => item != null ? post.traderStorage.GetItemCount(item) : 0u;

		private static void SellStart(TradingPost __instance, Item item, out uint __state) => __state = Held(__instance, item);

		private static void SellEnd(TradingPost __instance, Item item, uint __state) {
			if (Held(__instance, item) < __state) Traded();
			else if (_acting > 0) InterfaceSounds.ActionRefused();
		}

		private static uint Wanted(TradingPost post, Item item) =>
			item != null && post.targetStockCounts.TryGetValue(item.name, out uint count) ? count : 0u;

		private static void StockStart(TradingPost __instance, Item item, out (uint held, uint wanted) __state) =>
			__state = (Held(__instance, item), Wanted(__instance, item));

		private static void StockEnd(TradingPost __instance, Item item, (uint held, uint wanted) __state) {
			if (_acting > 0 && (Held(__instance, item) != __state.held || Wanted(__instance, item) != __state.wanted)) InterfaceSounds.TransferGoods();
		}

		private static void Composted(bool __result) {
			if (_acting <= 0) return;
			if (__result) InterfaceSounds.WorkSoil();
			else InterfaceSounds.ActionRefused();
		}

		private static void SoilStart(Cropfield __instance, out (uint sand, uint clay) __state) =>
			__state = (__instance.fieldStorage.numNeededSand, __instance.fieldStorage.numNeededClay);

		private static void SoilEnd(Cropfield __instance, (uint sand, uint clay) __state) {
			if (_acting <= 0) return;
			if (__instance.fieldStorage.numNeededSand != __state.sand || __instance.fieldStorage.numNeededClay != __state.clay) InterfaceSounds.WorkSoil();
			else InterfaceSounds.ActionRefused();
		}

		// A fruit tree's "harvest" button takes back the order to cut it down.
		private static void MarkedHere(UIHarvestableResourceWindow __instance) {
			if (_acting <= 0) return;
			if (__instance.isFruitTree) InterfaceSounds.RemoveMarks();
			else InterfaceSounds.MarkHarvest();
		}

		private static void UnmarkedHere() { if (_acting > 0) InterfaceSounds.RemoveMarks(); }
	}
}
