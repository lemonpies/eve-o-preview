using System;
using EveOPreview.Configuration;

namespace EveOPreview.Services.Implementation
{
	// The player's answer to the debug mode reminder
	public enum DebugModeReminderChoice
	{
		// Debug mode off: the logs stop, the folder stays until the card's Delete the logs
		TurnOff,
		// Asked again once both counts have passed again
		Postpone,
		// Never asked again while debug mode stays on; the card still shows the folder's size
		NeverRemind
	}

	// Debug mode stays on until the player turns it off. It does not end by itself: at a start, once both counts below have passed
	// since it was turned on (since the player postponed), EVE-O asks, in the moment of the update notice. The app settings keep the
	// state (DebugModeSince, DebugModeSessions, DebugModeReminderOff; app-wide by design) and nothing else. Every method takes the
	// time from its caller, so a test hands a clock and counts sessions by calling CountSession
	static class DebugModeReminder
	{
		// EVE-O sessions: a player who turned debug mode on for one bug and then hardly starts EVE-O is not asked on their next start a
		// week later, while the logs have barely grown
		internal const int Sessions = 10;

		// Days: a player who starts EVE-O several times a day is not asked within a day or two, while they may still be catching the bug
		internal static readonly TimeSpan Age = TimeSpan.FromDays(7);

		// Turned on: the counts start now, and an earlier "never remind me" no longer holds
		public static void TurnOn(IThumbnailConfiguration configuration, DateTime utcNow)
		{
			configuration.DebugMode = true;
			configuration.DebugModeSince = utcNow;
			configuration.DebugModeSessions = 0;
			configuration.DebugModeReminderOff = false;
		}

		// Turned off: the reminder's state goes with it
		public static void TurnOff(IThumbnailConfiguration configuration)
		{
			configuration.DebugMode = false;
			configuration.DebugModeSince = null;
			configuration.DebugModeSessions = 0;
			configuration.DebugModeReminderOff = false;
		}

		// A start of EVE-O: one more session, when debug mode is on. False (nothing changed) when it is off. A profile turned on in its
		// file, with no start time, starts its counts now
		public static bool CountSession(IThumbnailConfiguration configuration, DateTime utcNow)
		{
			if (!configuration.DebugMode)
			{
				return false;
			}

			if (!configuration.DebugModeSince.HasValue)
			{
				configuration.DebugModeSince = utcNow;
				configuration.DebugModeSessions = 0;
			}

			configuration.DebugModeSessions++;
			return true;
		}

		// Whether to ask now: debug mode on, not answered with "never", and both counts passed
		public static bool IsDue(IThumbnailConfiguration configuration, DateTime utcNow)
		{
			return configuration.DebugMode && !configuration.DebugModeReminderOff && configuration.DebugModeSince.HasValue
				&& (configuration.DebugModeSessions >= DebugModeReminder.Sessions)
				&& ((utcNow - configuration.DebugModeSince.Value) >= DebugModeReminder.Age);
		}

		// Whole days since the counts started, for the question
		public static int Days(IThumbnailConfiguration configuration, DateTime utcNow)
		{
			return configuration.DebugModeSince.HasValue ? Math.Max(0, (int)(utcNow - configuration.DebugModeSince.Value).TotalDays) : 0;
		}

		public static void Answer(IThumbnailConfiguration configuration, DebugModeReminderChoice choice, DateTime utcNow)
		{
			switch (choice)
			{
				case DebugModeReminderChoice.TurnOff:
					DebugModeReminder.TurnOff(configuration);
					break;
				case DebugModeReminderChoice.Postpone:
					// The same two counts again, from now
					configuration.DebugModeSince = utcNow;
					configuration.DebugModeSessions = 0;
					break;
				case DebugModeReminderChoice.NeverRemind:
					configuration.DebugModeReminderOff = true;
					break;
			}
		}
	}
}
