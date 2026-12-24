using System;

namespace EveOPreview.Services.Implementation
{
	// What a client in one language other than English writes in its logs: one set of wordings per kind of line, filled in
	// GameLogLayout.Localized.cs. A kind has several where EVE has several texts for it.
	public sealed class GameLogPhrases
	{
		public GameLogLanguage Language { get; init; }

		// The labels of a Gamelog's header. A Local file's header is English in every language
		public string Listener { get; init; }

		public string SessionStarted { get; init; }

		// Who speaks in Local for EVE, and what the channel is called
		public string LocalSpeaker { get; init; }

		public string LocalName { get; init; }

		// How the source of the player's own warp scramble or disruption starts ("from you to ..."): that line gives no event, whatever the
		// target's label says at its end. Chinese has no space behind its word for "you", so there the verb belongs to it
		public string[] Own { get; init; }

		public GameLogWording[] LocalChannel { get; init; }

		public GameLogWording[] Jump { get; init; }

		public GameLogWording[] ConversationInvite { get; init; }

		public GameLogWording[] Disconnect { get; init; }

		public GameLogWording[] FleetInvite { get; init; }

		public GameLogWording[] Bounty { get; init; }

		public GameLogWording[] Decloak { get; init; }

		public GameLogWording[] Autopilot { get; init; }

		public GameLogWording[] AggressionDenied { get; init; }

		public GameLogWording[] WarpBlockedNotice { get; init; }

		public GameLogWording[] ConduitJump { get; init; }

		public GameLogWording[] OutOfCharges { get; init; }

		public GameLogWording[] ModuleLoading { get; init; }

		public GameLogWording[] HitTaken { get; init; }

		public GameLogWording[] HitDealt { get; init; }

		// The same words both ways in most languages: the direction is the first colour's
		public GameLogWording[] EnergyNeutralized { get; init; }

		public GameLogWording[] EnergyDrained { get; init; }

		public GameLogWording[] WarpScramble { get; init; }

		public GameLogWording[] WarpDisruption { get; init; }

		public GameLogWording[] EcmJammed { get; init; }

		public GameLogWording[] FleetWarpFollow { get; init; }

		// The members' line alone, as in English (GameLogLayout.FleetRegroup)
		public GameLogWording[] FleetRegroup { get; init; }

		public GameLogWording[] WarpBubbleBlocked { get; init; }

		// Up to the end of a word: a pilot whose name only starts like it is another pilot
		public bool IsOwn(ReadOnlySpan<char> source)
		{
			foreach (string own in this.Own)
			{
				if (source.StartsWith(own, StringComparison.Ordinal) && ((source.Length == own.Length) || !char.IsLetterOrDigit(source[own.Length])))
				{
					return true;
				}
			}

			return false;
		}

		public static bool Matches(GameLogWording[] wordings, ReadOnlySpan<char> text)
		{
			return TryMatch(wordings, text, out _);
		}

		public static bool TryMatch(GameLogWording[] wordings, ReadOnlySpan<char> text, out ReadOnlySpan<char> wanted)
		{
			foreach (GameLogWording wording in wordings)
			{
				if (wording.TryMatch(text, out wanted))
				{
					return true;
				}
			}

			wanted = default;
			return false;
		}
	}
}
