using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Services.Implementation
{
	// What the launch-line route learned (client-identity design 2.8), as it is saved. This is the section that goes in the
	// app-wide settings file (part 2 decides where that file is); LauncherIdentityStore.Load/Save can also keep it in a file of
	// its own. Per tenant: character id -> name, and account (user id) -> its characters, its last-played character, the
	// the date last seen, and a name the player gave it.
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

	public sealed partial class LauncherIdentityStore
	{
		// ---- saving and loading ----

		public LauncherIdentityData ToData()
		{
			LauncherIdentityData data = new LauncherIdentityData();
			foreach (KeyValuePair<string, Tenant> tenant in this._tenants.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
			{
				LauncherIdentityTenantData tenantData = new LauncherIdentityTenantData();
				foreach (KeyValuePair<long, CharacterRecord> character in tenant.Value.Characters.Where(pair => LauncherIdentityStore.IsUsableName(pair.Value.Name)).OrderBy(pair => pair.Key))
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
						else if ((character != null) && string.IsNullOrWhiteSpace(character.Name) && (character.Id > 1)
							&& !account.Characters.Any(known => known.Id == character.Id))
						{
							// An id learned from the launcher's log whose name is not known yet
							account.Characters.Add(new AccountCharacter { Name = null, Id = character.Id });
						}
					}

					// The last-played character is one of the account's
					AccountCharacter lastPlayed = account.Characters.FirstOrDefault(character => LauncherIdentityStore.SameName(character.Name, pair.Value.LastPlayed));
					account.LastPlayed = lastPlayed?.Name;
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
			// A file the user edited into malformed JSON: an empty store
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
			// The file is locked by another process or this user can't read it: an empty store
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
				AtomicFile.WriteAllText(path, this.ToJson(), new UTF8Encoding(false));
				return true;
			}
			// Disk write failure or access denied: return false to signal failed save
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return false;
			}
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
