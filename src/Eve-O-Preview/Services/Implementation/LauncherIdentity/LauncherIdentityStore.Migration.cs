using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services.Implementation
{
	public sealed partial class LauncherIdentityStore
	{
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
						if (character.Name == null)
						{
							// An id with no name yet: taken where no account of this store has the id
							if (!tenant.Accounts.Any(held => held.Value.Characters.Any(known => known.Id == character.Id)) && !account.Characters.Any(known => known.Id == character.Id))
							{
								account.Characters.Add(new AccountCharacter { Name = null, Id = character.Id });
								this._changed = true;
							}

							continue;
						}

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

					if (!had && ((account.Characters.Count > 0) || !string.IsNullOrEmpty(account.AccountName)))
					{
						tenant.Accounts[pair.Key] = account;
						this._changed = true;
					}
				}
			}
		}
	}
}
