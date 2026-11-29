using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using EveOPreview.Configuration.Import;

namespace EveOPreview.View
{
	// (the GUI walk, item 6, and their line on the wizard's first page: "continue to import config, characters or setup manually"): the
	// Characters page's "Import configuration…", first in the page's top row and shown only while the page is lent to the setup wizard
	// (MainForm.CharactersLend.cs). It is the whole configuration import the wizard's Import configuration screen had before its ways went:
	// under the button the settings files found on this PC (the presenter's list, the older configs the first start found included), then
	// "Other file…" and "Other folder…", each into the wizard's own import (WizardBringInRequested, WizardBringInFolderRequested), which
	// previews what comes over, makes the profile brought in the active one and shows its settings on the wizard's next screens. The settings
	// window's own page does not show it: there the Setup page's Import configuration… and the Profiles page's Import bring a profile in
	// without making it active
	public partial class MainForm
	{
		private Button _importConfigurationButton;

		public Button ImportConfigurationButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._importConfigurationButton;
			}
		}

		private Button BuildImportConfigurationButton()
		{
			this._importConfigurationButton = this.NewCharactersWindowButton("ImportConfigurationButton", "Import configuration…");
			this._importConfigurationButton.Margin = new Padding(0, 0, 4, 4);
			this._importConfigurationButton.Visible = false;
			this._importConfigurationButton.Click += (sender, e) => this.ShowImportConfigurationMenu();
			return this._importConfigurationButton;
		}

		// The page went into the wizard (true) or came back (false)
		private void ShowImportConfigurationButton(bool shown)
		{
			if (this._importConfigurationButton != null)
			{
				this._importConfigurationButton.Visible = shown;
			}
		}

		// The menu under the button, as the Profiles page's Import builds it (HandleImportButtonClick, which ImportMenuShow and LastImportMenu
		// serve too), with the wizard's import behind each item
		private void ShowImportConfigurationMenu()
		{
			this.LastImportMenu?.Dispose();
			IReadOnlyList<DiscoveredConfigFile> files = this.WizardImportFilesRequested?.Invoke() ?? Array.Empty<DiscoveredConfigFile>();
			ContextMenuStrip menu = new ContextMenuStrip { Name = "ImportConfigurationMenu" };
			this.LastImportMenu = menu;
			menu.Closed += (sender, e) =>
			{
				// Disposed once the click on its item has been handled, not inside the Closed event that comes with it
				if (SynchronizationContext.Current != null)
				{
					SynchronizationContext.Current.Post(_ => menu.Dispose(), null);
				}
				else
				{
					menu.Dispose();
				}
			};

			foreach (DiscoveredConfigFile file in files)
			{
				string path = file.Path;
				ToolStripMenuItem item = new ToolStripMenuItem($"{file.Path} ({file.LastModified:yyyy-MM-dd HH:mm})") { Name = "ImportConfigurationFileMenuItem" };
				item.Click += (sender, e) => this.RunAfterClick(() => this.WizardBringInRequested?.Invoke(path));
				menu.Items.Add(item);
			}

			if (files.Count > 0)
			{
				menu.Items.Add(new ToolStripSeparator());
			}

			// The presenter asks for the file itself when it is given none (MainFormPresenter.WizardBringIn)
			ToolStripMenuItem fileItem = new ToolStripMenuItem(WizardForm.WizardText("BringInOtherFile", "Other file…")) { Name = "ImportConfigurationOtherFileMenuItem" };
			fileItem.Click += (sender, e) => this.RunAfterClick(() => this.WizardBringInRequested?.Invoke(null));
			menu.Items.Add(fileItem);
			ToolStripMenuItem folderItem = new ToolStripMenuItem(WizardForm.WizardText("BringInOtherFolder", "Other folder…")) { Name = "ImportConfigurationOtherFolderMenuItem" };
			folderItem.Click += (sender, e) => this.RunAfterClick(() => this.WizardBringInFolderRequested?.Invoke());
			menu.Items.Add(folderItem);

			if (this.ImportMenuShow != null)
			{
				this.ImportMenuShow(menu, this._importConfigurationButton);
				return;
			}

			menu.Show(this._importConfigurationButton, new Point(0, this._importConfigurationButton.Height));
		}
	}
}
