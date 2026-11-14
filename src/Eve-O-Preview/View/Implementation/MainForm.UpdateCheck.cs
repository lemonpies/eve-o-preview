using System;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// the About page's update row (Check for a newer version when EVE-O starts, what it sends, what the last check said with the link to
	// the newer version, Check now) and the start's notice window. The presenter runs the check (MainFormPresenter.UpdateCheck.cs); this
	// only shows it
	public partial class MainForm
	{
		private const string CheckForUpdatesCheckBoxName = "CheckForUpdatesCheckBox";
		private const string CheckForUpdatesHintLabelName = "CheckForUpdatesHintLabel";
		private const string UpdateStatusLabelName = "UpdateStatusLabel";
		private const string UpdateCheckNowButtonName = "UpdateCheckNowButton";

		private bool _checkForUpdates = true;
		// Above zero while the box is set from the value: its event then reports nothing
		private int _fillingUpdateRow;
		private UpdateStatusKind _updateStatus = UpdateStatusKind.NotChecked;
		private string _updateName = string.Empty;

		public Action RunStarting { get; set; }
		public Action<bool> CheckForUpdatesChanged { get; set; }
		public Action UpdateCheckNowRequested { get; set; }
		public Action UpdatePageLinkActivated { get; set; }
		public Action<bool> WizardCheckForUpdatesChosen { get; set; }

		// Test seam: runs the notice in place of Show (null: shown). A test acts on the window, and nothing is shown
		internal Action<UpdateNoticeForm> UpdateNoticeRun = null;

		internal CheckBox CheckForUpdatesCheckBox { get; private set; }
		internal Label CheckForUpdatesHintLabel { get; private set; }
		internal LinkLabel UpdateStatusLabel { get; private set; }
		internal Button UpdateCheckNowButton { get; private set; }

		public bool CheckForUpdates
		{
			get => this._checkForUpdates;
			set
			{
				this._checkForUpdates = value;
				this.FillCheckForUpdates();
			}
		}

		// The box was ticked, or its reset menu put the default back: kept, shown and reported (the presenter saves it)
		internal void CheckForUpdatesEdited(bool value)
		{
			this._checkForUpdates = value;
			this.FillCheckForUpdates();
			this.CheckForUpdatesChanged?.Invoke(value);
		}

		private void FillCheckForUpdates()
		{
			if ((this.CheckForUpdatesCheckBox == null) || (this.CheckForUpdatesCheckBox.Checked == this._checkForUpdates))
			{
				return;
			}

			this._fillingUpdateRow++;
			try
			{
				this.CheckForUpdatesCheckBox.Checked = this._checkForUpdates;
			}
			finally
			{
				this._fillingUpdateRow--;
			}
		}

		private void AddUpdateRow(Panel aboutPanel)
		{
			this.CheckForUpdatesCheckBox = new CheckBox
			{
				Name = CheckForUpdatesCheckBoxName,
				AutoSize = true,
				Margin = new Padding(4, 8, 4, 0),
				Checked = this._checkForUpdates
			};
			this.CheckForUpdatesCheckBox.CheckedChanged += (sender, e) =>
			{
				if (this._fillingUpdateRow == 0)
				{
					this.CheckForUpdatesEdited(this.CheckForUpdatesCheckBox.Checked);
				}
			};

			this.CheckForUpdatesHintLabel = new Label
			{
				Name = CheckForUpdatesHintLabelName,
				AutoSize = true,
				Padding = new Padding(9, 0, 9, 0),
				Margin = new Padding(4, 0, 4, 0)
			};
			this.UpdateStatusLabel = new LinkLabel
			{
				Name = UpdateStatusLabelName,
				AutoSize = true,
				Padding = new Padding(9, 4, 9, 0),
				Margin = new Padding(4, 0, 4, 0)
			};
			this.UpdateStatusLabel.LinkClicked += (sender, e) => this.UpdatePageLinkActivated?.Invoke();
			this.UpdateCheckNowButton = new Button
			{
				Name = UpdateCheckNowButtonName,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(4, 0, 4, 0)
			};
			this.UpdateCheckNowButton.Click += (sender, e) => this.UpdateCheckNowRequested?.Invoke();

			aboutPanel.Controls.Add(this.CheckForUpdatesCheckBox);
			aboutPanel.Controls.Add(this.CheckForUpdatesHintLabel);
			aboutPanel.Controls.Add(this.UpdateStatusLabel);
			aboutPanel.Controls.Add(this.UpdateCheckNowButton);
			// With the row the page can be longer than the window (the CCP notice ran past its bottom in zh-CN and de-DE): it scrolls
			aboutPanel.AutoScroll = true;
			this.RefreshUpdateTexts();
		}

		public void SetUpdateStatus(UpdateStatusKind kind, string name)
		{
			this._updateStatus = kind;
			this._updateName = name ?? string.Empty;
			this.RefreshUpdateStatus();
			this.UpdateAboutLayout();
		}

		// The row's texts in the window's language (at start and when the language changes)
		private void RefreshUpdateTexts()
		{
			if (this.CheckForUpdatesCheckBox == null)
			{
				return;
			}

			this.CheckForUpdatesCheckBox.Text = this.TabText(AboutPage, CheckForUpdatesCheckBoxName, "Check for a newer version when EVE-O starts");
			FormToolTips.For(this).SetToolTip(this.CheckForUpdatesCheckBox, this.TabText(AboutPage, CheckForUpdatesCheckBoxName + ".ToolTip",
				"At each start EVE-O asks for one small file on GitHub (raw.githubusercontent.com) that holds the newest version number, and shows a notice when a newer version is out. Nothing about you, your PC or your characters is sent. Shown only in the first seconds after EVE-O starts; otherwise the next start tries again. Default: On"));
			this.CheckForUpdatesHintLabel.Text = this.TabText(AboutPage, CheckForUpdatesHintLabelName, "Sends one request for a version number to raw.githubusercontent.com");
			this.UpdateCheckNowButton.Text = this.TabText(AboutPage, UpdateCheckNowButtonName, "Check now");
			this.RefreshUpdateStatus();
		}

		private void RefreshUpdateStatus()
		{
			if (this.UpdateStatusLabel == null)
			{
				return;
			}

			string text;
			switch (this._updateStatus)
			{
				case UpdateStatusKind.Checking:
					text = this.TabText(AboutPage, "UpdateStatus.Checking", "Checking for a newer version…");
					break;
				case UpdateStatusKind.Newer:
					const string template = "A newer version is out: {0}";
					text = LocalizationExtensions.Format(this.TabText(AboutPage, "UpdateStatus.Newer", template), template, this._updateName);
					break;
				case UpdateStatusKind.Newest:
					text = this.TabText(AboutPage, "UpdateStatus.Newest", "This is the newest version known.");
					break;
				case UpdateStatusKind.NoAnswer:
					text = this.TabText(AboutPage, "UpdateStatus.NoAnswer", "No version information could be read just now.");
					break;
				default:
					text = this.TabText(AboutPage, "UpdateStatus.NotChecked", "Not checked since EVE-O started.");
					break;
			}

			this.UpdateStatusLabel.Text = text;
			int at = (this._updateStatus == UpdateStatusKind.Newer) && (this._updateName.Length > 0) ? text.IndexOf(this._updateName, StringComparison.Ordinal) : -1;
			this.UpdateStatusLabel.LinkArea = (at >= 0) ? new LinkArea(at, this._updateName.Length) : new LinkArea(0, 0);
			this.UpdateCheckNowButton.Enabled = this._updateStatus != UpdateStatusKind.Checking;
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
