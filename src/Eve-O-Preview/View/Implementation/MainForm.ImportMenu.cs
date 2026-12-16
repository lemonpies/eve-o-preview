using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// The import's view members kept from the old Profiles page: the Characters page and the setup wizard pick a file or a folder here,
		// the old Setup page's Import configuration... opens the drawn Import... menu's two rows, and the Import Configuration window opens
		// here

		// 06-1: one profile was imported; Yes (primary) activates it. The drawn question (README section 6) with its approved rows
		public bool PromptUseImportedProfile(string profileName)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			return EngineMessages.Show(EngineMessages.BuildQuestion(ProfilesPage.Row("3d31a78d34", language),
				ProfilesPage.Row("760e1f1102", language, profileName ?? string.Empty), ProfilesPage.Row("5397e0583f", language),
				ProfilesPage.Row("816c52fd2b", language), false, Windowless.IconName.MenuProfiles), this) == DialogResult.Yes;
		}

		public string PromptImportPath()
		{
			return this.PromptImportPathOver(null);
		}

		// Windows' open dialog for a configuration file, over a window (null: as ShowCommonDialog picks it); the Import cycle groups window's
		// Browse… opens it over itself
		private string PromptImportPathOver(IWin32Window owner)
		{
			using (OpenFileDialog dialog = new OpenFileDialog())
			{
				dialog.Title = this.TabText("ProfilesTabPage", "ImportTitle", "Import Configuration");
				dialog.Filter = "EVE-O Preview config (*.json)|*.json|EVE-X-Preview (*.json)|EVE-X-Preview.json|EVE MultiPreview (*.json)|EVE MultiPreview.json|EVE-APM Preview (*.ini)|*.ini|All files (*.*)|*.*";
				dialog.CheckFileExists = true;
				return (this.ShowCommonDialog(dialog, owner) == DialogResult.OK) ? dialog.FileName : null;
			}
		}

		public string PromptImportFolder()
		{
			using (FolderBrowserDialog dialog = new FolderBrowserDialog())
			{
				dialog.Description = this.TabText("ProfilesTabPage", "ImportFolderTitle", "Select a folder containing profiles (such as an EVE-APM profiles folder)");
				return (this.ShowCommonDialog(dialog) == DialogResult.OK) ? dialog.SelectedPath : null;
			}
		}

		internal ContextMenuStrip LastImportMenu { get; private set; }

		// Test seam: shows the import menu in place of ContextMenuStrip.Show (null: shown under the button), so a test can open the menu of
		// the Profiles page's Import button or of the Setup page's Import configuration button and no window is shown
		internal Action<ContextMenuStrip, Button> ImportMenuShow = null;

		// The old Setup page's Import configuration... (06 BM1): the Profiles page's Import... menu, its two drawn rows (Import from config
		// file, Import automatically) with the same actions (ImportRowChosen)
		private void HandleImportButtonClick(Button importButton)
		{
			this.LastImportMenu?.Dispose();
			ContextMenuStrip menu = new ContextMenuStrip();
			this.LastImportMenu = menu;
			menu.Closed += (s, e) =>
			{
				if (System.Threading.SynchronizationContext.Current != null)
				{
					System.Threading.SynchronizationContext.Current.Post(_ => menu.Dispose(), null);
				}
				else
				{
					menu.Dispose();
				}
			};
			string language = LocalizationExtensions.CurrentLanguage;
			string[] rows = { ProfilesPage.Row("878cee4006", language), ProfilesPage.Row("1607416b55", language) };
			for (int row = 0; row < rows.Length; row++)
			{
				int chosen = row;
				ToolStripMenuItem item = new ToolStripMenuItem(rows[row]);
				item.Click += (s, e) => this.ImportRowChosen(chosen);
				menu.Items.Add(item);
			}

			if (this.ImportMenuShow != null)
			{
				this.ImportMenuShow(menu, importButton);
				return;
			}

			menu.Show(importButton, new Point(0, importButton.Height));
		}

		// The import sources "Import automatically" found when there are several (06 B21, IP60), while its import runs; null otherwise
		private IReadOnlyList<DiscoveredConfigFile> _importSources;

		// The file picked in the Import Configuration window's Source drop-down (IP62), read once the window has closed, and the section
		// switches it had, which the window read from that file starts with
		private string _pickedImportSource;
		private ISet<ProfileImportSection> _carriedImportSections;

		// The Import Configuration window (06-profiles-import-preview): the drawn dialog over the window it opens over (the wizard while it
		// is up), its answer the player's choice after Import, null after Cancel, Esc, the "×" or another file picked
		public ProfileImportChoice PromptProfileImportPreview(ProfileImportReport report, string defaultName, Func<string, bool> isNameTaken)
		{
			ProfilesImportPreviewWindow window = ProfilesImportPreviewWindow.Open(LocalizationExtensions.CurrentLanguage);
			using (window.Dialog)
			{
				window.Fill(report, defaultName, isNameTaken, this._importSources, this._carriedImportSections);
				window.SourcePicked = path =>
				{
					this._pickedImportSource = path;
					this._carriedImportSections = window.EnabledSections;
					window.Dialog.Close();
				};
				window.SaveReportClicked = () => this.RunAfterClick(() =>
				{
					if (!window.Dialog.IsDisposed)
					{
						this.SaveImportReport(window);
					}
				});
				return window.Dialog.ShowOver(this.ModalWindowToOpenOver(null) ?? this) == DialogResult.OK ? window.Choice : null;
			}
		}

		// Save report… (IP71-IP73): Windows' save dialog with the approved title and file-type list, the report in the window's language, and
		// the approved message after it
		private void SaveImportReport(ProfilesImportPreviewWindow window)
		{
			string language = window.Language;
			string path;
			using (SaveFileDialog dialog = new SaveFileDialog())
			{
				dialog.Title = ProfilesPage.Row("d54bdd0214", language);
				dialog.Filter = ProfilesPage.Row("509b2e235f", language);
				// A file name, unchanged in every language (sync 8 english.md section 3)
				dialog.FileName = "profile-import-report.txt";
				path = (this.ShowCommonDialog(dialog, window.Dialog) == DialogResult.OK) ? dialog.FileName : null;
			}

			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			bool saved;
			try
			{
				File.WriteAllText(path, window.ReportText(DateTime.Now));
				saved = true;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) // The file can't be written there: the Not Saved message says so
			{
				saved = false;
			}

			EngineMessages.Show(EngineMessages.BuildMessage(ProfilesPage.Row(saved ? "bd5ca38a7e" : "43d3e2016d", language),
				ProfilesPage.Row(saved ? "e6747c4cc8" : "0703d55e04", language, path), ProfilesPage.Row("9ce3bd4224", language), Windowless.IconName.MenuProfiles),
				window.Dialog);
		}

		// Import automatically (06 B21): none found is the drawn No Configuration Found; one file opens the window on it (IP63); several open it
		// on the newest with the others in its Source drop-down (IP60), and a file picked there opens the window again on that file (IP62)
		private void ImportAutomatically()
		{
			IReadOnlyList<DiscoveredConfigFile> found = this.DiscoveredImportFilesRequested?.Invoke() ?? Array.Empty<DiscoveredConfigFile>();
			if (found.Count == 0)
			{
				this.AskQuestion(ProfilesImportPreviewWindow.NoConfigurationFoundDialog(LocalizationExtensions.CurrentLanguage));
				return;
			}

			this._importSources = found.Count > 1 ? found : null;
			this._carriedImportSections = null;
			try
			{
				string path = found.OrderByDescending(file => file.LastModified).First().Path;
				while (!string.IsNullOrEmpty(path))
				{
					this._pickedImportSource = null;
					this.ProfileImportRequested?.Invoke(path);
					path = this._pickedImportSource;
				}
			}
			finally
			{
				this._importSources = null;
				this._carriedImportSections = null;
				this._pickedImportSource = null;
			}
		}
	}
}
