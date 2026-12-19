using System;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// the update check as the settings window shows it: the Setup page's Check for updates box, whose value the main window keeps, and the
	// update row's line and button (Check now, or Open download page while a newer version is out; SetupPage.ShowUpdateStatus). The start's
	// two notices, the update notice and the debug mode reminder, are drawn dialogs of their own (SetupNotices), shown without an owner and
	// not modal, so nothing of the start waits for them. The presenter runs the check (MainFormPresenter.UpdateCheck.cs)
	public partial class MainForm
	{
		private bool _checkForUpdates = true;
		private UpdateStatusKind _updateStatus = UpdateStatusKind.NotChecked;
		private string _updateName = string.Empty;

		public Action RunStarting { get; set; }
		public Action<bool> CheckForUpdatesChanged { get; set; }
		public Action UpdateCheckNowRequested { get; set; }
		public Action UpdatePageLinkActivated { get; set; }

		// Test seams: run a notice in place of showing it (null: shown). A test acts on the notice's canvas, and nothing is shown
		internal Action<DialogWindow> UpdateNoticeRun = null;
		internal Action<DialogWindow> DebugModeReminderRun = null;

		public bool CheckForUpdates
		{
			get => this._checkForUpdates;
			set
			{
				this._checkForUpdates = value;
				this.ShowSetupValues();
			}
		}

		public void SetUpdateStatus(UpdateStatusKind kind, string name)
		{
			this._updateStatus = kind;
			this._updateName = name ?? string.Empty;
			this._setupView?.ShowUpdateStatus(this._updateStatus, this._updateName);
		}

		// The update row's button: Open download page while the row says a newer version is out, Check now otherwise
		private void UpdateButtonClicked()
		{
			if (this._setupView?.UpdateShown == UpdateStatusKind.Newer)
			{
				this.UpdatePageLinkActivated?.Invoke();
			}
			else
			{
				this.UpdateCheckNowRequested?.Invoke();
			}
		}

		public void ShowUpdateNotice(string name, string why, Action<UpdateNoticeChoice> chosen)
		{
			this.ShowStartNotice(SetupNotices.UpdateNotice(LocalizationExtensions.CurrentLanguage, name, why, chosen), this.UpdateNoticeRun);
		}

		// In the start's first seconds, beside the update notice (MainFormPresenter.UpdateCheck.cs, OnRunStarting)
		public void ShowDebugModeReminder(int days, int sessions, long folderBytes, Action<DebugModeReminderChoice> chosen)
		{
			this.ShowStartNotice(SetupNotices.DebugModeReminder(LocalizationExtensions.CurrentLanguage, days, sessions, folderBytes, chosen), this.DebugModeReminderRun);
		}

		// A start notice: in the test's hands under its seam, else shown on its own, centred on the screen and in the taskbar, and disposed
		// once it closes. On top of other windows as the settings window is (its TopMost), so it never opens hidden behind it
		private void ShowStartNotice(DialogWindow notice, Action<DialogWindow> run)
		{
			notice.TopMost = this.TopMost;
			if (run != null)
			{
				using (notice)
				{
					run(notice);
				}

				return;
			}

			notice.StartPosition = FormStartPosition.CenterScreen;
			notice.ShowInTaskbar = true;
			notice.FormClosed += (sender, e) => notice.Dispose();
			notice.Show();
		}
	}
}
