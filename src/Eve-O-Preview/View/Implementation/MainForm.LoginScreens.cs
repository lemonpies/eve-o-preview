using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The Accounts and their characters window (opened from the Login screens window's "Accounts and their characters…"): one row for each
	// account the launcher route knows, shown by its name if the player gave one, else by its known characters; a "Login screen goes as" list
	// (not set, or one of its characters) and a Forget button. Drawn windowless (GeneralAccountsAndCharactersWindowWindow). The window changes
	// nothing itself: it hands the answers back, and the presenter applies them (see EditLoginScreens).
	public partial class MainForm
	{
		public IReadOnlyList<LoginScreenChoice> PromptLoginScreens(string profileName, IReadOnlyList<LoginScreenAccount> accounts)
		{
			GeneralAccountsAndCharactersWindowWindow window = GeneralAccountsAndCharactersWindowWindow.Open(LocalizationExtensions.CurrentLanguage);
			DialogWindow dialog = window.Dialog;
			window.Fill(profileName, accounts);
			this._openPopups.Add(dialog);
			try
			{
				IWin32Window owner = (IWin32Window)this._loginScreensWindow?.Dialog ?? this.ModalWindowToOpenOver(null) ?? this;
				return dialog.ShowOver(owner) == DialogResult.OK ? window.Choices : null;
			}
			finally
			{
				this._openPopups.Remove(dialog);
				dialog.Dispose();
			}
		}
	}
}
