using System;

namespace EveOPreview.Services.Implementation
{
	// What a client in one language other than English writes in its logs: one set of wordings per kind of line, filled in
	// GameLogLayout.Localized.cs. A kind has several where EVE has several texts for it.
	public sealed class GameLogPhrases
	{
		// From here on a word needs no space behind it: Japanese, Korean and Chinese
		private const char FirstEastAsian = '⺀';

		public GameLogLanguage Language { get; init; }

		// The labels of a Gamelog's header. A Local file's header is English in every language
		public string Listener { get; init; }

		public string SessionStarted { get; init; }

		// Who speaks in Local for EVE, and what the channel is called
		public string LocalSpeaker { get; init; }

		public string LocalName { get; init; }

		// The player as the source of their own warp scramble or disruption ("from you to ..."): that line gives no event, whatever the
		// target's label says at its end
		public string Own { get; init; }

		public GameLogWording[] LocalChannel { get; init; }

		public GameLogWording[] Jump { get; init; }

		public GameLogWording[] ConversationInvite { get; init; }

		public GameLogWording[] Disconnect { get; init; }

		public GameLogWording[] FleetInvite { get; init; }

		public GameLogWording[] Bounty { get; init; }

		public GameLogWording[] Decloak { get; init; }

		public GameLogWording[] Autopilot { get; init; }

		public GameLogWording[] StargateDenied { get; init; }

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

		public GameLogWording[] FleetRegroup { get; init; }

		public GameLogWording[] WarpBubbleBlocked { get; init; }

		public bool IsOwn(ReadOnlySpan<char> source)
		{
			return source.StartsWith(this.Own, StringComparison.Ordinal)
				&& ((source.Length == this.Own.Length) || (this.Own[0] >= FirstEastAsian) || !char.IsLetterOrDigit(source[this.Own.Length]));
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
