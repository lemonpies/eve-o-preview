using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace EveOPreview.Services.Implementation
{

	// What the launch-line route knows and keeps (client-identity design 2.8): which character ids are which names, and which
	// characters belong to which account, learned in normal play from the window titles and the launcher's "no longer
	// running" lists. Per tenant, never across tenants. Pure logic and a JSON file: no WinForms, so unit tests can cover it.
	// Not thread-safe: the caller (EVE-O's UI thread) uses it alone.
	//
	// The learning rules (2.8):
	// - The first character title of a window that was started for a character (id C) teaches C -> name. Only the first: the
	//   launcher asks the client to select C at start, so the first name is C's; a player who logs off and picks another
	//   character doesn't teach a wrong name (LearnLaunchTitle). A later launch of C whose first title is another name
	//   replaces the entry (a renamed character, or an entry that was wrong) and logs it. Not when another id has that name and
	//   the launched id has a name of its own: that is another known character picked at character select, and neither entry
	//   changes (the title still teaches the account).
	// - Every character title on a window with a matched account U teaches U -> name and makes the name U's last-played
	//   character (LearnTitle). A character is on one account at a time: if it was listed under another, it moves (and
	//   the last-played character of the account it left). The last-played character is kept but names nothing: a login
	//   screen goes by the character the active profile lists for its account, else by the account's only known character
	//   (Lookup). The profile's list (names only) is not kept here.
	// - A "no longer running" entry teaches C -> name where C is not known yet. The title wins where they differ: an entry
	//   never replaces a name.
	//
	// EVE-O's logs name characters, as they do today, and never print a user id or a character id: the log text this class
	// writes (Log) has names only. Names are compared without regard to case (a character name is unique in EVE).
	public sealed partial class LauncherIdentityStore
	{
		private sealed class CharacterRecord
		{
			public string Name;
			public DateTime LastSeen;
		}

		private sealed class AccountCharacter
		{
			// null: the character's id is known (it is on the account) and its name is not yet
			public string Name;
			public long Id;
		}

		private sealed class AccountRecord
		{
			public string AccountName;
			public string LastPlayed;
			// One of Characters, or null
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

		// Moves on each time something is learned or forgotten (never back, and not when only a save failed): the ESI lookup looks
		// through the store again only when it differs from the count it last found nothing to ask at
		public int ChangeVersion { get; private set; }

		// Something was learned or forgotten: to be saved, and a new ChangeVersion
		private void MarkChanged()
		{
			this._changed = true;
			this.ChangeVersion++;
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
				Tenant tenant = this.GetTenant(launch.Tenant);
				if (LauncherIdentityStore.IsAnotherKnownCharacter(tenant, launch.CharacterId, name))
				{
					// The launched id has another name and another id has this one: names are unique in EVE, so it is no rename
					// but another known character picked at character select. Neither entry changes (review 3 p07 #5)
					this.Write("Launcher identity: a launch's first title named another known character (" + name + "); no name was replaced");
				}
				else
				{
					this.SetCharacterName(tenant, launch.CharacterId, name, today);
				}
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
			bool moved = this.TakeCharacterFromOtherAccounts(tenant, userId, 0, name);
			bool changed = moved;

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

			if (changed)
			{
				this.MarkChanged();
			}
		}

		// Everything a read of the launcher's log taught (live or the one-time backfill), in the order of the file: the character
		// launches (that id is on that account), the "no longer running" entries (id -> name), and the account -> character ids pairs
		// of the [esi] events. today: the day to record where the entry has no time of its own
		public void LearnFromLog(LauncherLogResult result, DateTime today)
		{
			foreach (LauncherLaunch launch in result.Launches)
			{
				if (launch.HasCharacter)
				{
					this.LearnAccountCharacterIds(launch.Tenant, launch.UserId, new[] { launch.CharacterId }, launch.UtcTime);
				}
			}

			foreach (LauncherGoneClient gone in result.Gone)
			{
				this.LearnGoneClient(gone, today);
			}

			foreach (LauncherAccountCharacters pair in result.Accounts)
			{
				this.LearnEsiAccount(pair.UserId, pair.CharacterIds, pair.UtcTime);
			}
		}

		// The [esi] event has no tenant: its account is the one the store knows under exactly one tenant, else tranquility
		// (ASSUMED; see LauncherLogLayout)
		public const string DefaultTenant = "tranquility";

		public void LearnEsiAccount(long userId, IReadOnlyList<long> characterIds, DateTime day)
		{
			List<string> known = this._tenants.Where(pair => pair.Value.Accounts.ContainsKey(userId)).Select(pair => pair.Key).ToList();
			this.LearnAccountCharacterIds((known.Count == 1) ? known[0] : LauncherIdentityStore.DefaultTenant, userId, characterIds, day);
		}

		// Adds each character id > 1 to the tenant's character table with no name. Keeps an entry that exists (its name stays),
		// ignores an unusable tenant; saved as the store saves today
		public void AddUnnamed(string tenantName, IEnumerable<long> characterIds)
		{
			if (!LauncherIdentityStore.IsUsableTenant(tenantName) || (characterIds == null))
			{
				return;
			}

			List<long> ids = characterIds.Where(id => id > 1).Distinct().ToList();
			if (ids.Count == 0)
			{
				return;
			}

			Tenant tenant = this.GetTenant(tenantName);
			foreach (long id in ids)
			{
				if (!tenant.Characters.ContainsKey(id))
				{
					tenant.Characters[id] = new CharacterRecord { Name = null };
					this.MarkChanged();
				}
			}
		}

		// These character ids are on the account: ids it did not list are added (with the name where the id's name is known, else
		// with none), none is removed. A character id is on one account at a time: one listed under another account moves here
		public void LearnAccountCharacterIds(string tenantName, long userId, IEnumerable<long> characterIds, DateTime day)
		{
			if (!LauncherIdentityStore.IsUsableTenant(tenantName) || (userId <= 0))
			{
				return;
			}

			List<long> ids = (characterIds ?? Enumerable.Empty<long>()).Where(id => id > 1).Distinct().ToList();
			if (ids.Count == 0)
			{
				return;
			}

			Tenant tenant = this.GetTenant(tenantName);
			if (!tenant.Accounts.TryGetValue(userId, out AccountRecord account))
			{
				account = new AccountRecord { LastSeen = day.Date };
				tenant.Accounts[userId] = account;
				this.MarkChanged();
			}

			foreach (long id in ids)
			{
				if (account.Characters.Any(known => known.Id == id))
				{
					continue;
				}

				tenant.Characters.TryGetValue(id, out CharacterRecord named);
				// A name-only entry of the account for this id's name gets the id (only if the id's record has a name)
				AccountCharacter entry = (named?.Name == null) ? null : account.Characters.FirstOrDefault(known => (known.Name != null) && LauncherIdentityStore.SameName(known.Name, named.Name));
				this.TakeCharacterFromOtherAccounts(tenant, userId, id, named?.Name);
				if (entry != null)
				{
					entry.Id = id;
				}
				else
				{
					account.Characters.Add(new AccountCharacter { Name = named?.Name, Id = id });
				}

				this.MarkChanged();
			}
		}

		// The character (by id, or by name where it has one) leaves the other accounts of the tenant: it is on one account only.
		// Each move is logged with the character's name, or with none while its name is not known (never an id)
		private bool TakeCharacterFromOtherAccounts(Tenant tenant, long userId, long id, string name)
		{
			bool moved = false;
			foreach (KeyValuePair<long, AccountRecord> other in tenant.Accounts.Where(pair => pair.Key != userId).ToList())
			{
				Predicate<AccountCharacter> isThisCharacter = character => ((id > 0) && (character.Id == id)) || ((name != null) && LauncherIdentityStore.SameName(character.Name, name));
				string movedName = name ?? other.Value.Characters.Find(character => isThisCharacter(character) && (character.Name != null))?.Name;
				int removed = other.Value.Characters.RemoveAll(isThisCharacter);
				if (removed == 0)
				{
					continue;
				}

				moved = true;
				this.Write((movedName != null)
					? "Launcher identity: the character " + movedName + " moved to another account"
					: "Launcher identity: a character whose name is not known yet moved to another account");
				if ((name != null) && LauncherIdentityStore.SameName(other.Value.LastPlayed, name))
				{
					other.Value.LastPlayed = null;
				}

				if ((other.Value.Characters.Count == 0) && string.IsNullOrEmpty(other.Value.AccountName))
				{
					tenant.Accounts.Remove(other.Key);
				}
			}

			return moved;
		}

		// The ids of the tenant's characters on its accounts whose names are not known (not in the id -> name list, and the entry has
		// none), sorted. What the ESI lookup asks for
		public IReadOnlyList<long> UnnamedCharacterIds(string tenantName)
		{
			if (!this._tenants.TryGetValue(tenantName ?? "", out Tenant tenant))
			{
				return new List<long>();
			}

			IEnumerable<long> fromAccounts = tenant.Accounts.Values.SelectMany(account => account.Characters)
				.Where(character => (character.Id > 1) && (character.Name == null) && (!tenant.Characters.TryGetValue(character.Id, out CharacterRecord record) || (record.Name == null)))
				.Select(character => character.Id);

			IEnumerable<long> fromCharacters = tenant.Characters
				.Where(pair => (pair.Key > 1) && (pair.Value.Name == null))
				.Select(pair => pair.Key);

			return fromAccounts.Concat(fromCharacters).Distinct().OrderBy(id => id).ToList();
		}

		// A name the ESI lookup returned for an id: taken only where the id has no name yet, and the name is no other id's (a title
		// or a "no longer running" entry that came first stays, as titles are authoritative). true: taken
		public bool LearnLookedUpName(string tenantName, long characterId, string name, DateTime today)
		{
			if ((characterId <= 1) || !LauncherIdentityStore.IsUsableName(name) || !LauncherIdentityStore.IsUsableTenant(tenantName))
			{
				return false;
			}

			Tenant tenant = this.GetTenant(tenantName);
			name = name.Trim();
			if ((tenant.Characters.TryGetValue(characterId, out CharacterRecord existing) && (existing.Name != null)) || tenant.Characters.Values.Any(character => (character.Name != null) && LauncherIdentityStore.SameName(character.Name, name)))
			{
				return false;
			}

			this.SetCharacterName(tenant, characterId, name, today);
			return true;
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
			if (tenant.Characters.TryGetValue(gone.CharacterId, out CharacterRecord known) && (known.Name != null))
			{
				if (LauncherIdentityStore.SameName(known.Name, name) && (known.LastSeen != today.Date))
				{
					known.LastSeen = today.Date;
					this.MarkChanged();
				}

				return;
			}

			if (tenant.Characters.Values.Any(character => (character.Name != null) && LauncherIdentityStore.SameName(character.Name, name)))
			{
				return;
			}

			this.SetCharacterName(tenant, gone.CharacterId, name, today);
		}

		private void SetCharacterName(Tenant tenant, long characterId, string name, DateTime today)
		{
			if (tenant.Characters.TryGetValue(characterId, out CharacterRecord known) && (known.Name != null) && !LauncherIdentityStore.SameName(known.Name, name))
			{
				this.Write("Launcher identity: a character's name was replaced (was " + known.Name + ", now " + name + ")");
			}

			// A name is one character's: another id that had it was wrong
			foreach (long other in tenant.Characters.Where(pair => (pair.Key != characterId) && (pair.Value.Name != null) && LauncherIdentityStore.SameName(pair.Value.Name, name)).Select(pair => pair.Key).ToList())
			{
				tenant.Characters.Remove(other);
				this.Write("Launcher identity: the name " + name + " was another character's entry, which was dropped");
			}

			tenant.Characters[characterId] = new CharacterRecord { Name = name, LastSeen = today.Date };
			this.MarkChanged();
			this.JoinName(tenant, characterId, name);
		}

		// true: the character id has a name other than this one, and another id has this one. A launched id without a name yet is
		// never such a case, so its real launch still takes its name back from an id that was taught it wrong
		private static bool IsAnotherKnownCharacter(Tenant tenant, long characterId, string name)
		{
			if (!tenant.Characters.TryGetValue(characterId, out CharacterRecord known) || (known.Name == null) || LauncherIdentityStore.SameName(known.Name, name))
			{
				return false;
			}

			return tenant.Characters.Any(pair => (pair.Key != characterId) && (pair.Value.Name != null) && LauncherIdentityStore.SameName(pair.Value.Name, name));
		}

		// The name joins the character id on its account: an entry that had the id and no name gets the name; where the account has an
		// entry for that name already (no id), the unnamed one is dropped and that one gets the id (the same character, not logged)
		private void JoinName(Tenant tenant, long characterId, string name)
		{
			foreach (AccountRecord account in tenant.Accounts.Values)
			{
				AccountCharacter byId = account.Characters.FirstOrDefault(character => (character.Id == characterId) && (character.Name == null));
				if (byId == null)
				{
					continue;
				}

				AccountCharacter byName = account.Characters.FirstOrDefault(character => (character.Name != null) && LauncherIdentityStore.SameName(character.Name, name));
				if (byName != null)
				{
					byName.Id = characterId;
					account.Characters.Remove(byId);
				}
				else
				{
					byId.Name = name;
				}

				// The name is one character's: a name-only entry of another account is a guess the id's account overrules
				foreach (KeyValuePair<long, AccountRecord> other in tenant.Accounts.Where(pair => pair.Value != account).ToList())
				{
					if (other.Value.Characters.RemoveAll(character => (character.Id != characterId) && (character.Name != null) && LauncherIdentityStore.SameName(character.Name, name)) > 0)
					{
						this.Write("Launcher identity: the character " + name + " moved to another account");
					}

					if (SameName(other.Value.LastPlayed, name))
					{
						other.Value.LastPlayed = null;
					}
				}
			}

			foreach (KeyValuePair<long, AccountRecord> empty in tenant.Accounts.Where(pair => (pair.Value.Characters.Count == 0) && string.IsNullOrEmpty(pair.Value.AccountName)).ToList())
			{
				tenant.Accounts.Remove(empty.Key);
			}
		}

		// ---- the player's side (design 3.9: a view, an optional name, forget) ----

		// The name the player gave the account; null or empty clears it. false: the account isn't known
		public bool SetAccountName(string tenant, long userId, string accountName)
		{
			if (this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Accounts.TryGetValue(userId, out AccountRecord account))
			{
				account.AccountName = string.IsNullOrWhiteSpace(accountName) ? null : accountName.Trim();
				this.MarkChanged();
				return true;
			}

			return false;
		}

		public string GetAccountName(string tenant, long userId)
		{
			return this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Accounts.TryGetValue(userId, out AccountRecord account) ? account.AccountName : null;
		}

		// Forgets one account: its characters, its last-played character and its name. The character ids -> names stay.
		public bool ForgetAccount(string tenant, long userId)
		{
			bool removed = this._tenants.TryGetValue(tenant ?? "", out Tenant data) && data.Accounts.Remove(userId);
			if (removed)
			{
				this.MarkChanged();
			}

			return removed;
		}

		// Forgets everything
		public void ForgetAll()
		{
			if (this._tenants.Count > 0)
			{
				this.MarkChanged();
			}

			this._tenants.Clear();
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
		public static bool IsUsableName(string name)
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
	}
}
