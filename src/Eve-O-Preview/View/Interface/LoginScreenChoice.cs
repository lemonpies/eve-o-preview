using System.Collections.Generic;

namespace EveOPreview.View
{
	// One known account as the "Login screens" dialog lists it (the launch-line route, see LauncherIdentityStore)
	public sealed class LoginScreenAccount
	{
		public LoginScreenAccount(string tenant, long userId, string accountName, IReadOnlyList<string> characters, string loginScreenAs)
		{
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
		// The names of the characters known on it
		public IReadOnlyList<string> Characters { get; }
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
