using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Configuration
{
	// Forget: a character or an account leaves everything this file holds of it, the identity store and the imported characters. The
	// caller saves the file
	public sealed partial class AppSettings
	{
		// One Forget, on these settings or on those of the file read late; ids takes the character ids that went
		private delegate bool StoreForget(AppSettings settings, ICollection<(string Tenant, long Id)> ids);

		// What was forgotten while the file could not be read: done again on what the file turns out to hold, before that is taken in
		// (TakeInTheFile), so the file does not bring it back. Never written
		private readonly List<StoreForget> _forgottenWhileLocked = new List<StoreForget>();

		// The character of this name, on every tenant: its ids, its name, its place on its account, its imported rows and its imported name. true: to be saved
		public bool ForgetCharacter(string name)
		{
			return !string.IsNullOrWhiteSpace(name) && this.Forget((settings, ids) =>
				settings.LauncherIdentity.ForgetCharacter(name, ids) | settings.RemoveImportedCharacterName(name));
		}

		// The account: its id, its name, and the ids, names and imported rows of its characters (LauncherIdentityStore.ForgetAccount).
		// true: to be saved
		public bool ForgetAccount(string tenant, long userId)
		{
			return this.Forget((settings, ids) =>
			{
				// The names imported from a file go with the account too, unless another account still has the character
				List<string> onAccounts = settings._importedCharacterNames.Where(settings.LauncherIdentity.IsOnAKnownAccount).ToList();
				bool changed = settings.LauncherIdentity.ForgetAccount(tenant, userId, ids);
				foreach (string name in onAccounts.Where(name => !settings.LauncherIdentity.IsOnAKnownAccount(name)))
				{
					changed |= settings.RemoveImportedCharacterName(name);
				}

				return changed;
			});
		}

		private bool Forget(StoreForget forget)
		{
			if (this._lockedAtLoad && !this.TakeInTheFile(this.Path))
			{
				// What the file holds is not known yet: it is to be saved once it can be read, whatever is forgotten here
				this._forgottenWhileLocked.Add(forget);
				this.ForgetHeld(forget);
				return true;
			}

			return this.ForgetHeld(forget);
		}

		private bool ForgetHeld(StoreForget forget)
		{
			List<(string Tenant, long Id)> ids = new List<(string Tenant, long Id)>();
			bool changed = forget(this, ids);
			foreach ((string tenant, long id) in ids)
			{
				changed |= this.RemoveImportedCharacter(id, tenant);
			}

			return changed;
		}

		// What the file held, read late, loses what was forgotten since the start
		private void ForgetInTheFileRead(AppSettings older)
		{
			foreach (StoreForget forget in this._forgottenWhileLocked)
			{
				older.ForgetHeld(forget);
			}

			this._forgottenWhileLocked.Clear();
		}
	}
}
