using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services.Implementation
{
	public sealed partial class LauncherIdentityStore
	{
		// ---- forget (a character or an account leaves the store whole: nothing of it is saved again) ----

		// Forgets a character by its name, on every tenant: its ids -> name entries, its place on an account and as the last-played one. An
		// account left with no character and no name of the player's goes with it. forgotten: takes the character ids that went, for
		// the caller's own lists. true: something was forgotten
		public bool ForgetCharacter(string name, ICollection<(string Tenant, long Id)> forgotten = null)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return false;
			}

			name = name.Trim();
			bool changed = false;
			foreach (KeyValuePair<string, Tenant> pair in this._tenants)
			{
				Tenant tenant = pair.Value;
				HashSet<long> ids = LauncherIdentityStore.IdsNamed(tenant, name);
				changed |= LauncherIdentityStore.RemoveCharacters(pair.Key, tenant, ids, forgotten);
				foreach (KeyValuePair<long, AccountRecord> account in tenant.Accounts.ToList())
				{
					if (account.Value.Characters.RemoveAll(character => ids.Contains(character.Id) || LauncherIdentityStore.SameName(character.Name, name)) == 0)
					{
						continue;
					}

					changed = true;
					if (!account.Value.Characters.Any(character => LauncherIdentityStore.SameName(character.Name, account.Value.LastPlayed)))
					{
						account.Value.LastPlayed = null;
					}

					if ((account.Value.Characters.Count == 0) && string.IsNullOrEmpty(account.Value.AccountName))
					{
						tenant.Accounts.Remove(account.Key);
					}
				}
			}

			if (changed)
			{
				this.MarkChanged();
			}

			return changed;
		}

		// Forgets one account: its id, its name, its last-played character, and the ids -> names of its characters, except a character
		// another account of the tenant holds too. forgotten: as for ForgetCharacter. false: the account isn't known
		public bool ForgetAccount(string tenant, long userId, ICollection<(string Tenant, long Id)> forgotten = null)
		{
			if (!this._tenants.TryGetValue(tenant ?? "", out Tenant data) || !data.Accounts.Remove(userId, out AccountRecord account))
			{
				return false;
			}

			HashSet<long> ids = new HashSet<long>(account.Characters.Where(character => character.Id > 1).Select(character => character.Id));
			foreach (AccountCharacter character in account.Characters.Where(character => character.Name != null))
			{
				ids.UnionWith(LauncherIdentityStore.IdsNamed(data, character.Name));
			}

			List<AccountCharacter> others = data.Accounts.Values.SelectMany(other => other.Characters).ToList();
			ids.RemoveWhere(id => others.Any(other => (other.Id == id)
				|| (data.Characters.TryGetValue(id, out CharacterRecord named) && (named.Name != null) && LauncherIdentityStore.SameName(other.Name, named.Name))));
			LauncherIdentityStore.RemoveCharacters(tenant, data, ids, forgotten);
			this.MarkChanged();
			return true;
		}

		// The ids a character name has: in the id -> name list, and on an account's entry of that name, unless the list gives that id
		// another name (a renamed character, or an entry that was wrong): the id is that one's then
		private static HashSet<long> IdsNamed(Tenant tenant, string name)
		{
			HashSet<long> ids = new HashSet<long>(tenant.Characters.Where(pair => LauncherIdentityStore.SameName(pair.Value.Name, name)).Select(pair => pair.Key));
			ids.UnionWith(tenant.Accounts.Values.SelectMany(account => account.Characters)
				.Where(character => (character.Id > 1) && LauncherIdentityStore.SameName(character.Name, name)
					&& (!tenant.Characters.TryGetValue(character.Id, out CharacterRecord known) || (known.Name == null)))
				.Select(character => character.Id));
			return ids;
		}

		// The ids leave the id -> name list; each is told to forgotten, in the list or not. true: the list held one
		private static bool RemoveCharacters(string tenantName, Tenant tenant, HashSet<long> ids, ICollection<(string Tenant, long Id)> forgotten)
		{
			bool removed = false;
			foreach (long id in ids)
			{
				removed |= tenant.Characters.Remove(id);
				forgotten?.Add((tenantName, id));
			}

			return removed;
		}
	}
}
