using System;
using System.Drawing;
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
		// the old Setup page's Import configuration... opens the drawn Import... menu's two rows, and the import preview window is 's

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
