using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Diagnostics;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The Setup page's EVE-BridgeView files and logs window (07's 2a, SetupFilesAndLogsWindow) seen from the main window: the storage folders
	// and debug mode as the presenter last gave them, kept here for the page's summary and for the window while it is open; the folder buttons,
	// Delete the logs (asked first, 07's drawn delete question), Write a snapshot and Collect diagnostics (its question with the zip's files,
	// then Windows' folder picker from the desktop, the zip, Explorer showing it). The window is made when its button is clicked and disposed
	// when it closes; nothing of it exists while it is closed
	public partial class MainForm : IDebugModeView
	{
		// 07's drawn delete question (dialog-delete-existing-settings of 07-setup-wizard-states), with the logs' approved rows: its title, its
		// text, the red Delete and Cancel (CancelRow, MainForm.CharactersDialogs.cs); and the message after a delete that left files (its title, the count's text and its one-file twin)
		private const string SetupWizardStatesRecord = "07-setup-wizard-states";
		private const string DeleteQuestionView = "dialog-delete-existing-settings";
		private const string DeleteLogsTitleRow = "8aa23cec35";
		private const string DeleteLogsTextRow = "2c1c1f669b";
		private const string DeleteRow = "f6fdbe48dc";
		private const string LogsNotDeletedTitleRow = "d9ab3a3abc";
		private const string LogsNotDeletedRow = "3a3de5d4ef";
		private const string LogNotDeletedRow = "fce6d73228";
		private const string OkRow = "9ce3bd4224";
		// The title of Windows' folder picker for the zip
		private const string ZipFolderRow = "34b9e46141";

		private string _profilesDirectory;
		private string _appSettingsDirectory;
		private StorageLocationSource _storageSource;
		private bool _debugModeOn;
		private string _logFolder = string.Empty;
		private int _logFiles;
		private long _logFolderBytes;
		// The open window, or null
		private SetupFilesAndLogsWindow _filesAndLogsWindow;
		// A theme picked while the window was open asked for the main window to be recreated, which waits for it to close
		private bool _recreateAfterFilesAndLogs;

		public Action OpenProfilesFolderRequested { get; set; }
		public Action OpenLogFolderRequested { get; set; }
		public Action<bool> DebugModeChanged { get; set; }
		public Action DeleteLogsRequested { get; set; }
		public Action DebugModeCardShown { get; set; }
		public Func<IReadOnlyList<string>> DiagnosticsClientTitles { get; set; }

		/// <summary>The open window, or null (test seam).</summary>
		internal SetupFilesAndLogsWindow FilesAndLogsWindow => this._filesAndLogsWindow;

		/// <summary>Shows a zip in Explorer, selected; a test gives its own so no window opens (test seam).</summary>
		internal Action<string> RevealFile { get; set; } = DiagnosticsCollect.RevealInExplorer;

		/// <summary>Runs the reading and scrubbing of the zip's files off the UI thread; a test runs it at once or holds it (test seam).</summary>
		internal Func<Func<(DiagnosticsZipPlan Plan, string Error)>, Task<(DiagnosticsZipPlan Plan, string Error)>> DiagnosticsPlanRunner { get; set; } = work => Task.Run(work);

		// The files and logs window a Collect diagnostics is under way for, from its click until the zip is written or refused: another click there does nothing
		private SetupFilesAndLogsWindow _collecting;

		/// <summary>The window as its button makes it: built in the window's language, filled and wired; shown by ShowFilesAndLogsWindow.</summary>
		internal SetupFilesAndLogsWindow BuildFilesAndLogsWindow()
		{
			SetupFilesAndLogsWindow window = SetupFilesAndLogsWindow.Open(LocalizationExtensions.CurrentLanguage);
			this._filesAndLogsWindow = window;
			window.Dialog.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._filesAndLogsWindow, window))
				{
					this._filesAndLogsWindow = null;
				}

				this.RecreateIfWaiting();
			};
			window.OpenFolderClicked = () => this.OpenProfilesFolderRequested?.Invoke();
			window.OpenLogFolderClicked = () => this.OpenLogFolderRequested?.Invoke();
			window.DebugModeChanged = on => this.DebugModeChanged?.Invoke(on);
			window.DeleteLogsClicked = () => this.RunAfterClick(this.AskDeleteLogs);
			window.WriteSnapshotClicked = () => this.WriteSnapshot(CsvLog.Folder, StateSnapshotFile.DisplayList());
			window.CollectClicked = () => this.RunAfterClick(this.CollectFromWindow);
			window.ShowStorage(this._profilesDirectory, this._appSettingsDirectory, this._storageSource);
			window.ShowDebugMode(this._debugModeOn, this._logFolder, this._logFiles, this._logFolderBytes);
			// The folder's size is read again whenever the window is made, so a player sees what has built up since
			this.DebugModeCardShown?.Invoke();
			return window;
		}

		// The page's EVE-BridgeView files and logs… button was clicked (or the search chose a setting of the window): the window, modal over
		// the settings window until it is closed. focusElement: the element to focus, or null
		internal void ShowFilesAndLogsWindow(string focusElement = null)
		{
			if (this._filesAndLogsWindow != null)
			{
				return;
			}

			SetupFilesAndLogsWindow window = this.BuildFilesAndLogsWindow();
			using (window.Dialog)
			{
				if (focusElement != null)
				{
					// the hit's mark shows, as a focus the keyboard moved
					window.Dialog.DialogCanvas.KeyboardUsed();
					window.FocusSearchHit(focusElement);
				}

				window.Dialog.ShowOver(this.ModalWindowToOpenOver(null) ?? this);
			}
		}

		public void SetStorageDetails(string profilesDirectory, string appSettingsDirectory, StorageLocationSource storageSource)
		{
			this._profilesDirectory = profilesDirectory;
			this._appSettingsDirectory = appSettingsDirectory;
			this._storageSource = storageSource;
			this._filesAndLogsWindow?.ShowStorage(profilesDirectory, appSettingsDirectory, storageSource);
			this._setupView?.ShowStorage(storageSource);
		}

		// Shown by the presenter: the setting, the folder and what it holds now; kept for the page and the window while it is closed
		public void SetDebugMode(bool on, string folder, int logFiles, long folderBytes)
		{
			this._debugModeOn = on;
			this._logFolder = folder ?? string.Empty;
			this._logFiles = logFiles;
			this._logFolderBytes = folderBytes;
			this._filesAndLogsWindow?.ShowDebugMode(on, this._logFolder, logFiles, folderBytes);
			this._setupView?.ShowDebugMode(on, logFiles, folderBytes);
		}

		// Delete the logs asked first (S37): 07's drawn critical question; Delete hands the delete to the presenter
		private void AskDeleteLogs()
		{
			string language = LocalizationExtensions.CurrentLanguage;
			DialogFromData question = DialogFromData.CriticalQuestion(MainForm.SetupWizardStatesData.View(DeleteQuestionView), language, ProfilesPage.Row(DeleteLogsTitleRow, language),
				ProfilesPage.Row(DeleteLogsTextRow, language), ProfilesPage.Row(DeleteRow, language), ProfilesPage.Row(CancelRow, language),
				SetupWizardStatesRecord + "/" + DeleteQuestionView);
			bool delete;
			using (question.Dialog)
			{
				delete = question.Dialog.ShowOver((IWin32Window)this._filesAndLogsWindow?.Dialog ?? this) == DialogResult.OK;
			}

			if (delete)
			{
				this.DeleteLogsRequested?.Invoke();
			}
		}

		// The delete left files another program holds open (M4): the drawn message, OK only, the count's one-file twin for one
		public void ShowLogsNotDeleted(int left)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			string count = left.ToString(System.Globalization.CultureInfo.GetCultureInfo(language));
			EngineMessages.Show(EngineMessages.BuildMessage(ProfilesPage.Row(LogsNotDeletedTitleRow, language), ProfilesPage.Row(left == 1 ? LogNotDeletedRow : LogsNotDeletedRow, language, count),
				ProfilesPage.Row(OkRow, language), Windowless.IconName.MenuSetup), (IWin32Window)this._filesAndLogsWindow?.Dialog ?? this);
		}

		// Write a snapshot, into folder with the display list given (a test gives its own): the window's line says what came of it. The
		// file's path, or null when none was written
		internal string WriteSnapshot(string folder, IEnumerable<SnapshotMonitor> monitors)
		{
			string path = StateSnapshotFile.Write(folder, monitors, this._activeProfileName, out string error);
			this._filesAndLogsWindow?.ShowSnapshotResult(path, error);
			return path;
		}

		// The window's Collect diagnostics: what the zip is made from is taken here, on the UI thread. A click while one is under way for this
		// window is dropped, also one that waited in the message queue behind it
		private async void CollectFromWindow()
		{
			SetupFilesAndLogsWindow window = this._filesAndLogsWindow;
			if ((window == null) || ReferenceEquals(this._collecting, window))
			{
				return;
			}

			this._collecting = window;
			try
			{
				await this.CollectDiagnostics(this.DiagnosticsInputs());
			}
			finally
			{
				if (ReferenceEquals(this._collecting, window))
				{
					this._collecting = null;
				}
			}
		}

		// Collect diagnostics, for the files and settings given (a test gives its own): the files read and the names taken out of them on a
		// worker, as full logs take seconds and the hotkeys, switching and previews run on this thread; then, back on it, the zip's question
		// with its files, the folder (the desktop offered first), the zip written there and shown in Explorer; the window's line says which
		// file was written or what failed. The zip's path, or null when none was written (the player said no, closed or hid the
		// window meanwhile, or the line says what failed)
		internal async Task<string> CollectDiagnostics(DiagnosticsZipInputs inputs)
		{
			SetupFilesAndLogsWindow window = this._filesAndLogsWindow;
			bool wasVisible = this.Visible;
			(DiagnosticsZipPlan plan, string error) = await this.DiagnosticsPlanRunner(() =>
			{
				DiagnosticsZipPlan made = DiagnosticsZip.Plan(inputs, out string why);
				return (made, why);
			});
			// Closed or hidden while the files were read: no question comes up over what the player does now
			if (this.IsDisposed || !ReferenceEquals(this._filesAndLogsWindow, window) || (wasVisible && !this.Visible))
			{
				return null;
			}

			if (plan == null)
			{
				this._filesAndLogsWindow?.ShowZipResult(null, error);
				return null;
			}

			IWin32Window owner = (IWin32Window)this._filesAndLogsWindow?.Dialog ?? this;
			SetupCollectDiagnosticsWindow question = SetupCollectDiagnosticsWindow.Open(LocalizationExtensions.CurrentLanguage);
			using (question.Dialog)
			{
				question.ShowFiles(plan.Entries.Select(entry => (entry.Name, entry.Length)).ToList(), plan.TotalBytes, inputs.LeaveNamesOut);
				question.Dialog.ShowOver(owner);
				if (!question.Collect)
				{
					return null;
				}
			}

			string folder = this.AskZipFolder(owner);
			if (folder == null)
			{
				return null;
			}

			string path = DiagnosticsZip.Write(plan, folder, plan.Facts.Version, DateTime.Now, out error);
			this._filesAndLogsWindow?.ShowZipResult(path, error);
			if (path != null)
			{
				this.RevealFile?.Invoke(path);
			}

			return path;
		}

		// The zip's inputs now: the active profile's file, the app settings, the window's "Leave character names and window titles out" box (ticked
		// as it opens) and the clients and windows whose names go
		private DiagnosticsZipInputs DiagnosticsInputs()
		{
			bool leaveNamesOut = this._filesAndLogsWindow?.LeaveNamesOut ?? true;
			return DiagnosticsCollect.Inputs(this._profilesDirectory, this._activeProfileName, this._appSettingsDirectory, leaveNamesOut,
				leaveNamesOut ? this.DiagnosticsClientTitles?.Invoke() : null);
		}

		// Windows' own folder picker (README section 6), titled with the approved row, the desktop offered first; null when cancelled
		private string AskZipFolder(IWin32Window owner)
		{
			using (FolderBrowserDialog dialog = new FolderBrowserDialog())
			{
				dialog.Description = ProfilesPage.Row(ZipFolderRow, LocalizationExtensions.CurrentLanguage);
				dialog.UseDescriptionForTitle = true;
				dialog.SelectedPath = DiagnosticsCollect.OfferedFolder();
				return (this.ShowCommonDialog(dialog, owner) == DialogResult.OK) ? dialog.SelectedPath : null;
			}
		}

		// True while the files and logs window is open (owned by this window): the recreation of the main window (a theme was picked from the
		// tray) is then done when it has closed
		private bool DeferRecreateWhileFilesAndLogsOpen()
		{
			if (this._filesAndLogsWindow == null)
			{
				return false;
			}

			this._recreateAfterFilesAndLogs = true;
			return true;
		}

		// The files and logs window has closed: the recreation a theme pick left waiting is done on the next turn of the message loop and not
		// inside the window's disposal, which also happens when the main window itself closes (a recreation then would give a window that is
		// going away a new handle)
		private void RecreateIfWaiting()
		{
			if (!this._recreateAfterFilesAndLogs || this._filesAndLogsWindow != null)
			{
				return;
			}

			this._recreateAfterFilesAndLogs = false;
			Action recreate = () =>
			{
				if (!this.IsDisposed)
				{
					this.RecreateWindow();
				}
			};
			if (this.IsHandleCreated)
			{
				this.BeginInvoke(recreate);
			}
			else
			{
				// No handle: no message loop to wait for, and nothing is closing through one
				recreate();
			}
		}

		public void OpenFolder(string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			try
			{
				if (Directory.Exists(path))
				{
					Process.Start(new ProcessStartInfo
					{
						FileName = path,
						UseShellExecute = true
					});
				}
			}
			catch (Exception)
			{
				// Ignore failure to open folder in explorer (e.g. headless or explorer disabled)
			}
		}

		// 07-setup-wizard-states' record (its delete question), shared by every reader (LayoutData.Load)
		private static Windowless.Layout.LayoutData SetupWizardStatesData => Windowless.Layout.LayoutData.Load(SetupWizardStatesRecord);
	}
}
