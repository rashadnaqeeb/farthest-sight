namespace FarthestSight.Screens.Settlement {
	/// <summary>The game's own windows in a settlement that are not the map: its message box, its menu, its event windows.</summary>
	public static class SettlementRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new ModalScreen());
			ScreenManager.Register(new TutorialScreen());
			ScreenManager.Register(new GameOverScreen());
			ScreenManager.Register(new VictoryScreen());
			ScreenManager.Register(new BuildMenuScreen());
			ScreenManager.Register(new PauseMenuScreen());
			ScreenManager.Register(new PauseKeyRebindScreen());
			ScreenManager.Register(new PauseKeyClashScreen());
			// The event windows. The ones that ask (immigrants, ransom) have no OK for Escape.
			ScreenManager.Register(new EventWindowScreen<UIImmigrationEvent>("immigration", m => m.immigrationEventWindow, w => w.title));
			ScreenManager.Register(new EventWindowScreen<UITriggeredImmigrationEvent>("arrivals", m => m.triggeredImmigrationEventWindow, w => w.title, w => w.okButton));
			// The ransom window opened again from its icon says "You must pay" until its first update.
			ScreenManager.Register(new EventWindowScreen<UIRansomEvent>("ransom", m => m.ransomEventWindow, w => w.title, settle: 1));
			ScreenManager.Register(new EventWindowScreen<UIExcavationEvent>("excavation", m => m.excavationEventWindow, w => w.title, w => w.okButton,
				(reader, b, w) => Loot.Relic(reader, b, w.transform, w.findTempleButton)));
			ScreenManager.Register(new EventWindowScreen<UIEnemyDefeatedEvent>("defeated", m => m.enemyDefeatedEventWindow, w => w.title, w => w.okButton,
				(reader, b, w) => Loot.Read(reader, b, w.transform, w.findButton, r => r.locationOfLastRemovedRaidCamp)));
			ScreenManager.Register(new EventWindowScreen<UISalvageSuccessEvent>("salvage", m => m.salvageSuccessEventWindow, w => w.title, w => w.okButton,
				(reader, b, w) => Loot.Read(reader, b, w.transform, w.findButton, r => r.locationOfLastRemovedSalvageSite)));
			ScreenManager.Register(new EventWindowScreen<UIRaiderPreparationWarningWindow>("raidwarning", m => m.raiderPreparationWarningWindow, w => w.title, w => w.okButton));
		}
	}
}
