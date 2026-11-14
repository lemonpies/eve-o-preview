using System;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// the update check as the settings window shows it. All of it is in the Preferences window (PreferencesForm): the setting, Check for
	// a newer version when EVE-O starts, whose value the main window keeps as it does the window's other three, and one line with what
	// the last check said, the link to the newer version and Check now as a second link. The About page has no room for it: its texts
	// already fill the page in the longer languages. The presenter runs the check (MainFormPresenter.UpdateCheck.cs)
	public partial class MainForm
	{
		// The setting's tooltip in English, for the Preferences window and the wizard
		internal const string CheckForUpdatesToolTip =
			"At each start EVE-O asks for one small file on GitHub (raw.githubusercontent.com) that holds the newest version number, and shows a notice when a newer version is out. Nothing about you, your PC or your characters is sent. Shown only in the first seconds after EVE-O starts; otherwise the next start tries again. Default: On";

		// The two links of the About page's line
		private const string UpdatePageLink = "page";
		private const string UpdateCheckNowLink = "check";

		private bool _checkForUpdates = true;
		private UpdateStatusKind _updateStatus = UpdateStatusKind.NotChecked;
		private string _updateName = string.Empty;

		public Action RunStarting { get; set; }
		public Action<bool> CheckForUpdatesChanged { get; set; }
		public Action UpdateCheckNowRequested { get; set; }
		public Action UpdatePageLinkActivated { get; set; }
		public Action<bool> WizardCheckForUpdatesChosen { get; set; }

		// Test seam: runs the notice in place of Show (null: shown). A test acts on the window, and nothing is shown
		internal Action<UpdateNoticeForm> UpdateNoticeRun = null;

		public bool CheckForUpdates
		{
			get => this._checkForUpdates;
			set
			{
				this._checkForUpdates = value;
				this._preferencesWindow?.ShowValues();
			}
		}

		// The Preferences window's box was ticked, or its reset menu put the default back: kept, shown and reported (the presenter saves it)
		internal void CheckForUpdatesEdited(bool value)
		{
			this.CheckForUpdates = value;
			this.CheckForUpdatesChanged?.Invoke(value);
		}

		public void SetUpdateStatus(UpdateStatusKind kind, string name)
		{
			this._updateStatus = kind;
			this._updateName = name ?? string.Empty;
			this._preferencesWindow?.ShowValues();
		}

		// A link of the Preferences window's update line was clicked: the newer version's page, or Check now
		internal void UpdateStatusLinkClicked(LinkLabel.Link link)
		{
			if (string.Equals(link?.LinkData as string, UpdateCheckNowLink, StringComparison.Ordinal))
			{
				this.UpdateCheckNowRequested?.Invoke();
			}
			else
			{
				this.UpdatePageLinkActivated?.Invoke();
			}
		}

		// The Preferences window's update lines in the window's language: what the last check said, and under it the links: the newer
		// version's name (its page) and Check now, which is left out while a check runs
		internal void FillUpdateStatus(Label statusLabel, LinkLabel linksLabel)
		{
			string status;
			switch (this._updateStatus)
			{
				case UpdateStatusKind.Checking:
					status = this.TabText("GeneralTabPage","UpdateStatus.Checking", "Checking for a newer version…");
					break;
				case UpdateStatusKind.Newer:
					const string template = "A newer version is out: {0}";
					status = LocalizationExtensions.Format(this.TabText("GeneralTabPage","UpdateStatus.Newer", template), template, this._updateName);
					break;
				case UpdateStatusKind.Newest:
					status = this.TabText("GeneralTabPage","UpdateStatus.Newest", "This is the newest version known.");
					break;
				case UpdateStatusKind.NoAnswer:
					status = this.TabText("GeneralTabPage","UpdateStatus.NoAnswer", "No version information could be read just now.");
					break;
				default:
					status = this.TabText("GeneralTabPage","UpdateStatus.NotChecked", "Not checked since EVE-O started.");
					break;
			}

			bool checking = this._updateStatus == UpdateStatusKind.Checking;
			string checkNow = this.TabText("GeneralTabPage","UpdateStatus.CheckNow", "Check now");
			statusLabel.Text = status;
			string name = ((this._updateStatus == UpdateStatusKind.Newer) && (this._updateName.Length > 0)) ? this._updateName : string.Empty;
			string links = name;
			if (!checking)
			{
				links = (name.Length > 0) ? name + "    " + checkNow : checkNow;
			}

			linksLabel.Text = links;
			linksLabel.Links.Clear();
			if (name.Length > 0)
			{
				linksLabel.Links.Add(0, name.Length, UpdatePageLink);
			}

			if (!checking)
			{
				linksLabel.Links.Add(links.Length - checkNow.Length, checkNow.Length, UpdateCheckNowLink);
			}
		}

		// The notice as ShowUpdateNotice shows it, in the look of the settings window's popups
		internal UpdateNoticeForm BuildUpdateNotice(string name, string why, Action<UpdateNoticeChoice> chosen)
		{
			UpdateNoticeForm notice = new UpdateNoticeForm(name, why, chosen);
			this.StyleSettingsPopup(notice);
			this.ThemeSettingsPopup(notice);
			return notice;
		}

		public void ShowUpdateNotice(string name, string why, Action<UpdateNoticeChoice> chosen)
		{
			UpdateNoticeForm notice = this.BuildUpdateNotice(name, why, chosen);
			if (this.UpdateNoticeRun != null)
			{
				this.UpdateNoticeRun(notice);
				return;
			}

			notice.Show();
		}
	}
}
