using System.Collections.Generic;
using EveOPreview.Services.Implementation;

namespace EveOPreview.Configuration
{
	// Forget: a character or an account leaves everything this file holds of it, the identity store and the imported characters. The
	// caller saves the file
	public sealed partial class AppSettings
	{
		// One Forget, on the store of these settings or of the file read late; ids takes the character ids that went
		private delegate bool StoreForget(LauncherIdentityStore store, ICollection<(string Tenant, long Id)> ids);

		// What was forgotten while the file could not be read: done again on what the file turns out to hold, before that is taken in
		// (TakeInTheFile), so the file does not bring it back. Never written
		private readonly List<StoreForget> _forgottenWhileLocked = new List<StoreForget>();

		// The character of this name, on every tenant: its ids, its name, its place on its account and its imported rows. true: to be saved
		public bool ForgetCharacter(string name)
		{
			return !string.IsNullOrWhiteSpace(name) && this.Forget((store, ids) => store.ForgetCharacter(name, ids));
		}

		// The account: its id, its name, and the ids, names and imported rows of its characters (LauncherIdentityStore.ForgetAccount).
		// true: to be saved
		public bool ForgetAccount(string tenant, long userId)
		{
			return this.Forget((store, ids) => store.ForgetAccount(tenant, userId, ids));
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
			bool changed = forget(this.LauncherIdentity, ids);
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
