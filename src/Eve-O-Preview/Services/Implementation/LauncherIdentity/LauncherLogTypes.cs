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

	// One client the launcher queued from a launch group: "[client-queue] Queued client ... { tenant, characterId, profile, group }". Only the
	// group's name and the character id are taken from the block, for the setup offer of launch groups as cycle groups. A block whose group is
	// missing, empty or undefined is a launch outside a group and gives none
	public readonly struct LauncherQueuedClient
	{
		public LauncherQueuedClient(DateTime utcTime, string group, long characterId)
		{
			this.UtcTime = utcTime;
			this.Group = group;
			this.CharacterId = characterId;
		}

		public DateTime UtcTime { get; }
		public string Group { get; }
		public long CharacterId { get; }

		// Never prints the id
		public override string ToString()
		{
			return "queued client of group " + this.Group;
		}
	}

	// A launch group of the EVE launcher, as its logs show it: its name and the characters seen in it, in cycle order
	public sealed class LaunchGroup
	{
		public LaunchGroup(string name, IReadOnlyList<long> characterIds)
		{
			this.Name = name;
			this.CharacterIds = characterIds;
		}

		public string Name { get; }
		public IReadOnlyList<long> CharacterIds { get; }

		// Never prints an id
		public override string ToString()
		{
			return "launch group " + this.Name + " with " + this.CharacterIds.Count + " characters";
		}
	}

	// The launch groups the queued clients show. A launch does not always queue every member (a character already running, a partial launch),
	// so a group's characters are the union over all its launches. The members of one launch come in one burst: queued clients of the group
	// each within BurstGap of the one before, no character twice. The group's order is that of its largest launch (the latest of equal ones:
	// the launcher kept its order on every full launch the logs show), then the characters only other launches had, in the order first seen. A
	// group of one character is kept (the player is expected to add more); groups come sorted by name
	public static class LaunchGroups
	{
		public static readonly TimeSpan BurstGap = TimeSpan.FromSeconds(60);
		// The most groups and characters per group kept: far more than a launcher shows, so a strange log can't flood the setup screens
		public const int MaxGroups = 50;
		public const int MaxCharacters = 100;

		public static List<LaunchGroup> Build(IEnumerable<LauncherQueuedClient> queued)
		{
			// Per group (one name, any case): its bursts in the order they began, and the characters in the order first seen
			Dictionary<string, (string Name, List<List<long>> Bursts, List<long> Seen, DateTime Last)> groups =
				new Dictionary<string, (string, List<List<long>>, List<long>, DateTime)>(StringComparer.OrdinalIgnoreCase);
			foreach (LauncherQueuedClient client in queued ?? new List<LauncherQueuedClient>())
			{
				string name = client.Group?.Trim();
				if (string.IsNullOrEmpty(name) || (client.CharacterId <= 1))
				{
					continue;
				}

				if (!groups.TryGetValue(name, out var group))
				{
					group = (name, new List<List<long>>(), new List<long>(), DateTime.MinValue);
				}

				List<long> burst = (group.Bursts.Count > 0) ? group.Bursts[group.Bursts.Count - 1] : null;
				bool sameBurst = (burst != null) && (client.UtcTime >= group.Last) && (client.UtcTime - group.Last <= LaunchGroups.BurstGap)
					&& !burst.Contains(client.CharacterId);
				if (!sameBurst)
				{
					burst = new List<long>();
					group.Bursts.Add(burst);
				}

				burst.Add(client.CharacterId);
				if (!group.Seen.Contains(client.CharacterId))
				{
					group.Seen.Add(client.CharacterId);
				}

				groups[name] = (group.Name, group.Bursts, group.Seen, client.UtcTime);
			}

			List<LaunchGroup> result = new List<LaunchGroup>();
			foreach (var group in groups.Values)
			{
				// A group enters the dictionary with its first character, so each one here has at least one (a group of none never gets in)
				List<long> largest = group.Bursts[0];
				foreach (List<long> burst in group.Bursts)
				{
					if (burst.Count >= largest.Count)
					{
						largest = burst;
					}
				}

				List<long> order = new List<long>(largest);
				foreach (long id in group.Seen)
				{
					if (!order.Contains(id))
					{
						order.Add(id);
					}
				}

				if (order.Count > LaunchGroups.MaxCharacters)
				{
					order.RemoveRange(LaunchGroups.MaxCharacters, order.Count - LaunchGroups.MaxCharacters);
				}

				result.Add(new LaunchGroup(group.Name, order));
			}

			result.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
			if (result.Count > LaunchGroups.MaxGroups)
			{
				result.RemoveRange(LaunchGroups.MaxGroups, result.Count - LaunchGroups.MaxGroups);
			}

			return result;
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
		EsiUnpaired,
		// A "Queued client" block that doesn't read: not closed when the next event began, too long, or a group or character id that
		// isn't one
		QueuedUnreadable
	}

	// What reading some launcher log text found: the launches and the "gone" entries, in file order, and what was skipped.
	public sealed class LauncherLogResult
	{
		private readonly int[] _skipped = new int[Enum.GetValues(typeof(LauncherLogSkip)).Length];

		public List<LauncherLaunch> Launches { get; } = new List<LauncherLaunch>();
		public List<LauncherGoneClient> Gone { get; } = new List<LauncherGoneClient>();
		// The [esi] pairs: which character ids an account has
		public List<LauncherAccountCharacters> Accounts { get; } = new List<LauncherAccountCharacters>();
		// The clients queued from a launch group: only the setup offer of launch groups reads them
		public List<LauncherQueuedClient> Queued { get; } = new List<LauncherQueuedClient>();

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
			this.Queued.AddRange(other.Queued);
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
				case LauncherLogSkip.QueuedUnreadable: return "queued client unreadable";
				default: return reason.ToString();
			}
		}
	}
}
