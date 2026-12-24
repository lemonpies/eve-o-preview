using System;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation
{
	// The lines of a client in another language than English: the same kinds of event by the same rules as the English patterns, which come
	// first. A line is sent on by its tag, as there, and compared with EVE's own texts (GameLogLayout.Localized.cs). The names of pilots,
	// corporations and ships are matched and never kept. No pattern runs here, and a line that is no event costs no memory.
	public static partial class GameLogParser
	{
		private static bool TryLocalized(Match head, DateTime time, GameLogLanguage language, out GameLogEvent result)
		{
			ReadOnlySpan<GameLogPhrases> sets = GameLogLayout.PhrasesOf(language);
			if (sets.IsEmpty)
			{
				result = default;
				return false;
			}

			// No longer than a line may be (GameLogLayout.MaxLineLength)
			ReadOnlySpan<char> raw = head.Groups["text"].ValueSpan;
			ReadOnlySpan<char> text = GameLogMarkup.Flatten(raw, stackalloc char[raw.Length]);
			ReadOnlySpan<char> tag = head.Groups["tag"].ValueSpan;
			foreach (GameLogPhrases phrases in sets)
			{
				if (TryPhrases(phrases, tag, raw, text, time, out result))
				{
					return true;
				}
			}

			result = default;
			return false;
		}

		private static bool TryPhrases(GameLogPhrases phrases, ReadOnlySpan<char> tag, ReadOnlySpan<char> raw, ReadOnlySpan<char> text, DateTime time, out GameLogEvent result)
		{
			bool known;
			switch (tag)
			{
				case GameLogLayout.TagNone:
					known = TrySystem(phrases.Jump, text, time, out result)
						|| Make(phrases.ConversationInvite, text, GameLogEventKind.InviteConversation, time, out result);
					break;
				case GameLogLayout.TagInfo:
					known = Make(phrases.Disconnect, text, GameLogEventKind.Disconnected, time, out result);
					break;
				case GameLogLayout.TagNotify:
					known = TryLocalizedNotify(phrases, text, time, out result);
					break;
				case GameLogLayout.TagQuestion:
					known = Make(phrases.FleetInvite, text, GameLogEventKind.InviteFleet, time, out result);
					break;
				case GameLogLayout.TagCombat:
					known = TryLocalizedCombat(phrases, raw, text, time, out result);
					break;
				case GameLogLayout.TagBounty:
					known = GameLogPhrases.TryMatch(phrases.Bounty, text, out ReadOnlySpan<char> isk);
					result = known ? new GameLogEvent(GameLogEventKind.BountyTick, time, GameLogAmount.Isk(isk)) : default;
					break;
				default:
					known = false;
					result = default;
					break;
			}

			// Under any tag and last, as in English (TryFleetWarp)
			return known
				|| Make(phrases.FleetWarpFollow, text, GameLogEventKind.FleetWarpFollow, time, out result)
				|| Make(phrases.FleetRegroup, text, GameLogEventKind.FleetRegroup, time, out result)
				|| Make(phrases.WarpBubbleBlocked, text, GameLogEventKind.WarpBubbleBlocked, time, out result);
		}

		private static bool TryLocalizedNotify(GameLogPhrases phrases, ReadOnlySpan<char> text, DateTime time, out GameLogEvent result)
		{
			// The whole text: which part of it names the module follows the language's word order, and GameLogReloadFilter looks anywhere in it.
			// It holds no player's name
			if (GameLogPhrases.Matches(phrases.ModuleLoading, text))
			{
				result = new GameLogEvent(GameLogEventKind.ModuleLoading, time, text.ToString());
				return true;
			}

			if (Make(phrases.Decloak, text, GameLogEventKind.Decloaked, time, out result)
				|| Make(phrases.Autopilot, text, GameLogEventKind.AutopilotArrived, time, out result)
				|| Make(phrases.StargateDenied, text, GameLogEventKind.Aggression, time, out result)
				|| Make(phrases.WarpBlockedNotice, text, GameLogEventKind.WarpBubbleBlocked, time, out result)
				|| TrySystem(phrases.ConduitJump, text, time, out result))
			{
				return true;
			}

			if (GameLogPhrases.TryMatch(phrases.OutOfCharges, text, out ReadOnlySpan<char> module))
			{
				result = new GameLogEvent(GameLogEventKind.OutOfAmmo, time, module.ToString());
				return true;
			}

			return false;
		}

		// The first colour tells the direction in every language. A hit whose words say the other one gives no event. Neuts and nosferatu are
		// taken in each of their wordings under both colours, and the colour alone decides: the sign, which tells a nosferatu's direction in
		// English, stands on other lines in some languages
		private static bool TryLocalizedCombat(GameLogPhrases phrases, ReadOnlySpan<char> raw, ReadOnlySpan<char> text, DateTime time, out GameLogEvent result)
		{
			ReadOnlySpan<char> colour = GameLogMarkup.FirstColour(raw);
			if (IsColour(colour, GameLogLayout.IncomingHitColour))
			{
				return TryLocalizedHit(phrases.HitTaken, GameLogEventKind.UnderFire, text, time, out result);
			}

			if (IsColour(colour, GameLogLayout.OutgoingHitColour))
			{
				return TryLocalizedHit(phrases.HitDealt, GameLogEventKind.DamageDealt, text, time, out result);
			}

			bool incoming = IsColour(colour, GameLogLayout.NeutIncomingColour);
			if (incoming || IsColour(colour, GameLogLayout.NeutOutgoingColour))
			{
				GameLogEventDirection direction = incoming ? GameLogEventDirection.Incoming : GameLogEventDirection.Outgoing;
				return Make(phrases.EnergyDrained, text, GameLogEventKind.EnergyDrained, time, out result, direction)
					|| Make(phrases.EnergyNeutralized, text, GameLogEventKind.EnergyNeutralized, time, out result, direction);
			}

			return TryAttempt(phrases, phrases.WarpScramble, GameLogEventKind.WarpScramble, text, time, out result)
				|| TryAttempt(phrases, phrases.WarpDisruption, GameLogEventKind.WarpDisruption, text, time, out result)
				|| Make(phrases.EcmJammed, text, GameLogEventKind.EcmJammed, time, out result, GameLogEventDirection.Incoming);
		}

		private static bool TryLocalizedHit(GameLogWording[] wordings, GameLogEventKind kind, ReadOnlySpan<char> text, DateTime time, out GameLogEvent result)
		{
			if (GameLogPhrases.TryMatch(wordings, text, out ReadOnlySpan<char> number) && GameLogAmount.TryDamage(number, out int amount))
			{
				result = new GameLogEvent(kind, time, string.Empty, GameLogEventDirection.None, amount);
				return true;
			}

			result = default;
			return false;
		}

		// A warp scramble or disruption on the player, never one of their own
		private static bool TryAttempt(GameLogPhrases phrases, GameLogWording[] wordings, GameLogEventKind kind, ReadOnlySpan<char> text, DateTime time, out GameLogEvent result)
		{
			if (GameLogPhrases.TryMatch(wordings, text, out ReadOnlySpan<char> source) && !phrases.IsOwn(source))
			{
				result = new GameLogEvent(kind, time, string.Empty, GameLogEventDirection.Incoming);
				return true;
			}

			result = default;
			return false;
		}

		private static bool TrySystem(GameLogWording[] wordings, ReadOnlySpan<char> text, DateTime time, out GameLogEvent result)
		{
			if (GameLogPhrases.TryMatch(wordings, text, out ReadOnlySpan<char> system))
			{
				result = new GameLogEvent(GameLogEventKind.SystemChanged, time, system.ToString());
				return true;
			}

			result = default;
			return false;
		}

		// Whether Local's speaker is EVE itself in the log's language
		private static bool IsLocalizedSystemSpeaker(ReadOnlySpan<char> speaker, GameLogLanguage language)
		{
			foreach (GameLogPhrases phrases in GameLogLayout.PhrasesOf(language))
			{
				if (speaker.SequenceEqual(phrases.LocalSpeaker))
				{
					return true;
				}
			}

			return false;
		}

		// Local, EVE's own speaker: the channel's name in that language, a colon of either width and the system
		private static bool TryLocalizedChannel(ReadOnlySpan<char> speaker, ReadOnlySpan<char> raw, DateTime time, GameLogLanguage language, out GameLogEvent result)
		{
			ReadOnlySpan<GameLogPhrases> sets = GameLogLayout.PhrasesOf(language);
			if (sets.IsEmpty)
			{
				result = default;
				return false;
			}

			ReadOnlySpan<char> text = GameLogMarkup.Flatten(raw, stackalloc char[raw.Length]);
			foreach (GameLogPhrases phrases in sets)
			{
				if (!speaker.SequenceEqual(phrases.LocalSpeaker) || !GameLogPhrases.TryMatch(phrases.LocalChannel, text, out ReadOnlySpan<char> channel))
				{
					continue;
				}

				int colon = channel.IndexOfAny(':', '：');
				ReadOnlySpan<char> system = channel.Slice(colon + 1).TrimStart().TrimEnd("* ");
				if ((colon > 0) && channel.Slice(0, colon).TrimEnd().SequenceEqual(phrases.LocalName) && GameLogWording.IsSystem(system))
				{
					result = new GameLogEvent(GameLogEventKind.SystemChanged, time, system.ToString());
					return true;
				}
			}

			result = default;
			return false;
		}

		private static bool IsColour(ReadOnlySpan<char> colour, string argb)
		{
			return colour.Equals(argb, StringComparison.OrdinalIgnoreCase);
		}

		private static bool Make(GameLogWording[] wordings, ReadOnlySpan<char> text, GameLogEventKind kind, DateTime time, out GameLogEvent result,
			GameLogEventDirection direction = GameLogEventDirection.None)
		{
			if (GameLogPhrases.Matches(wordings, text))
			{
				result = new GameLogEvent(kind, time, string.Empty, direction);
				return true;
			}

			result = default;
			return false;
		}
	}
}
