using FarthestSight.Events.Core;
using FarthestSight.Game;
using FarthestSight.Settings;

namespace FarthestSight.Events {
	/// <summary>
	/// The mod's own announcements of the date and the weather: a new month ("May") and a new season ("Summer"),
	/// in the game's words. The game only changes the date on its top bar, with no notification.
	/// A season's early, mid and late parts are left to T (the owner's choice), and the year to the
	/// game's own notification, which comes the day before spring.
	///
	/// A blizzard or heat wave: the game warns of it days before, and then only shows an icon while
	/// it lasts. Its beginning is the icon's text, its end the game's title for it, which the game
	/// has and never shows. A drought is announced by the game when it begins; its end is silent
	/// here too, for want of a text. These follow the game's switch for the warnings.
	///
	/// The date is read every frame and compared with the last one, so there is nothing to unhook.
	/// Each announcement has a switch in the mod's settings.
	/// </summary>
	internal static class Calendar {
		private static readonly EventDef Month = new EventDef("month", "mod", "events.settings.months");
		private static readonly EventDef Season = new EventDef("season", "mod", "events.settings.seasons");

		private static readonly EventDef Extreme = new EventDef("weather", "mod", "events.notification");

		private static BoolSetting _months;
		private static BoolSetting _seasons;

		// The last date seen in this settlement; 0 and None before the first.
		private static int _month;
		private static TimeManager.Season _season;

		// The name of the extreme weather under way ("Blizzard"), or null.
		private static string _extreme;

		internal static void RegisterSettings() {
			var category = new CategorySetting("events", "events.notification", localizationKey: "events.notification");
			category.Add(_months = new BoolSetting("month", Month.LabelKey, Month.DefaultOn, Month.LabelKey));
			category.Add(_seasons = new BoolSetting("season", Season.LabelKey, Season.DefaultOn, Season.LabelKey));
			ModSettings.Root.Add(category);
		}

		/// <summary>An event's switch. The game's own events have none here: the game decides.</summary>
		internal static bool Enabled(EventDef def) {
			var setting = def == Month ? _months : def == Season ? _seasons : null;
			return setting == null || setting.Value;
		}

		/// <summary>Every frame of a settlement. While it is <paramref name="quiet"/> (just loaded)
		/// the date is only taken.</summary>
		internal static void Tick(bool quiet) {
			var time = FfState.Manager?.timeManager;
			if (time == null) return;
			int month = time.currentDate.month;
			var season = time.GetSeason(out _, out _);
			bool newMonth = _month != 0 && month != _month;
			bool newSeason = _season != TimeManager.Season.None && season != _season;
			_month = month;
			_season = season;
			string before = _extreme;
			_extreme = Weather();
			if (quiet) return;
			if (before != _extreme && UnitySingletonPersistent<SettingsManager>.Instance.GetBlurbSetting(BlurbType.ExtremeWeatherWarning))
				GameEvents.Raise(Extreme, _extreme != null ? GameText.Get("TopBar_" + _extreme + "_Icon_Tooltip")
					: GameText.Get("Blurb_Weather_Ending_" + before + "_Title"), null, null);
			if (newMonth) GameEvents.Raise(Month, GameText.Get("Month_" + month.ToString("00")), null, null);
			if (newSeason) GameEvents.Raise(Season, time.GetSeasonString(season), null, null);
		}

		private static string Weather() {
			var weather = FfState.Manager.weather;
			return weather != null && weather.isExtremeWeatherActive ? weather.currentExtremeWeather.settings.eventName : null;
		}

		/// <summary>Another settlement, or none: its date is not news.</summary>
		internal static void Reset() {
			_month = 0;
			_season = TimeManager.Season.None;
			_extreme = null;
		}

		internal static void Dispose() {
			Reset();
			_months = null;
			_seasons = null;
		}
	}
}
