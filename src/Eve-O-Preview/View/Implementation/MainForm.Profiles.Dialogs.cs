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
		// the Profiles page's dialogs are the mock-up's (05-profiles.md "Dialogs", MockupDialog). Their texts: the title, the prompt line
		// (null: none) and the placeholder (null: none) of New, Duplicate and Rename, the title and the question of Reset and Delete
		internal (string Title, string Prompt, string Placeholder) NewProfileDialogTexts()
		{
			return (this.TabText("ProfilesTabPage", "NewProfileTitle", "New Profile"), null,
				this.TabText("ProfilesTabPage", "NewProfilePlaceholder", "Enter profile name…"));
		}

		internal (string Title, string Prompt, string Placeholder) DuplicateProfileDialogTexts()
		{
			return (this.TabText("ProfilesTabPage", "DuplicateProfileTitle", "Duplicate Profile"), null,
				this.TabText("ProfilesTabPage", "CopyNamePlaceholder", "Enter copy name…"));
		}

		internal (string Title, string Prompt, string Placeholder) RenameProfileDialogTexts()
		{
			return (this.TabText("ProfilesTabPage", "RenameProfileTitle", "Rename Profile"), this.TabText("ProfilesTabPage", "RenameProfilePrompt", "New profile name:"), null);
		}

		internal (string Title, string Message) ResetProfileDialogTexts(string profileName)
		{
			string message = LocalizationExtensions.Format(
				this.TabText("ProfilesTabPage", "ResetPrompt", "Reset profile “{0}” to default settings? This cannot be undone."),
				"Reset profile “{0}” to default settings? This cannot be undone.",
				profileName ?? "");
			return (this.TabText("ProfilesTabPage", "ResetTitle", "Reset to Defaults"), message);
		}

		internal (string Title, string Message) DeleteProfileDialogTexts(string profileName)
		{
			string message = LocalizationExtensions.Format(
				this.TabText("ProfilesTabPage", "DeletePrompt", "Delete profile \"{0}\"? This cannot be undone."),
				"Delete profile \"{0}\"? This cannot be undone.",
				profileName ?? "");
			return (this.TabText("ProfilesTabPage", "DeleteTitle", "Delete Profile"), message);
		}

		public string PromptForProfileName()
		{
			(string title, string prompt, string placeholder) = this.NewProfileDialogTexts();
			return this.ShowMockupTextInputDialog(prompt, title, "", placeholder);
		}

		// The dialog asks for the copy's name only: its title and placeholder say what it is, not which profile it copies (05-profiles.md,
		// owner decision 3); the presenter copies the profile it names
		public string PromptForProfileDuplicate(string activeName)
		{
			(string title, string prompt, string placeholder) = this.DuplicateProfileDialogTexts();
			return this.ShowMockupTextInputDialog(prompt, title, "", placeholder);
		}

		public string PromptForProfileRename(string currentName)
		{
			(string title, string prompt, string placeholder) = this.RenameProfileDialogTexts();
			return this.ShowMockupTextInputDialog(prompt, title, currentName ?? "", placeholder);
		}

		public void SelectProfileInList(string name)
		{
			if (this._profilesList != null && !string.IsNullOrEmpty(name))
			{
				this._profilesList.SelectedItem = name;
			}
		}

		public void SetProfileHotkey(string profileName, Keys hotkey)
		{
			if (string.Equals(this._profilesList?.SelectedItem?.ToString(), profileName, StringComparison.OrdinalIgnoreCase))
			{
				this._profileHotkeyControl?.SetHotkeySilently(hotkey);
			}
		}

		public bool PromptResetToDefaults()
		{
			(string title, string message) = this.ResetProfileDialogTexts(this._activeProfileName ?? "current");
			return this.ShowMockupConfirmDialog(message, title, danger: true);
		}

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

		public string PromptExportPath()
		{
			using (SaveFileDialog dialog = new SaveFileDialog())
			{
				dialog.Title = this.TabText("ProfilesTabPage", "ExportTitle", "Export Configuration");
				dialog.Filter = "EVE-O Preview config (*.json)|*.json|All files (*.*)|*.*";
				dialog.FileName = "eve-o-preview-config.json";
				return (this.ShowCommonDialog(dialog) == DialogResult.OK) ? dialog.FileName : null;
			}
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
