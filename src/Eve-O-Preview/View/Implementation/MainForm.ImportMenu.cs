using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// The import's view members kept from the old Profiles page: the Characters page and the setup wizard pick a file or a folder and
		// open the old Import menu here, the presenter asks whether to use an imported profile, and the import preview window is 's
		public bool PromptUseImportedProfile(string profileName)
		{
			string prompt = LocalizationExtensions.Format(
				this.TabText("ProfilesTabPage", "ImportUseNowPrompt", "Profile \"{0}\" was imported. Use it now?"),
				"Profile \"{0}\" was imported. Use it now?",
				profileName ?? "");
			return this.ShowConfirmDialog(
				prompt,
				this.TabText("ProfilesTabPage", "ImportUseNowTitle", "Profile imported"));
		}

		public string PromptImportPath()
		{
			using (OpenFileDialog dialog = new OpenFileDialog())
			{
				dialog.Title = this.TabText("ProfilesTabPage", "ImportTitle", "Import Configuration");
				dialog.Filter = "EVE-O Preview config (*.json)|*.json|EVE-X-Preview (*.json)|EVE-X-Preview.json|EVE MultiPreview (*.json)|EVE MultiPreview.json|EVE-APM Preview (*.ini)|*.ini|All files (*.*)|*.*";
				dialog.CheckFileExists = true;
				return (this.ShowCommonDialog(dialog) == DialogResult.OK) ? dialog.FileName : null;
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

		private void HandleImportButtonClick(Button importButton)
		{
			this.LastImportMenu?.Dispose();
			IReadOnlyList<Configuration.Import.DiscoveredConfigFile> files = this.DiscoveredImportFilesRequested?.Invoke();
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
			if (files != null && files.Count > 0)
			{
				foreach (Configuration.Import.DiscoveredConfigFile file in files)
				{
					string capturedPath = file.Path;
					ToolStripMenuItem item = new ToolStripMenuItem($"{file.Path} ({file.LastModified:yyyy-MM-dd HH:mm})");
					item.Click += (s, e) => this.RunAfterClick(() => this.ProfileImportRequested?.Invoke(capturedPath));
					menu.Items.Add(item);
				}
				menu.Items.Add(new ToolStripSeparator());
			}

			ToolStripMenuItem otherItem = new ToolStripMenuItem(this.TabText("ProfilesTabPage", "ImportOtherFile", "Other file..."));
			otherItem.Click += (s, e) => this.RunAfterClick(() =>
			{
				string path = this.PromptImportPath();
				if (!string.IsNullOrEmpty(path))
				{
					this.ProfileImportRequested?.Invoke(path);
				}
			});
			menu.Items.Add(otherItem);

			ToolStripMenuItem folderItem = new ToolStripMenuItem(this.TabText("ProfilesTabPage", "ImportOtherFolder", "Other folder..."));
			folderItem.Click += (s, e) => this.RunAfterClick(() =>
			{
				string folder = this.PromptImportFolder();
				if (!string.IsNullOrEmpty(folder))
				{
					this.ProfileImportRequested?.Invoke(folder);
				}
			});
			menu.Items.Add(folderItem);

			if (this.ImportMenuShow != null)
			{
				this.ImportMenuShow(menu, importButton);
				return;
			}

			menu.Show(importButton, new Point(0, importButton.Height));
		}

		public ProfileImportChoice PromptProfileImportPreview(Configuration.Import.ProfileImportReport report, string defaultName, Func<string, bool> isNameTaken)
		{
			using (ProfileImportDialog dialog = new ProfileImportDialog(report, defaultName, isNameTaken, this))
			{
				this.StyleSettingsPopup(dialog);
				this.ThemeSettingsPopup(dialog);
				return (this.ShowModalDialog(dialog) == DialogResult.OK) ? dialog.Choice : null;
			}
		}
	}
}
