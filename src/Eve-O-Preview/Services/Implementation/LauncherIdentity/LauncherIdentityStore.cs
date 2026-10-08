using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace EveOPreview.Services.Implementation
{
	// What the launch-line route learned (client-identity design 2.8), as it is saved. This is the section that goes in the
	// app-wide settings file (part 2 decides where that file is); LauncherIdentityStore.Load/Save can also keep it in a file of
	// its own. Per tenant: character id -> name, and account (user id) -> its characters, its last-played character, the
	// character a login screen of the account goes as (the player's pin), the date last seen, and a name the player gave it.
	// Nothing else is saved: no times of a launch, no process ids, no line text and
	// no token.
	public sealed class LauncherIdentityData
	{
		public Dictionary<string, LauncherIdentityTenantData> Tenants { get; set; } = new Dictionary<string, LauncherIdentityTenantData>();
	}

	public sealed class LauncherIdentityTenantData
	{
		// Character id -> name and the day it was last seen
		public Dictionary<string, LauncherIdentityCharacterData> Characters { get; set; } = new Dictionary<string, LauncherIdentityCharacterData>();
		// User id -> the account
		public Dictionary<string, LauncherIdentityAccountData> Accounts { get; set; } = new Dictionary<string, LauncherIdentityAccountData>();
	}

	public sealed class LauncherIdentityCharacterData
	{
		public string Name { get; set; }
		// yyyy-MM-dd
		public string LastSeen { get; set; }
	}

	public sealed class LauncherIdentityAccountData
	{
		// The name the player gave the account, if any
		public string AccountName { get; set; }
		// The name of the character that logged in on it last (learned; it does not name a login screen, see
		// LauncherIdentityStore.Lookup)
		public string LastPlayed { get; set; }
		// The character a login screen started for this account goes as, which the player picked (one of its characters);
		// null: not pinned. Files from before this was added have none
		public string LoginScreenAs { get; set; }
		// yyyy-MM-dd
		public string LastSeen { get; set; }
		public List<LauncherIdentityAccountCharacterData> Characters { get; set; } = new List<LauncherIdentityAccountCharacterData>();
	}

	public sealed class LauncherIdentityAccountCharacterData
	{
		public string Name { get; set; }
		// 0: not known
		public long Id { get; set; }
	}

	// What a matched launch stands for (LauncherIdentityStore.Lookup)
	public enum LaunchIdentityKind
	{
		// Nothing known: the window stays plain "EVE" until its title names it
		Unknown,
		// A character launch of a character seen before: that character
		Character,
		// A launch to the login screen of an account whose character is known (the one the player pinned, or the only one the
		// account has): that character's place, as "<name>'s account"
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
		// The character's name (Character), or the account's pinned or only character's (Account); null for Unknown
		public string CharacterName { get; }
	}

	// One known account as the settings window's Login screens dialog shows it
	public sealed class LauncherAccountInfo
	{
		public LauncherAccountInfo(string tenant, long userId, string accountName, IReadOnlyList<string> characters, string loginScreenAs)
		{
			this.Tenant = tenant;
			this.UserId = userId;
			this.AccountName = accountName;
			this.Characters = characters;
			this.LoginScreenAs = loginScreenAs;
		}

		public string Tenant { get; }
		public long UserId { get; }
		// The name the player gave the account, if any
		public string AccountName { get; }
		// The names of its known characters
		public IReadOnlyList<string> Characters { get; }
		// The pinned character, or null
		public string LoginScreenAs { get; }
	}

	// What the launch-line route knows and keeps (client-identity design 2.8): which character ids are which names, and which
	// characters belong to which account, learned in normal play from the window titles and the launcher's "no longer
	// running" lists. Per tenant, never across tenants. Pure logic and a JSON file: no WinForms, so unit tests can cover it.
	// Not thread-safe: the caller (EVE-O's UI thread) uses it alone.
	//
	// The learning rules (2.8):
	// - The first character title of a window that was started for a character (id C) teaches C -> name. Only the first: the
	//   launcher asks the client to select C at start, so the first name is C's; a player who logs off and picks another
	//   character doesn't teach a wrong name (LearnLaunchTitle). A later launch of C whose first title is another name
	//   replaces the entry (a renamed character, or an entry that was wrong) and logs it.
	// - Every character title on a window with a matched account U teaches U -> name and makes the name U's last-played
	//   character (LearnTitle). A character is on one account at a time: if it was listed under another, it moves (and
	//   stops being that account's pin). The last-played character is kept but names nothing: a login screen goes by the
	//   character the player pinned for its account, else by the account's only known character (Lookup).
	// - A "no longer running" entry teaches C -> name where C is not known yet. The title wins where they differ: an entry
	//   never replaces a name.
	//
	// EVE-O's logs name characters, as they do today, and never print a user id or a character id: the log text this class
	// writes (Log) has names only. Names are compared without regard to case (a character name is unique in EVE).
	public sealed class LauncherIdentityStore
	{
		private sealed class CharacterRecord
		{
			public string Name;
			public DateTime LastSeen;
		}

		private sealed class AccountCharacter
		{
			public string Name;
			public long Id;
		}

		private sealed class AccountRecord
		{
			public string AccountName;
			public string LastPlayed;
			// One of Characters, or null
			public string LoginScreenAs;
			public DateTime LastSeen;
			public List<AccountCharacter> Characters = new List<AccountCharacter>();
		}

		private sealed class Tenant
		{
			public Dictionary<long, CharacterRecord> Characters = new Dictionary<long, CharacterRecord>();
			public Dictionary<long, AccountRecord> Accounts = new Dictionary<long, AccountRecord>();
		}

		private const string DateFormat = "yyyy-MM-dd";

		private readonly Dictionary<string, Tenant> _tenants = new Dictionary<string, Tenant>(StringComparer.OrdinalIgnoreCase);
		// Something was learned or forgotten since the store was last taken for saving (TakeChanged)
		private bool _changed;

		// Where the store reports what it replaced or moved (names only). null: nowhere.
		public Action<string> Log { get; set; }

		public LauncherIdentityStore(Action<string> log = null)
		{
			this.Log = log;
		}

		// true once after something was learned or forgotten: the caller saves the store then. A store only read changes nothing
		public bool TakeChanged()
		{
			bool changed = this._changed;
			this._changed = false;
			return changed;
		}

		// The save failed: it is still to be saved
		public void KeepChanged()
		{
			this._changed = true;
		}

		// ---- what is known ----

		public bool TryGetCharacterName(string tenant, long characterId, out string name)
		{
			name = null;
			if (this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Characters.TryGetValue(characterId, out CharacterRecord record))
			{
				name = record.Name;
				return true;
			}

			return false;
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

		public int CharacterCount(string tenant)
		{
			return this._tenants.TryGetValue(tenant ?? "", out Tenant data) ? data.Characters.Count : 0;
		}

		public int AccountCount(string tenant)
		{
			return this._tenants.TryGetValue(tenant ?? "", out Tenant data) ? data.Accounts.Count : 0;
		}

		// The names of the characters known on the account (a view for the settings window: accounts are shown by their
		// characters, never by number)
		public IReadOnlyList<string> AccountCharacters(string tenant, long userId)
		{
			if (this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Accounts.TryGetValue(userId, out AccountRecord account))
			{
				return account.Characters.Select(character => character.Name).ToList();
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
					accounts.Add(new LauncherAccountInfo(tenant.Key, account.Key, account.Value.AccountName, account.Value.Characters.Select(character => character.Name).ToList(), account.Value.LoginScreenAs));
				}
			}

			return accounts;
		}

		// What a matched launch stands for (design 2.4, 2.9): a character launch of a character seen before is that
		// character; a launch to the login screen is the character the player pinned for its account, else the account's only
		// known character, else unknown. The last-played character does not pick: an account with several characters would
		// get a guess. A character launch of a character not seen before is unknown too.
		public LaunchIdentity Lookup(LauncherLaunch launch)
		{
			if (launch.HasCharacter)
			{
				return this.TryGetCharacterName(launch.Tenant, launch.CharacterId, out string name)
					? new LaunchIdentity(LaunchIdentityKind.Character, name)
					: new LaunchIdentity(LaunchIdentityKind.Unknown, null);
			}

			if (this._tenants.TryGetValue(launch.Tenant ?? "", out Tenant data) && data.Accounts.TryGetValue(launch.UserId, out AccountRecord account))
			{
				if (!string.IsNullOrEmpty(account.LoginScreenAs))
				{
					return new LaunchIdentity(LaunchIdentityKind.Account, account.LoginScreenAs);
				}

				if (account.Characters.Count == 1)
				{
					return new LaunchIdentity(LaunchIdentityKind.Account, account.Characters[0].Name);
				}
			}

			return new LaunchIdentity(LaunchIdentityKind.Unknown, null);
		}

		// ---- learning ----

		// The first character title of a window whose launch was matched to a character launch (design 2.8): teaches the
		// character's id -> name, and the account's characters. Call it once per window, for its first character title; later
		// titles of that window go to LearnTitle.
		public void LearnLaunchTitle(LauncherLaunch launch, string name, DateTime today)
		{
			if (!LauncherIdentityStore.IsUsableName(name) || !LauncherIdentityStore.IsUsableTenant(launch.Tenant))
			{
				return;
			}

			name = name.Trim();
			if (launch.HasCharacter)
			{
				this.SetCharacterName(this.GetTenant(launch.Tenant), launch.CharacterId, name, today);
			}

			this.LearnTitle(launch.Tenant, launch.UserId, name, today);
		}

		// A character title on a window with a matched account (design 2.8): the account has the character, and it is the one
		// that last played. A character listed under another account moves here.
		public void LearnTitle(string tenantName, long userId, string name, DateTime today)
		{
			if (!LauncherIdentityStore.IsUsableName(name) || !LauncherIdentityStore.IsUsableTenant(tenantName) || (userId <= 0))
			{
				return;
			}

			name = name.Trim();
			Tenant tenant = this.GetTenant(tenantName);
			long characterId = tenant.Characters.Where(pair => LauncherIdentityStore.SameName(pair.Value.Name, name)).Select(pair => pair.Key).FirstOrDefault();

			// Names are unique: the character is on this account only
			bool moved = false;
			foreach (KeyValuePair<long, AccountRecord> other in tenant.Accounts.Where(pair => pair.Key != userId).ToList())
			{
				int removed = other.Value.Characters.RemoveAll(character => LauncherIdentityStore.SameName(character.Name, name));
				if (removed == 0)
				{
					continue;
				}

				moved = true;
				if (LauncherIdentityStore.SameName(other.Value.LastPlayed, name))
				{
					other.Value.LastPlayed = null;
				}

				// A pin names one of the account's own characters
				if (LauncherIdentityStore.SameName(other.Value.LoginScreenAs, name))
				{
					other.Value.LoginScreenAs = null;
				}

				if ((other.Value.Characters.Count == 0) && string.IsNullOrEmpty(other.Value.AccountName))
				{
					tenant.Accounts.Remove(other.Key);
				}
			}

			bool changed = moved;
			if (moved)
			{
				this.Write("Launcher identity: the character " + name + " moved to another account");
			}

			if (!tenant.Accounts.TryGetValue(userId, out AccountRecord account))
			{
				account = new AccountRecord();
				tenant.Accounts[userId] = account;
				changed = true;
			}

			// Saved only when something differs: a character that logs in again on its account changes nothing
			changed |= (account.LastSeen != today.Date) || !string.Equals(account.LastPlayed, name, StringComparison.Ordinal);
			account.LastSeen = today.Date;
			account.LastPlayed = name;
			AccountCharacter known = account.Characters.FirstOrDefault(character => LauncherIdentityStore.SameName(character.Name, name));
			if (known == null)
			{
				account.Characters.Add(new AccountCharacter { Name = name, Id = characterId });
				changed = true;
			}
			else
			{
				changed |= !string.Equals(known.Name, name, StringComparison.Ordinal) || ((characterId > 0) && (known.Id != characterId));
				known.Name = name;
				if (characterId > 0)
				{
					known.Id = characterId;
				}
			}

			this._changed |= changed;
		}

		// An entry of the launcher's "no longer running" list (design 2.8): teaches the id -> name where the id is not known
		// yet. A name the id already has stays (the title wins), and so does a name another id has.
		public void LearnGoneClient(LauncherGoneClient gone, DateTime today)
		{
			if ((gone.CharacterId <= 1) || !LauncherIdentityStore.IsUsableName(gone.Name) || !LauncherIdentityStore.IsUsableTenant(gone.Tenant))
			{
				return;
			}

			Tenant tenant = this.GetTenant(gone.Tenant);
			string name = gone.Name.Trim();
			if (tenant.Characters.TryGetValue(gone.CharacterId, out CharacterRecord known))
			{
				if (LauncherIdentityStore.SameName(known.Name, name) && (known.LastSeen != today.Date))
				{
					known.LastSeen = today.Date;
					this._changed = true;
				}

				return;
			}

			if (tenant.Characters.Values.Any(character => LauncherIdentityStore.SameName(character.Name, name)))
			{
				return;
			}

			this.SetCharacterName(tenant, gone.CharacterId, name, today);
		}

		private void SetCharacterName(Tenant tenant, long characterId, string name, DateTime today)
		{
			if (tenant.Characters.TryGetValue(characterId, out CharacterRecord known) && !LauncherIdentityStore.SameName(known.Name, name))
			{
				this.Write("Launcher identity: a character's name was replaced (was " + known.Name + ", now " + name + ")");
			}

			// A name is one character's: another id that had it was wrong
			foreach (long other in tenant.Characters.Where(pair => (pair.Key != characterId) && LauncherIdentityStore.SameName(pair.Value.Name, name)).Select(pair => pair.Key).ToList())
			{
				tenant.Characters.Remove(other);
			}

			tenant.Characters[characterId] = new CharacterRecord { Name = name, LastSeen = today.Date };
			this._changed = true;
		}

		// What an older copy of the file holds goes under what this store knows (the file could not be read when EVE-O started and
		// can be now): anything the store has itself stays; what it lacks is added. Names stay one character's and one account's.
		public void MergeUnder(LauncherIdentityData older)
		{
			LauncherIdentityStore other = LauncherIdentityStore.FromData(older);
			foreach (KeyValuePair<string, Tenant> otherTenantPair in other._tenants)
			{
				Tenant tenant = this.GetTenant(otherTenantPair.Key);
				foreach (KeyValuePair<long, CharacterRecord> pair in otherTenantPair.Value.Characters)
				{
					if (!tenant.Characters.ContainsKey(pair.Key) && !tenant.Characters.Values.Any(known => LauncherIdentityStore.SameName(known.Name, pair.Value.Name)))
					{
						tenant.Characters[pair.Key] = new CharacterRecord { Name = pair.Value.Name, LastSeen = pair.Value.LastSeen };
						this._changed = true;
					}
				}

				foreach (KeyValuePair<long, AccountRecord> pair in otherTenantPair.Value.Accounts)
				{
					bool had = tenant.Accounts.TryGetValue(pair.Key, out AccountRecord account);
					if (!had)
					{
						account = new AccountRecord { AccountName = pair.Value.AccountName, LastSeen = pair.Value.LastSeen };
					}

					foreach (AccountCharacter character in pair.Value.Characters)
					{
						bool heldElsewhere = tenant.Accounts.Any(held => (held.Key != pair.Key) && held.Value.Characters.Any(known => LauncherIdentityStore.SameName(known.Name, character.Name)));
						if (!heldElsewhere && !account.Characters.Any(known => LauncherIdentityStore.SameName(known.Name, character.Name)))
						{
							account.Characters.Add(new AccountCharacter { Name = character.Name, Id = character.Id });
							this._changed = true;
						}
					}

					if (had)
					{
						if (string.IsNullOrEmpty(account.AccountName) && !string.IsNullOrEmpty(pair.Value.AccountName))
						{
							account.AccountName = pair.Value.AccountName;
							this._changed = true;
						}

						if (pair.Value.LastSeen > account.LastSeen)
						{
							account.LastSeen = pair.Value.LastSeen;
						}
					}

					if (string.IsNullOrEmpty(account.LastPlayed))
					{
						account.LastPlayed = account.Characters.FirstOrDefault(known => LauncherIdentityStore.SameName(known.Name, pair.Value.LastPlayed))?.Name;
					}

					// A pin set since is kept; the older copy's holds where there is none and its character is still the account's
					if (string.IsNullOrEmpty(account.LoginScreenAs))
					{
						string pinned = account.Characters.FirstOrDefault(known => LauncherIdentityStore.SameName(known.Name, pair.Value.LoginScreenAs))?.Name;
						if (pinned != null)
						{
							account.LoginScreenAs = pinned;
							this._changed = true;
						}
					}

					if (!had && ((account.Characters.Count > 0) || !string.IsNullOrEmpty(account.AccountName)))
					{
						tenant.Accounts[pair.Key] = account;
						this._changed = true;
					}
				}
			}
		}

		// ---- the player's side (design 3.9: a view, an optional name, forget) ----

		// The name the player gave the account; null or empty clears it. false: the account isn't known
		public bool SetAccountName(string tenant, long userId, string accountName)
		{
			if (this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Accounts.TryGetValue(userId, out AccountRecord account))
			{
				account.AccountName = string.IsNullOrWhiteSpace(accountName) ? null : accountName.Trim();
				this._changed = true;
				return true;
			}

			return false;
		}

		public string GetAccountName(string tenant, long userId)
		{
			return this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Accounts.TryGetValue(userId, out AccountRecord account) ? account.AccountName : null;
		}

		// The character a login screen started for the account goes as; null or empty clears the pin. false: the account isn't
		// known, or the name isn't one of its characters (a pin names one of them)
		public bool SetLoginScreenAs(string tenant, long userId, string name)
		{
			if (!this._tenants.TryGetValue(tenant ?? "", out Tenant data) || !data.Accounts.TryGetValue(userId, out AccountRecord account))
			{
				return false;
			}

			string pinned = null;
			if (!string.IsNullOrWhiteSpace(name))
			{
				pinned = account.Characters.FirstOrDefault(character => LauncherIdentityStore.SameName(character.Name, name.Trim()))?.Name;
				if (pinned == null)
				{
					return false;
				}
			}

			this._changed |= !string.Equals(account.LoginScreenAs, pinned, StringComparison.Ordinal);
			account.LoginScreenAs = pinned;
			return true;
		}

		// The pinned character of the account; null: not pinned, or the account isn't known
		public string GetLoginScreenAs(string tenant, long userId)
		{
			return this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Accounts.TryGetValue(userId, out AccountRecord account) ? account.LoginScreenAs : null;
		}

		// Forgets one account: its characters, its last-played character, its pin and its name. The character ids -> names stay.
		public bool ForgetAccount(string tenant, long userId)
		{
			bool removed = this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Accounts.Remove(userId);
			this._changed |= removed;
			return removed;
		}

		// Forgets everything
		public void ForgetAll()
		{
			this._changed |= this._tenants.Count > 0;
			this._tenants.Clear();
		}

		// ---- saving and loading ----

		public LauncherIdentityData ToData()
		{
			LauncherIdentityData data = new LauncherIdentityData();
			foreach (KeyValuePair<string, Tenant> tenant in this._tenants.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
			{
				LauncherIdentityTenantData tenantData = new LauncherIdentityTenantData();
				foreach (KeyValuePair<long, CharacterRecord> character in tenant.Value.Characters.OrderBy(pair => pair.Key))
				{
					tenantData.Characters[character.Key.ToString(CultureInfo.InvariantCulture)] = new LauncherIdentityCharacterData
					{
						Name = character.Value.Name,
						LastSeen = LauncherIdentityStore.FormatDate(character.Value.LastSeen)
					};
				}

				foreach (KeyValuePair<long, AccountRecord> account in tenant.Value.Accounts.OrderBy(pair => pair.Key))
				{
					tenantData.Accounts[account.Key.ToString(CultureInfo.InvariantCulture)] = new LauncherIdentityAccountData
					{
						AccountName = account.Value.AccountName,
						LastPlayed = account.Value.LastPlayed,
						LoginScreenAs = account.Value.LoginScreenAs,
						LastSeen = LauncherIdentityStore.FormatDate(account.Value.LastSeen),
						Characters = account.Value.Characters.Select(character => new LauncherIdentityAccountCharacterData { Name = character.Name, Id = character.Id }).ToList()
					};
				}

				data.Tenants[tenant.Key] = tenantData;
			}

			return data;
		}

		// Builds the store from saved data. What doesn't read (a key that isn't digits, a missing name) is left out
		public static LauncherIdentityStore FromData(LauncherIdentityData data, Action<string> log = null)
		{
			LauncherIdentityStore store = new LauncherIdentityStore(log);
			foreach (KeyValuePair<string, LauncherIdentityTenantData> tenantPair in data?.Tenants ?? new Dictionary<string, LauncherIdentityTenantData>())
			{
				if (!LauncherIdentityStore.IsUsableTenant(tenantPair.Key) || (tenantPair.Value == null))
				{
					continue;
				}

				Tenant tenant = store.GetTenant(tenantPair.Key);
				foreach (KeyValuePair<string, LauncherIdentityCharacterData> pair in tenantPair.Value.Characters ?? new Dictionary<string, LauncherIdentityCharacterData>())
				{
					if (long.TryParse(pair.Key, NumberStyles.None, CultureInfo.InvariantCulture, out long id) && (id > 1)
						&& (pair.Value != null) && LauncherIdentityStore.IsUsableName(pair.Value.Name))
					{
						tenant.Characters[id] = new CharacterRecord { Name = pair.Value.Name.Trim(), LastSeen = LauncherIdentityStore.ParseDate(pair.Value.LastSeen) };
					}
				}

				foreach (KeyValuePair<string, LauncherIdentityAccountData> pair in tenantPair.Value.Accounts ?? new Dictionary<string, LauncherIdentityAccountData>())
				{
					if (!long.TryParse(pair.Key, NumberStyles.None, CultureInfo.InvariantCulture, out long id) || (id <= 0) || (pair.Value == null))
					{
						continue;
					}

					AccountRecord account = new AccountRecord
					{
						AccountName = string.IsNullOrWhiteSpace(pair.Value.AccountName) ? null : pair.Value.AccountName.Trim(),
						LastSeen = LauncherIdentityStore.ParseDate(pair.Value.LastSeen)
					};
					foreach (LauncherIdentityAccountCharacterData character in pair.Value.Characters ?? new List<LauncherIdentityAccountCharacterData>())
					{
						if ((character != null) && LauncherIdentityStore.IsUsableName(character.Name)
							&& !account.Characters.Any(known => LauncherIdentityStore.SameName(known.Name, character.Name)))
						{
							account.Characters.Add(new AccountCharacter { Name = character.Name.Trim(), Id = character.Id > 1 ? character.Id : 0 });
						}
					}

					// The last-played character is one of the account's
					AccountCharacter lastPlayed = account.Characters.FirstOrDefault(character => LauncherIdentityStore.SameName(character.Name, pair.Value.LastPlayed));
					account.LastPlayed = lastPlayed?.Name;
					// The pin too is one of the account's characters; one that is not is dropped
					account.LoginScreenAs = account.Characters.FirstOrDefault(character => LauncherIdentityStore.SameName(character.Name, pair.Value.LoginScreenAs))?.Name;
					tenant.Accounts[id] = account;
				}
			}

			return store;
		}

		public string ToJson()
		{
			return JsonConvert.SerializeObject(this.ToData(), Formatting.Indented);
		}

		// Text that doesn't read gives an empty store
		public static LauncherIdentityStore FromJson(string json, Action<string> log = null)
		{
			try
			{
				return LauncherIdentityStore.FromData(string.IsNullOrWhiteSpace(json) ? null : JsonConvert.DeserializeObject<LauncherIdentityData>(json), log);
			}
			catch (JsonException)
			{
				return new LauncherIdentityStore(log);
			}
		}

		// Reads the file. A missing file, or one that can't be read, gives an empty store
		public static LauncherIdentityStore Load(string path, Action<string> log = null)
		{
			try
			{
				return File.Exists(path) ? LauncherIdentityStore.FromJson(File.ReadAllText(path, Encoding.UTF8), log) : new LauncherIdentityStore(log);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return new LauncherIdentityStore(log);
			}
		}

		// Writes the file through a temporary one first, so a write cut short leaves the old file whole. false: it couldn't be
		// written
		public bool Save(string path)
		{
			try
			{
				string temporary = path + ".tmp";
				File.WriteAllText(temporary, this.ToJson(), new UTF8Encoding(false));
				File.Move(temporary, path, true);
				return true;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return false;
			}
		}

		// ---- helpers ----

		private Tenant GetTenant(string name)
		{
			if (!this._tenants.TryGetValue(name, out Tenant tenant))
			{
				tenant = new Tenant();
				this._tenants[name] = tenant;
			}

			return tenant;
		}

		private void Write(string text)
		{
			this.Log?.Invoke(text);
		}

		private static bool SameName(string first, string second)
		{
			return string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
		}

		// A character name: not empty, one line, no control characters
		private static bool IsUsableName(string name)
		{
			if (string.IsNullOrWhiteSpace(name) || (name.Length > 100))
			{
				return false;
			}

			foreach (char character in name)
			{
				if (char.IsControl(character))
				{
					return false;
				}
			}

			return true;
		}

		private static bool IsUsableTenant(string tenant)
		{
			return !string.IsNullOrWhiteSpace(tenant) && (tenant.Length <= 64);
		}

		private static string FormatDate(DateTime date)
		{
			return date.ToString(LauncherIdentityStore.DateFormat, CultureInfo.InvariantCulture);
		}

		private static DateTime ParseDate(string text)
		{
			return DateTime.TryParseExact(text, LauncherIdentityStore.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date) ? date : default;
		}
	}
}
