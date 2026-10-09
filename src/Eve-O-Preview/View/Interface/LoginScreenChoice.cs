using System.Collections.Generic;

namespace EveOPreview.View
{
	// One known account as the "Login screens" dialog lists it (the launch-line route, see LauncherIdentityStore)
	public sealed class LoginScreenAccount
	{
		public LoginScreenAccount(string tenant, long userId, string accountName, IReadOnlyList<string> characters, string loginScreenAs, int unnamedCharacters = 0)
		{
			this.UnnamedCharacters = unnamedCharacters;
			this.Tenant = tenant;
			this.UserId = userId;
			this.AccountName = accountName;
			this.Characters = characters;
			this.LoginScreenAs = loginScreenAs;
		}

		public string Tenant { get; }
		public long UserId { get; }
		// The name the player gave the account, or null (then the dialog shows the account by its characters)
		public string AccountName { get; }
		// The names of the characters known on it (the ones that can be picked)
		public IReadOnlyList<string> Characters { get; }
		// How many more characters it has that were not seen yet (their names are not known); they are listed as such, never by id
		public int UnnamedCharacters { get; }
		// The character the active profile gives a login screen of the account now, or null
		public string LoginScreenAs { get; }
	}

	// What the "Login screens" dialog was answered with, for one account
	public sealed class LoginScreenChoice
	{
		public string Tenant { get; set; }
		public long UserId { get; set; }
		// The character picked, or null: not set
		public string LoginScreenAs { get; set; }
		// Forget the account (its characters and its name)
		public bool Forget { get; set; }
	}
}
