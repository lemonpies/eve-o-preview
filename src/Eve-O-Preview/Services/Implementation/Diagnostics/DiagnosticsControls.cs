using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Services.Diagnostics
{
	// The Profiles page's Collect diagnostics: its button sits in the Files and logs card's button row, after the snapshot's. One press
	// shows what will go into the zip (the file names and their total size, and that the logs and the profile hold character names), then
	// asks for a folder (the desktop is offered), writes the zip there and shows it in Explorer. Its line, the card's last, shares a row
	// with the tick box (the card's room is the profile list's): before a zip is made it says that nothing is sent, and after one which file
	// was written or what failed. The tick box leaves character names out of the profile. A class of its own because MainForm.Profiles.cs is
	// near the file size limit; the page places the controls. Nothing is sent anywhere: the zip is the only thing that leaves the program,
	// into a folder the player picked
	sealed class DiagnosticsControls
	{
		private const string Page = "ProfilesTabPage";
		private const string NoteEnglish = "Makes one zip of the logs, profile and settings to attach to a report. Nothing is sent.";
		private const string TitleEnglish = "Collect diagnostics";
		private const string HeadEnglish = "These files will go into the zip ({0} files, {1} in all):";
		private const string TailEnglish = "The logs and the profile hold character names, window titles and labels. Nothing is sent anywhere: you attach the zip yourself. Choose a folder for it?";
		private const string LeftOutEnglish = "The profile has its character names left out; the logs keep theirs.";
		private const string FolderEnglish = "Choose the folder for the diagnostics zip";
		private const string WrittenEnglish = "Diagnostics zip written: {0}. Nothing was sent: attach it where you choose.";
		private const string NotWrittenEnglish = "No diagnostics zip was written: {0}";

		// The app settings file's name, as ConfigurationStorage names it (DiagnosticsControlsTests keeps the two the same)
		internal const string AppSettingsFileName = "EVE-O-Preview.app-settings";

		private readonly MainForm _form;
		private readonly Func<string> _profilesDirectory;
		private readonly Func<string> _profileName;
		private readonly Func<string> _appSettingsDirectory;
		private readonly Func<IReadOnlyList<string>> _clientTitles;

		public DiagnosticsControls(MainForm form, Func<string> profilesDirectory, Func<string> profileName, Func<string> appSettingsDirectory,
			Func<IReadOnlyList<string>> clientTitles)
		{
			this._form = form;
			this._profilesDirectory = profilesDirectory;
			this._profileName = profileName;
			this._appSettingsDirectory = appSettingsDirectory;
			this._clientTitles = clientTitles;
			this.RevealFile = this.RevealInExplorer;

			this.Button = new Button
			{
				Name = "CollectDiagnosticsButton",
				Text = form.TabText(DiagnosticsControls.Page, "CollectDiagnosticsButton", "Collect diagnostics"),
				Width = form.LogicalToDeviceUnits(125),
				Height = form.LogicalToDeviceUnits(26),
				Margin = new Padding(0, 0, 6, 0)
			};
			form.KeepButtonWide(this.Button, form.LogicalToDeviceUnits(125));
			this.Button.Click += (sender, e) => this.Collect(this.CurrentInputs());

			this.LeaveNamesOut = new CheckBox
			{
				Name = "DiagnosticsLeaveNamesOutCheckBox",
				Text = form.TabText(DiagnosticsControls.Page, "DiagnosticsLeaveNamesOutCheckBox", "Leave character names out of the profile"),
				AutoSize = true,
				Margin = new Padding(0, 1, 12, 0)
			};

			this.Row = new FlowLayoutPanel
			{
				Name = "DiagnosticsRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, 3, 0, 3)
			};

			// Wraps within the room the tick box leaves in the card at the minimum window, so the row stays the card's width
			this.Note = new Label
			{
				Name = "DiagnosticsNoteLabel",
				Text = form.TabText(DiagnosticsControls.Page, "DiagnosticsNoteLabel", DiagnosticsControls.NoteEnglish),
				AutoSize = true,
				MaximumSize = new Size(form.LogicalToDeviceUnits(310), 0),
				Margin = new Padding(0, 3, 0, 0)
			};

			this.Row.Controls.Add(this.LeaveNamesOut);
			this.Row.Controls.Add(this.Note);
		}

		public Button Button { get; }
		public CheckBox LeaveNamesOut { get; }
		public FlowLayoutPanel Row { get; }
		public Label Note { get; }

		// Shows the zip in Explorer, selected; a test gives its own so no window opens
		internal Action<string> RevealFile { get; set; }

		// The button's work, for the files and settings given (a test gives its own): the zip's path, or null when none was written (the
		// player said no, or the note says what failed)
		internal string Collect(DiagnosticsZipInputs inputs)
		{
			DiagnosticsZipPlan plan = DiagnosticsZip.Plan(inputs, out string error);
			if (plan == null)
			{
				this.ShowNotWritten(error);
				return null;
			}

			string title = this._form.TabText(DiagnosticsControls.Page, "DiagnosticsConfirmTitle", DiagnosticsControls.TitleEnglish);
			if (!this._form.ShowConfirmDialog(this.PreviewText(plan, inputs.LeaveNamesOut), title))
			{
				return null;
			}

			string folder = this.AskFolder();
			if (folder == null)
			{
				return null;
			}

			string path = DiagnosticsZip.Write(plan, folder, plan.Facts.Version, DateTime.Now, out error);
			if (path == null)
			{
				this.ShowNotWritten(error);
				return null;
			}

			this.Note.Text = LocalizationExtensions.Format(this._form.TabText(DiagnosticsControls.Page, "DiagnosticsWritten", DiagnosticsControls.WrittenEnglish),
				DiagnosticsControls.WrittenEnglish, Path.GetFileName(path));
			this.RevealFile(path);
			return path;
		}

		// What the player sees before anything is written: every file name of the zip with its size, the total, and what the files hold
		internal string PreviewText(DiagnosticsZipPlan plan, bool leaveNamesOut)
		{
			string head = this._form.TabText(DiagnosticsControls.Page, "DiagnosticsConfirmHead", DiagnosticsControls.HeadEnglish);
			var text = new StringBuilder();
			text.AppendLine(LocalizationExtensions.Format(head, DiagnosticsControls.HeadEnglish, plan.Entries.Count, this._form.SizeText(plan.TotalBytes)));
			foreach (DiagnosticsZipEntry entry in plan.Entries)
			{
				text.AppendLine(DiagnosticsControls.ListIndent + entry.Name + "  (" + this._form.SizeText(entry.Length) + ")");
			}

			text.AppendLine();
			if (leaveNamesOut)
			{
				text.AppendLine(this._form.TabText(DiagnosticsControls.Page, "DiagnosticsConfirmLeftOut", DiagnosticsControls.LeftOutEnglish));
			}

			text.Append(this._form.TabText(DiagnosticsControls.Page, "DiagnosticsConfirmTail", DiagnosticsControls.TailEnglish));
			return text.ToString();
		}

		// The start of each file's line in the preview (a test counts the lines that start with it)
		internal const string ListIndent = "  ";

		private DiagnosticsZipInputs CurrentInputs()
		{
			string profilesDirectory = this._profilesDirectory() ?? string.Empty;
			string appSettingsDirectory = this._appSettingsDirectory() ?? string.Empty;
			return new DiagnosticsZipInputs
			{
				LogsFolder = CsvLog.Folder,
				CrashDumpPaths = ExceptionHandler.DumpFolders().Select(folder => Path.Combine(folder.Folder, ExceptionHandler.EXCEPTION_DUMP_FILE_NAME)).ToList(),
				ProfilePath = Path.Combine(profilesDirectory, (this._profileName() ?? string.Empty) + ConfigurationStorage.PROFILE_FILE_EXTENSION),
				AppSettingsPath = Path.Combine(appSettingsDirectory, DiagnosticsControls.AppSettingsFileName),
				DebugModeOn = CsvLog.IsDebugModeOn(),
				LeaveNamesOut = this.LeaveNamesOut.Checked,
				ClientTitles = this._clientTitles?.Invoke() ?? Array.Empty<string>(),
				Facts = DiagnosticsAbout.Current()
			};
		}

		// The folder the player picks, the desktop offered first; null when they cancel
		private string AskFolder()
		{
			using (var dialog = new FolderBrowserDialog())
			{
				dialog.Description = this._form.TabText(DiagnosticsControls.Page, "DiagnosticsFolderPrompt", DiagnosticsControls.FolderEnglish);
				dialog.UseDescriptionForTitle = true;
				dialog.SelectedPath = DiagnosticsControls.OfferedFolder();
				return (this._form.ShowCommonDialog(dialog) == DialogResult.OK) ? dialog.SelectedPath : null;
			}
		}

		// The folder the dialog starts in: the desktop
		internal static string OfferedFolder()
		{
			return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
		}

		private void ShowNotWritten(string error)
		{
			this.Note.Text = LocalizationExtensions.Format(this._form.TabText(DiagnosticsControls.Page, "DiagnosticsNotWritten", DiagnosticsControls.NotWrittenEnglish),
				DiagnosticsControls.NotWrittenEnglish, error);
		}

		private void RevealInExplorer(string path)
		{
			try
			{
				Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true });
			}
			// Explorer disabled or missing (a locked-down PC, a Wine prefix without it): the zip is made, and the line names it
			catch (Exception)
			{
			}
		}
	}
}
