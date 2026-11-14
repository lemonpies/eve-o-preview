using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Implementation;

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

		// Test seam: runs the debug mode reminder in place of Show (null: shown). A test acts on the window, and nothing is shown
		internal Action<DebugModeReminderForm> DebugModeReminderRun = null;

		// The debug mode reminder as ShowDebugModeReminder shows it, in the look of the settings window's popups. It says the size of
		// the log folder, which is what the choice is about
		internal DebugModeReminderForm BuildDebugModeReminder(int days, int sessions, long folderBytes, Action<DebugModeReminderChoice> chosen)
		{
			const string template = "Debug mode is still on. Over the last {0} days and {1} starts of EVE-O it has written diagnostic logs, which now take {2}.";
			string message = LocalizationExtensions.Format(DebugModeReminderForm.T("Message", template), template, days, sessions, this.SizeText(folderBytes));
			DebugModeReminderForm reminder = new DebugModeReminderForm(message, chosen);
			this.StyleSettingsPopup(reminder);
			this.ThemeSettingsPopup(reminder);
			return reminder;
		}

		// In the start's first seconds, beside the update notice (MainFormPresenter.UpdateCheck.cs, OnRunStarting)
		public void ShowDebugModeReminder(int days, int sessions, long folderBytes, Action<DebugModeReminderChoice> chosen)
		{
			DebugModeReminderForm reminder = this.BuildDebugModeReminder(days, sessions, folderBytes, chosen);
			if (this.DebugModeReminderRun != null)
			{
				this.DebugModeReminderRun(reminder);
				return;
			}

			reminder.Show();
		}

		// The reminder's window: of EVE-O's own like the update notice, shown without an owner and not modal, so nothing of the start
		// waits for it. Turn it off, Remind me later and Never remind me each close it and are reported once; the close box and Esc
		// are Remind me later, as the update notice's are Later
		internal sealed class DebugModeReminderForm : DialogBase
		{
			private readonly Action<DebugModeReminderChoice> _chosen;
			private bool _reported;

			public DebugModeReminderForm(string message, Action<DebugModeReminderChoice> chosen)
			{
				// DialogBase's constructor suspended the layout
				this._chosen = chosen;
				this.Name = "DebugModeReminderForm";
				this.StartPosition = FormStartPosition.CenterScreen;
				this.ShowInTaskbar = true;
				this.AutoSize = true;
				this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
				this.Padding = new Padding(this.LogicalToDeviceUnits(12));
				this.Text = DebugModeReminderForm.T("Title", "EVE-O debug mode is on");

				FlowLayoutPanel root = new FlowLayoutPanel
				{
					Name = "DebugModeReminderRoot",
					FlowDirection = FlowDirection.TopDown,
					WrapContents = false,
					AutoSize = true,
					AutoSizeMode = AutoSizeMode.GrowAndShrink,
					Margin = Padding.Empty
				};
				this.MessageLabel = new Label
				{
					Name = "DebugModeReminderMessageLabel",
					AutoSize = true,
					MaximumSize = new Size(this.LogicalToDeviceUnits(420), 0),
					Margin = new Padding(0, 0, 0, this.LogicalToDeviceUnits(6)),
					Text = message
				};
				Label hint = new Label
				{
					Name = "DebugModeReminderHintLabel",
					AutoSize = true,
					MaximumSize = new Size(this.LogicalToDeviceUnits(420), 0),
					Margin = new Padding(0, 0, 0, this.LogicalToDeviceUnits(12)),
					Text = DebugModeReminderForm.T("Hint", "The logs are for a bug report. The Profiles page shows the folder and can delete the logs.")
				};

				FlowLayoutPanel buttons = new FlowLayoutPanel
				{
					Name = "DebugModeReminderButtons",
					FlowDirection = FlowDirection.LeftToRight,
					WrapContents = false,
					AutoSize = true,
					AutoSizeMode = AutoSizeMode.GrowAndShrink,
					Margin = Padding.Empty
				};
				this.TurnOffButton = this.NewButton("DebugModeReminderTurnOffButton", DebugModeReminderForm.T("TurnOffButton", "Turn it off"), DebugModeReminderChoice.TurnOff);
				this.PostponeButton = this.NewButton("DebugModeReminderPostponeButton", DebugModeReminderForm.T("PostponeButton", "Remind me later"), DebugModeReminderChoice.Postpone);
				this.NeverButton = this.NewButton("DebugModeReminderNeverButton", DebugModeReminderForm.T("NeverButton", "Never remind me again"), DebugModeReminderChoice.NeverRemind);
				buttons.Controls.Add(this.TurnOffButton);
				buttons.Controls.Add(this.PostponeButton);
				buttons.Controls.Add(this.NeverButton);

				root.Controls.Add(this.MessageLabel);
				root.Controls.Add(hint);
				root.Controls.Add(buttons);
				this.Controls.Add(root);
				this.AcceptButton = this.TurnOffButton;
				this.CancelButton = this.PostponeButton;
				this.ResumeLayout(true);
			}

			public Label MessageLabel { get; }
			public Button TurnOffButton { get; }
			public Button PostponeButton { get; }
			public Button NeverButton { get; }

			internal static string T(string key, string fallback)
			{
				return LocalizationExtensions.GetString("DebugModeReminder." + key, fallback);
			}

			private Button NewButton(string name, string text, DebugModeReminderChoice choice)
			{
				Button button = new Button
				{
					Name = name,
					Text = text,
					AutoSize = true,
					AutoSizeMode = AutoSizeMode.GrowAndShrink,
					MinimumSize = new Size(this.LogicalToDeviceUnits(84), this.LogicalToDeviceUnits(26)),
					MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
					Margin = new Padding(0, 0, this.LogicalToDeviceUnits(8), 0)
				};
				button.Click += (sender, e) =>
				{
					this.Report(choice);
					this.Close();
				};
				return button;
			}

			// A button's choice, or Remind me later for the close box and Esc; only the first counts
			internal void Report(DebugModeReminderChoice choice)
			{
				if (this._reported)
				{
					return;
				}

				this._reported = true;
				this._chosen?.Invoke(choice);
			}

			protected override void OnFormClosed(FormClosedEventArgs e)
			{
				this.Report(DebugModeReminderChoice.Postpone);
				base.OnFormClosed(e);
			}
		}
	}
}
