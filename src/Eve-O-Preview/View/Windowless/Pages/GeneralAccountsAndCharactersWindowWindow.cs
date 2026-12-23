using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Accounts and their characters window's own rules (01-general-accounts-and-characters-window): the accounts the EVE launcher's log
	/// route knows, one row each with the character the account's login screen goes as and a Forget button. It changes nothing itself: it hands
	/// the answers back (Choices) and the presenter applies them (EditLoginScreens). A Forget is applied by OK, and Undo takes it back before
	/// that (A6)
	/// </summary>
	internal sealed partial class GeneralAccountsAndCharactersWindowWindow
	{
		// The views the window shows: the main view for the accounts that fit, the one that draws no accounts, and the one that scrolls
		private const string Main = "dialog-character-selection-screen-in-profile-mi";
		private const string NoAccounts = "dialog-character-selection-screen-in-profile-mi-3-no-accounts-known-yet-dark";
		private const string Scrolls = "dialog-character-selection-screen-in-profile-mi-5-many-accounts-maximum-dialog-height-ta-dark";

		/// <summary>The most rows the table shows before it scrolls (the many-accounts view draws ten).</summary>
		internal const int RowsShown = 10;

		// The rows of the window's texts
		private const string TitleRow = "6ce4009c45";
		private const string TitleNode = "ms-title:6ce4009c45";
		private const string NotSetRow = "7eae163c8e";
		private const string ForgetRow = "03d5d80199";
		private const string UndoRow = "39fc721248";
		private const string NamedCharactersRow = "8ca52610a2";
		private const string UnnamedCharactersRow = "c5e7f6b141";
		private const string OneUnnamedCharacterRow = "ab27efd41a";
		private const string NoCharactersRow = "1e945f189f";

		private const int PickColumn = 1;
		private const int ForgetColumn = 2;

		private sealed class AccountRow
		{
			internal AccountRow(LoginScreenAccount account)
			{
				this.Account = account;
				this.Key = account.Tenant + "|" + account.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture);
				this.Picked = string.IsNullOrEmpty(account.LoginScreenAs) ? -1
					: account.Characters.ToList().FindIndex(c => string.Equals(c, account.LoginScreenAs, StringComparison.OrdinalIgnoreCase));
			}

			internal LoginScreenAccount Account { get; }

			internal string Key { get; }

			/// <summary>The index of the picked character, or -1 for "(not set)".</summary>
			internal int Picked { get; set; }

			internal bool Forget { get; set; }
		}

		private readonly List<AccountRow> _rows = new List<AccountRow>();
		// The elements already wired: a row made again for another look (a forgotten account) has new elements
		private readonly HashSet<Element> _wired = new HashSet<Element>();
		private string _profile = string.Empty;

		/// <summary>The dialog the window is hosted in (Open), or null on a page's canvas.</summary>
		internal DialogWindow Dialog { get; private set; }

		/// <summary>The language of the window's texts.</summary>
		internal string Language => this.Canvas.Language ?? LocalizationExtensions.CurrentLanguage;

		/// <summary>
		/// The window as a modal dialog in a language: OK answers OK (as Enter), Cancel and the "×" Cancel (as Esc). The caller fills it (Fill),
		/// shows it (DialogWindow.ShowOver) and disposes the dialog
		/// </summary>
		internal static GeneralAccountsAndCharactersWindowWindow Open(string language)
		{
			DialogWindow dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.Keycap);
			bool handedOver = false;
			try
			{
				dialog.DialogCanvas.Language = language;
				GeneralAccountsAndCharactersWindowWindow window = GeneralAccountsAndCharactersWindowWindow.Host(dialog);
				dialog.BindHostedButtons(window._okButton, window._cancelButton, window._closeXButton);
				window.Dialog = dialog;
				handedOver = true;
				return window;
			}
			finally
			{
				// A window the caller never gets is disposed here, whatever the build threw
				if (!handedOver)
				{
					dialog.Dispose();
				}
			}
		}

		/// <summary>The accounts the window shows for a profile, each with the character picked for its login screen; the window shows the state they make.</summary>
		internal void Fill(string profileName, IReadOnlyList<LoginScreenAccount> accounts)
		{
			this._profile = profileName ?? string.Empty;
			this._rows.Clear();
			this._rows.AddRange(accounts.Select(account => new AccountRow(account)));
			this.Refresh();
		}

		/// <summary>The answers, one per account in the order given: the picked character (or none) and whether the account is to be forgotten.</summary>
		internal IReadOnlyList<LoginScreenChoice> Choices => this._rows.Select(row => new LoginScreenChoice
		{
			Tenant = row.Account.Tenant,
			UserId = row.Account.UserId,
			LoginScreenAs = row.Picked >= 0 ? row.Account.Characters[row.Picked] : null,
			Forget = row.Forget
		}).ToList();

		/// <summary>Shows the state the accounts make: the title, the view by how many there are, and the rows.</summary>
		internal void Refresh()
		{
			string language = this.Language;
			string title = ProfilesPage.Row(TitleRow, language, this._profile);
			if (this.Dialog != null)
			{
				this.Dialog.Text = title;
			}

			// the profile's name stands in the title's name run, which cuts itself with "…" where the title ends
			this.Canvas.SetNodeRunText(TitleNode, ProfilesPage.Row(TitleRow, language, "{1}" + TextRuns.Escape(this._profile) + "{/1}"));

			using (this.States.Hold())
			{
				this.States.ShowView(this._rows.Count == 0 ? NoAccounts : this._rows.Count > RowsShown ? Scrolls : Main);
				this.Accounts.SetRows(this._rows.Select(row => new TableRow(row.Key, this.NameOf(row.Account, language), null, null) { Forgotten = row.Forget, Names = NamesOf(row.Account) }));
			}

			foreach (AccountRow row in this._rows)
			{
				this.ShowRow(row, language);
			}
		}

		// The names inside an account's row text, which the engine cuts with "…" where the cell ends while the words after them stay whole;
		// none for the fixed rows that hold no name (they may take a second line)
		private static string NamesOf(LoginScreenAccount account)
		{
			return !string.IsNullOrWhiteSpace(account.AccountName) ? account.AccountName : account.Characters.Count > 0 ? string.Join(", ", account.Characters) : null;
		}

		// An account by its name if the player gave one, else by its named characters (and how many were not seen yet), else by how many
		// characters it has; never by an id
		private string NameOf(LoginScreenAccount account, string language)
		{
			if (!string.IsNullOrWhiteSpace(account.AccountName))
			{
				return account.AccountName;
			}

			if (account.Characters.Count > 0)
			{
				string names = string.Join(", ", account.Characters);
				return account.UnnamedCharacters > 0 ? ProfilesPage.Row(NamedCharactersRow, language, names, account.UnnamedCharacters.ToString(System.Globalization.CultureInfo.InvariantCulture)) : names;
			}

			if (account.UnnamedCharacters > 0)
			{
				return ProfilesPage.Row(account.UnnamedCharacters == 1 ? OneUnnamedCharacterRow : UnnamedCharactersRow, language,
					account.UnnamedCharacters.ToString(System.Globalization.CultureInfo.InvariantCulture));
			}

			return ProfilesPage.Row(NoCharactersRow, language);
		}

		// The row's drop-down (its choices, the picked one) and button (its words, the answer a click gives), once the table made them
		private void ShowRow(AccountRow row, string language)
		{
			DropDownElement pick = this.Accounts.Cell<DropDownElement>(row.Key, PickColumn);
			ButtonElement forget = this.Accounts.Cell<ButtonElement>(row.Key, ForgetColumn);
			if (pick != null)
			{
				if (pick.Items.Count == 0)
				{
					pick.SetItems(new[] { new DropDownItem(ProfilesPage.Row(NotSetRow, language)) }.Concat(row.Account.Characters.Select(c => new DropDownItem(c))));
				}

				this.Quietly(() => pick.SelectedIndex = row.Picked + 1);
				pick.Enabled = !row.Forget && row.Account.Characters.Count > 0;
				if (this._wired.Add(pick))
				{
					pick.SelectionChanged += (sender, e) => row.Picked = pick.SelectedIndex - 1;
				}
			}

			if (forget != null)
			{
				this.Canvas.SetNodeText(forget.Name, ProfilesPage.Row(row.Forget ? UndoRow : ForgetRow, language));
				if (this._wired.Add(forget))
				{
					forget.Clicked += (sender, e) =>
					{
						row.Forget = !row.Forget;
						this.Refresh();
					};
				}
			}
		}

		private partial void Bound()
		{
		}
	}
}
