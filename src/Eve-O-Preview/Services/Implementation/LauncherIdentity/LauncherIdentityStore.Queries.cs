using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services.Implementation
{
	// What a matched launch stands for (LauncherIdentityStore.Lookup)
	public enum LaunchIdentityKind
	{
		// Nothing known: the window stays plain "EVE" until its title names it
		Unknown,
		// A character launch of a character seen before: that character
		Character,
		// A launch to the login screen of an account whose character is known (the first one the active profile lists for the
		// account, or the only one the account has): that character's place, as "<name>'s account"
		Account
	}

	public readonly struct LaunchIdentity
	{
		public LaunchIdentity(LaunchIdentityKind kind, string characterName)
		{
			this.Kind = kind;
			this.CharacterName = characterName;
		}

		public LaunchIdentityKind Kind { get; }
		// The character's name (Character), or the account's preset or only character's (Account); null for Unknown
		public string CharacterName { get; }
	}

	// One known account as the settings window's Login screens dialog shows it
	public sealed class LauncherAccountInfo
	{
		public LauncherAccountInfo(string tenant, long userId, string accountName, IReadOnlyList<string> characters, int unnamedCharacters = 0)
		{
			this.UnnamedCharacters = unnamedCharacters;
			this.Tenant = tenant;
			this.UserId = userId;
			this.AccountName = accountName;
			this.Characters = characters;
		}

		public string Tenant { get; }
		public long UserId { get; }
		// The name the player gave the account, if any
		public string AccountName { get; }
		// The names of its characters whose names are known
		public IReadOnlyList<string> Characters { get; }
		// How many more characters the account has whose names are not known yet (their ids were learned from the launcher's log;
		// the ids are not shown)
		public int UnnamedCharacters { get; }
	}

	public sealed partial class LauncherIdentityStore
	{
		// ---- what is known ----

		public bool TryGetCharacterName(string tenant, long characterId, out string name)
		{
			name = null;
			if (this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Characters.TryGetValue(characterId, out CharacterRecord record) && (record.Name != null))
			{
				name = record.Name;
				return true;
			}

			return false;
		}

		// A store of its own with the names this one knows, and nothing else: no account, and no id without a name. A character import
		// names its rows in it, so a scan teaches this store nothing (CharacterImportService)
		public LauncherIdentityStore NamesOnly()
		{
			LauncherIdentityStore copy = new LauncherIdentityStore();
			foreach (KeyValuePair<string, Tenant> tenant in this._tenants)
			{
				Tenant names = copy.GetTenant(tenant.Key);
				foreach (KeyValuePair<long, CharacterRecord> character in tenant.Value.Characters.Where(pair => pair.Value.Name != null))
				{
					names.Characters[character.Key] = new CharacterRecord { Name = character.Value.Name, LastSeen = character.Value.LastSeen };
				}
			}

			return copy;
		}

		// The character that last logged in on the account
		public bool TryGetLastPlayed(string tenant, long userId, out string name)
		{
			name = null;
			if (this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Accounts.TryGetValue(userId, out AccountRecord account)
				&& !string.IsNullOrEmpty(account.LastPlayed))
			{
				name = account.LastPlayed;
				return true;
			}

			return false;
		}

		public bool IsAccountKnown(string tenant, long userId)
		{
			return this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Accounts.ContainsKey(userId);
		}

		// Whether the store holds the character id at all, named or not: in the id -> name list or on an account
		public bool IsCharacterKnown(string tenant, long characterId)
		{
			return this._tenants.TryGetValue(tenant ?? "", out Tenant data)
				&& (data.Characters.ContainsKey(characterId) || data.Accounts.Values.Any(account => account.Characters.Any(character => character.Id == characterId)));
		}

		public int CharacterCount(string tenant)
		{
			return this._tenants.TryGetValue(tenant ?? "", out Tenant data) ? data.Characters.Count : 0;
		}

		public int AccountCount(string tenant)
		{
			return this._tenants.TryGetValue(tenant ?? "", out Tenant data) ? data.Accounts.Count : 0;
		}

		// How many characters the account has, named or not (0 for an account not known): the launch route's log says why a login
		// launch of a known account names no character
		public int AccountCharacterCount(string tenant, long userId)
		{
			return this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Accounts.TryGetValue(userId, out AccountRecord account) ? account.Characters.Count : 0;
		}

		// Whether the two characters are known to be on one account: some account the Login screens dialog lists (Accounts) names both,
		// whatever another account or tenant says of either, so what the player reads there is what holds. false says no more than that:
		// they may be on two accounts, or it is not known
		public bool AreOnOneAccount(string name, string other)
		{
			return this.AccountsNaming(name).Any(account => LauncherIdentityStore.Names(account, other));
		}

		// Whether any account of any tenant names the character
		public bool IsOnAKnownAccount(string name)
		{
			return this.AccountsNaming(name).Any();
		}

		// Whether any tenant knows a character of this name, on an account or not: what ForgetCharacter would take away
		public bool IsNameKnown(string name)
		{
			return (name != null) && (this.IsOnAKnownAccount(name)
				|| this._tenants.Values.Any(tenant => tenant.Characters.Values.Any(character => LauncherIdentityStore.SameName(character.Name, name))));
		}

		private IEnumerable<AccountRecord> AccountsNaming(string name)
		{
			return this._tenants.Values.SelectMany(tenant => tenant.Accounts.Values).Where(account => LauncherIdentityStore.Names(account, name));
		}

		// No name is none of the account's: a character whose name is not known yet has none either
		private static bool Names(AccountRecord account, string name)
		{
			return (name != null) && account.Characters.Any(character => LauncherIdentityStore.SameName(character.Name, name));
		}

		// The names of the characters known on the account (a view for the settings window: accounts are shown by their
		// characters, never by number)
		public IReadOnlyList<string> AccountCharacters(string tenant, long userId)
		{
			if (this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Accounts.TryGetValue(userId, out AccountRecord account))
			{
				return account.Characters.Where(character => character.Name != null).Select(character => character.Name).ToList();
			}

			return new List<string>();
		}

		// The known accounts of every tenant, for the settings window's Login screens dialog (see LauncherAccountInfo)
		public IReadOnlyList<LauncherAccountInfo> Accounts()
		{
			List<LauncherAccountInfo> accounts = new List<LauncherAccountInfo>();
			foreach (KeyValuePair<string, Tenant> tenant in this._tenants.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
			{
				foreach (KeyValuePair<long, AccountRecord> account in tenant.Value.Accounts.OrderBy(pair => pair.Key))
				{
					accounts.Add(new LauncherAccountInfo(tenant.Key, account.Key, account.Value.AccountName, account.Value.Characters.Where(character => character.Name != null).Select(character => character.Name).ToList(),
						account.Value.Characters.Count(character => character.Name == null)));
				}
			}

			return accounts;
		}

		// What a matched launch stands for (design 2.4, 2.9): a character launch of a character seen before is that
		// character; a launch to the login screen is the first name of loginScreenCharacters (the active profile's list) that is
		// one of its account's known characters, else the account's only known character, else unknown. The last-played
		// character does not pick: an account with several characters would get a guess. A character launch of a character not
		// seen before is unknown too.
		public LaunchIdentity Lookup(LauncherLaunch launch, IReadOnlyList<string> loginScreenCharacters = null)
		{
			if (launch.HasCharacter)
			{
				return this.TryGetCharacterName(launch.Tenant, launch.CharacterId, out string name)
					? new LaunchIdentity(LaunchIdentityKind.Character, name)
					: new LaunchIdentity(LaunchIdentityKind.Unknown, null);
			}

			if (this._tenants.TryGetValue(launch.Tenant ?? "", out Tenant data) && data.Accounts.TryGetValue(launch.UserId, out AccountRecord account))
			{
				if (loginScreenCharacters != null)
				{
					foreach (string listed in loginScreenCharacters)
					{
						AccountCharacter known = account.Characters.FirstOrDefault(character => LauncherIdentityStore.SameName(character.Name, listed));
						if (known != null)
						{
							return new LaunchIdentity(LaunchIdentityKind.Account, known.Name);
						}
					}
				}

				// The only character the account has, when its name is known (one with unnamed siblings is not the only one)
				if ((account.Characters.Count == 1) && (account.Characters[0].Name != null))
				{
					return new LaunchIdentity(LaunchIdentityKind.Account, account.Characters[0].Name);
				}
			}

			return new LaunchIdentity(LaunchIdentityKind.Unknown, null);
		}
	}
}
