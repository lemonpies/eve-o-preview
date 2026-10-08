using System;
using System.Collections.Generic;
using System.Text;

namespace EveOPreview.Services.Implementation
{
	// One launch the EVE launcher logged ("Starting game client", client-identity design 2.6): the time of the line (UTC),
	// and from the /LauncherData argument the tenant, the account (user id) and, for a launch straight into a character, the
	// character's id. This is all that is taken from the line: no other argument, and no token, is read or kept.
	public readonly struct LauncherLaunch : IEquatable<LauncherLaunch>
	{
		public LauncherLaunch(DateTime utcTime, string tenant, long userId, long characterId)
		{
			this.UtcTime = utcTime;
			this.Tenant = tenant;
			this.UserId = userId;
			// 0 and 1 are "no character" (a launch to the login screen; the launcher's queue lines read 1 for it)
			this.CharacterId = characterId > 1 ? characterId : 0;
		}

		public DateTime UtcTime { get; }
		public string Tenant { get; }
		public long UserId { get; }
		// 0: a launch to the login screen
		public long CharacterId { get; }

		public bool HasCharacter => this.CharacterId > 1;

		public bool Equals(LauncherLaunch other)
		{
			return (this.UtcTime == other.UtcTime) && (this.UserId == other.UserId) && (this.CharacterId == other.CharacterId)
				&& string.Equals(this.Tenant, other.Tenant, StringComparison.OrdinalIgnoreCase);
		}

		public override bool Equals(object other)
		{
			return (other is LauncherLaunch launch) && this.Equals(launch);
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(this.UtcTime.Ticks, this.UserId, this.CharacterId, StringComparer.OrdinalIgnoreCase.GetHashCode(this.Tenant ?? ""));
		}

		// Never prints the ids (EVE-O's logs don't carry a user id or a character id)
		public override string ToString()
		{
			return "launch at " + this.UtcTime.ToString("HH:mm:ss.fff") + (this.HasCharacter ? " (character)" : " (login screen)");
		}
	}

	// One entry of a "no longer running" event (design 2.6): a character the launcher started and finds gone. Only these
	// three fields are taken from the entry.
	public readonly struct LauncherGoneClient
	{
		public LauncherGoneClient(long characterId, string name, string tenant)
		{
			this.CharacterId = characterId;
			this.Name = name;
			this.Tenant = tenant;
		}

		public long CharacterId { get; }
		public string Name { get; }
		public string Tenant { get; }

		// Never prints the id
		public override string ToString()
		{
			return "gone client " + this.Name;
		}
	}

	// One pair of the launcher's [esi] events (ASSUMED layout, see LauncherLogLayout): "Fetching details for <n> character(s)
	// { characterIds: [ ... ] }" and the "Fetched <n> character details { userId: ... }" that follows it. The account has these
	// characters (a full list, sorted by id). The event has no tenant and no names. Only the account and the ids are taken
	public sealed class LauncherAccountCharacters
	{
		public LauncherAccountCharacters(DateTime utcTime, long userId, IReadOnlyList<long> characterIds)
		{
			this.UtcTime = utcTime;
			this.UserId = userId;
			this.CharacterIds = characterIds;
		}

		// The time of the "Fetched" line
		public DateTime UtcTime { get; }
		public long UserId { get; }
		public IReadOnlyList<long> CharacterIds { get; }

		// Never prints an id
		public override string ToString()
		{
			return "account with " + this.CharacterIds.Count + " characters";
		}
	}

	// Why the parser skipped something (counted, never logged with any of the line; design 2.6)
	public enum LauncherLogSkip
	{
		// A launch event without a /LauncherData argument
		NoLauncherData,
		// The argument isn't base64, or not text
		BadBase64,
		// It doesn't read eve-online:<tenant>::<user id>:<character id>
		NotFiveFields,
		// The product isn't eve-online
		OtherProduct,
		// The tenant is empty or has characters a tenant doesn't
		BadTenant,
		// An id that isn't digits
		BadId,
		// A "no longer running" event without a list
		GoneNoList,
		// ... whose list wasn't closed when the next event began
		GoneNotClosed,
		// ... or that grew beyond what is read
		GoneTooLong,
		// An entry of the list that doesn't parse
		GoneEntryUnreadable,
		// An entry with a character id of 1 or less, or no name (a launch to the login screen)
		GoneEntryNoCharacter,
		// An entry with no tenant (it can't be filed under one)
		GoneEntryNoTenant,
		// A line longer than what is read in one piece
		LineTooLong,
		// An [esi] "Fetching details" event without a list, whose list wasn't closed when the next event began, or that grew too long
		EsiNotClosed,
		// ... whose list is not ids, or has not the number of ids its message says; or a "Fetched" event without a user id
		EsiUnreadable,
		// A "Fetched <n> character details" with no "Fetching details for <n>" before it within 10 s
		EsiUnpaired
	}

	// What reading some launcher log text found: the launches and the "gone" entries, in file order, and what was skipped.
	public sealed class LauncherLogResult
	{
		private readonly int[] _skipped = new int[Enum.GetValues(typeof(LauncherLogSkip)).Length];

		public List<LauncherLaunch> Launches { get; } = new List<LauncherLaunch>();
		public List<LauncherGoneClient> Gone { get; } = new List<LauncherGoneClient>();
		// The [esi] pairs: which character ids an account has
		public List<LauncherAccountCharacters> Accounts { get; } = new List<LauncherAccountCharacters>();

		// Events seen (lines that start with a time), of any kind. A file with many events and none recognised says the
		// layout isn't the one assumed (LauncherLogLayout)
		public int Events { get; set; }
		// Launch events and "no longer running" events seen
		public int Recognised { get; set; }
		// Log files that couldn't be opened or read this time
		public int FilesUnreadable { get; set; }

		public int Skipped
		{
			get
			{
				int total = 0;
				foreach (int count in this._skipped)
				{
					total += count;
				}

				return total;
			}
		}

		public int SkippedFor(LauncherLogSkip reason)
		{
			return this._skipped[(int)reason];
		}

		public void Skip(LauncherLogSkip reason)
		{
			this._skipped[(int)reason]++;
		}

		public bool IsEmpty => (this.Launches.Count == 0) && (this.Gone.Count == 0) && (this.Accounts.Count == 0) && (this.Skipped == 0) && (this.FilesUnreadable == 0);

		public void Add(LauncherLogResult other)
		{
			this.Launches.AddRange(other.Launches);
			this.Gone.AddRange(other.Gone);
			this.Accounts.AddRange(other.Accounts);
			this.Events += other.Events;
			this.Recognised += other.Recognised;
			this.FilesUnreadable += other.FilesUnreadable;
			for (int index = 0; index < this._skipped.Length; index++)
			{
				this._skipped[index] += other._skipped[index];
			}
		}

		// "2 skipped: no LauncherData 1, bad base64 1" for EVE-O's identity log. Reasons only, no ids and no text of a line
		public string DescribeSkipped()
		{
			if (this.Skipped == 0)
			{
				return "nothing skipped";
			}

			StringBuilder text = new StringBuilder();
			text.Append(this.Skipped).Append(" skipped: ");
			bool first = true;
			foreach (LauncherLogSkip reason in Enum.GetValues(typeof(LauncherLogSkip)))
			{
				int count = this._skipped[(int)reason];
				if (count == 0)
				{
					continue;
				}

				text.Append(first ? "" : ", ").Append(LauncherLogResult.Describe(reason)).Append(' ').Append(count);
				first = false;
			}

			return text.ToString();
		}

		private static string Describe(LauncherLogSkip reason)
		{
			switch (reason)
			{
				case LauncherLogSkip.NoLauncherData: return "no LauncherData";
				case LauncherLogSkip.BadBase64: return "bad base64";
				case LauncherLogSkip.NotFiveFields: return "not five fields";
				case LauncherLogSkip.OtherProduct: return "other product";
				case LauncherLogSkip.BadTenant: return "bad tenant";
				case LauncherLogSkip.BadId: return "bad id";
				case LauncherLogSkip.GoneNoList: return "gone event without list";
				case LauncherLogSkip.GoneNotClosed: return "gone list not closed";
				case LauncherLogSkip.GoneTooLong: return "gone event too long";
				case LauncherLogSkip.GoneEntryUnreadable: return "gone entry unreadable";
				case LauncherLogSkip.GoneEntryNoCharacter: return "gone entry without character";
				case LauncherLogSkip.GoneEntryNoTenant: return "gone entry without tenant";
				case LauncherLogSkip.LineTooLong: return "line too long";
				case LauncherLogSkip.EsiNotClosed: return "esi event not closed";
				case LauncherLogSkip.EsiUnreadable: return "esi event unreadable";
				case LauncherLogSkip.EsiUnpaired: return "esi fetched without fetching";
				default: return reason.ToString();
			}
		}
	}
}
