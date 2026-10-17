using EveOPreview.Configuration.Implementation;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private string _activeProfileName;
		// Profiles tab + tray submenu.
		private ListBox _profilesList;
		private Label _activeProfileLabel;
		private ToolStripMenuItem _profilesTrayMenuItem;
		private HotkeyInputControl _profileHotkeyControl;
		// --- Profiles tab + tray submenu ---
		private void InitProfilesTab()
		{

			this._activeProfileLabel = new Label
			{
				Dock = DockStyle.Top,
				Height = 32,
				Padding = new Padding(3),
				Text = "Active profile:"
			};

			this._profilesList = new ListBox
			{
				Dock = DockStyle.Fill,
				IntegralHeight = false
			};
			this._profilesList.DoubleClick += (sender, e) => this.RaiseActivateSelected();
			this._profilesList.SelectedIndexChanged += (sender, e) =>
			{
				string selected = this._profilesList.SelectedItem?.ToString();
				if (!string.IsNullOrEmpty(selected))
				{
					this._profileHotkeyControl.Enabled = true;
					this.ProfileSelected?.Invoke(selected);
				}
				else
				{
					this._profileHotkeyControl.Enabled = false;
					this._profileHotkeyControl.SetHotkeySilently(Keys.None);
				}
			};

			Panel hotkeyPanel = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = 32,
				Padding = new Padding(3)
			};

			Label hotkeyLabel = new Label
			{
				Name = "ProfileHotkeyLabel",
				Text = "Profile hotkey:",
				Location = new Point(3, 7),
				Size = new Size(110, 20),
				TextAlign = ContentAlignment.MiddleLeft
			};

			this._profileHotkeyControl = new HotkeyInputControl
			{
				Name = "ProfileHotkeyInputControl",
				Location = new Point(116, 5),
				Size = new Size(200, 23),
				Enabled = false
			};
			this._profileHotkeyControl.HotkeyChanged += (sender, e) =>
			{
				string selected = this._profilesList.SelectedItem?.ToString();
				if (!string.IsNullOrEmpty(selected))
				{
					this.ProfileHotkeyChanged?.Invoke(selected, this._profileHotkeyControl.Hotkey);
				}
			};

			hotkeyPanel.Controls.Add(hotkeyLabel);
			hotkeyPanel.Controls.Add(this._profileHotkeyControl);

			FlowLayoutPanel buttons = new FlowLayoutPanel
			{
				Dock = DockStyle.Bottom,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true
			};

			Button activateButton = new Button { Name = "ProfileActivateButton", Text = "Activate", Width = 90, Height = 32, Margin = new Padding(3) };
			activateButton.Click += (sender, e) => this.RaiseActivateSelected();

			Button newButton = new Button { Name = "ProfileNewButton", Text = "New", Width = 70, Height = 32, Margin = new Padding(3) };
			newButton.Click += (sender, e) => this.ProfileNewRequested?.Invoke();

			Button deleteButton = new Button { Name = "ProfileDeleteButton", Text = "Delete", Width = 70, Height = 32, Margin = new Padding(3) };
			deleteButton.Click += (sender, e) =>
			{
				if (this._profilesList.SelectedItem != null)
				{
					this.ProfileDeleteRequested?.Invoke(this._profilesList.SelectedItem.ToString());
				}
			};

			Button exportButton = new Button { Name = "ProfileExportButton", Text = "Export", Width = 80, Height = 32, Margin = new Padding(3) };
			exportButton.Click += (sender, e) => this.ProfileExportRequested?.Invoke();

			Button importButton = new Button { Name = "ProfileImportButton", Text = "Import", Width = 80, Height = 32, Margin = new Padding(3) };
			importButton.Click += (sender, e) => this.HandleImportButtonClick(importButton);

			Button resetButton = new Button { Name = "ProfileResetButton", Text = "Reset to Defaults", Width = 180, Height = 32, Margin = new Padding(3) };
			resetButton.Click += (sender, e) => this.ProfileResetRequested?.Invoke();

			buttons.Controls.Add(activateButton);
			buttons.Controls.Add(newButton);
			buttons.Controls.Add(deleteButton);
			buttons.Controls.Add(exportButton);
			buttons.Controls.Add(importButton);
			buttons.Controls.Add(resetButton);

			UserControl profilesPage = new UserControl
			{
				Name = "ProfilesTabPage",
				Dock = DockStyle.Fill,
				AutoScroll = true,
				MinimumSize = new Size(400, 345),
				Padding = new Padding(this.LogicalToDeviceUnits(6))
			};
			profilesPage.SuspendLayout();
			profilesPage.AutoScaleMode = AutoScaleMode.Dpi;
			profilesPage.AutoScaleDimensions = new SizeF(96F, 96F);

			// Add Fill first so it claims the remaining space after the docked edges.
			profilesPage.Controls.Add(this._profilesList);
			profilesPage.Controls.Add(buttons);
			profilesPage.Controls.Add(hotkeyPanel);
			profilesPage.Controls.Add(this._activeProfileLabel);

			profilesPage.ResumeLayout(false);
			profilesPage.PerformLayout();

			this._profilesPage = profilesPage;
		}

		private void RaiseActivateSelected()
		{
			if (this._profilesList?.SelectedItem != null)
			{
				this.ProfileActivateRequested?.Invoke(this._profilesList.SelectedItem.ToString());
			}
		}

		public void SetProfiles(IReadOnlyList<string> names, string activeName)
		{
			if (this._profilesList != null)
			{
				this._profilesList.BeginUpdate();
				this._profilesList.Items.Clear();
				foreach (string name in names)
				{
					this._profilesList.Items.Add(name);
				}
				this._profilesList.SelectedItem = activeName;
				this._profilesList.EndUpdate();
			}

			if (this._activeProfileComboBox != null)
			{
				this._suppressProfileComboEvents = true;
				this._activeProfileComboBox.BeginUpdate();
				this._activeProfileComboBox.Items.Clear();
				foreach (string name in names)
				{
					this._activeProfileComboBox.Items.Add(name);
				}
				this._activeProfileComboBox.SelectedItem = activeName;
				this._activeProfileComboBox.EndUpdate();
				this._suppressProfileComboEvents = false;
			}

			this._activeProfileName = activeName;
			this.RefreshActiveProfileLabel();

			this.RebuildProfilesTrayMenu(names, activeName);
		}

		// "Active profile: <name>", in the window's language. The label has no name of its own: ApplyLocalization would
		// replace its text with the text without the profile's name
		private void RefreshActiveProfileLabel()
		{
			if (this._activeProfileLabel != null)
			{
				this._activeProfileLabel.Text = string.Format(this.TabText("ProfilesTabPage", "ActiveProfileText", "Active profile: {0}"), this._activeProfileName);
			}

			if (this._activeProfileTopLabel != null)
			{
				this._activeProfileTopLabel.Text = LocalizationExtensions.GetString("MainForm.ActiveProfileLabel", "Active profile:");
				this.UpdateTopBarLayout();
			}
		}

		private void RebuildProfilesTrayMenu(IReadOnlyList<string> names, string activeName)
		{
			if (this.NotifyIcon?.ContextMenuStrip == null)
			{
				return;
			}

			if (this._profilesTrayMenuItem == null)
			{
				this._profilesTrayMenuItem = new ToolStripMenuItem(LocalizationExtensions.GetString($"{this.Name}.ProfilesTrayMenuItem", "Profiles")) { Name = "ProfilesTrayMenuItem" };
				this.NotifyIcon.ContextMenuStrip.Items.Insert(0, this._profilesTrayMenuItem);
			}

			this._profilesTrayMenuItem.DropDownItems.Clear();
			foreach (string name in names)
			{
				string captured = name;
				ToolStripMenuItem item = new ToolStripMenuItem(name)
				{
					Checked = string.Equals(name, activeName, StringComparison.OrdinalIgnoreCase)
				};
				item.Click += (sender, e) => this.ProfileActivateRequested?.Invoke(captured);
				this._profilesTrayMenuItem.DropDownItems.Add(item);
			}
		}

		public string PromptForProfileName()
		{
			return this.ShowTextInputDialog(this.TabText("ProfilesTabPage", "NewProfilePrompt", "Profile name:"),
				this.TabText("ProfilesTabPage", "NewProfileTitle", "New Profile"), "");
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
			return MessageBox.Show(this,
				this.TabText("ProfilesTabPage", "ResetPrompt", "Reset the current profile to default settings? This cannot be undone."),
				this.TabText("ProfilesTabPage", "ResetTitle", "Reset to Defaults"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
		}

		public string PromptExportPath()
		{
			using (SaveFileDialog dialog = new SaveFileDialog())
			{
				dialog.Title = this.TabText("ProfilesTabPage", "ExportTitle", "Export Configuration");
				dialog.Filter = "EVE-O Preview config (*.json)|*.json|All files (*.*)|*.*";
				dialog.FileName = "eve-o-preview-config.json";
				return (dialog.ShowDialog(this) == DialogResult.OK) ? dialog.FileName : null;
			}
		}

		public string PromptImportPath()
		{
			using (OpenFileDialog dialog = new OpenFileDialog())
			{
				dialog.Title = this.TabText("ProfilesTabPage", "ImportTitle", "Import Configuration");
				dialog.Filter = "EVE-O Preview config (*.json)|*.json|EVE-X-Preview (*.json)|EVE-X-Preview.json|EVE MultiPreview (*.json)|EVE MultiPreview.json|EVE-APM Preview (*.ini)|*.ini|All files (*.*)|*.*";
				dialog.CheckFileExists = true;
				return (dialog.ShowDialog(this) == DialogResult.OK) ? dialog.FileName : null;
			}
		}

		public string PromptImportFolder()
		{
			using (FolderBrowserDialog dialog = new FolderBrowserDialog())
			{
				dialog.Description = this.TabText("ProfilesTabPage", "ImportFolderTitle", "Select a folder containing profiles (such as an EVE-APM profiles folder)");
				return (dialog.ShowDialog(this) == DialogResult.OK) ? dialog.SelectedPath : null;
			}
		}

		private void HandleImportButtonClick(Button importButton)
		{
			IReadOnlyList<Configuration.Import.DiscoveredConfigFile> files = this.DiscoveredImportFilesRequested?.Invoke();
			ContextMenuStrip menu = new ContextMenuStrip();
			if (files != null && files.Count > 0)
			{
				foreach (Configuration.Import.DiscoveredConfigFile file in files)
				{
					string capturedPath = file.Path;
					ToolStripMenuItem item = new ToolStripMenuItem($"{file.Path} ({file.LastModified:yyyy-MM-dd HH:mm})");
					item.Click += (s, e) => this.ProfileImportRequested?.Invoke(capturedPath);
					menu.Items.Add(item);
				}
				menu.Items.Add(new ToolStripSeparator());
			}

			ToolStripMenuItem otherItem = new ToolStripMenuItem(this.TabText("ProfilesTabPage", "ImportOtherFile", "Other file..."));
			otherItem.Click += (s, e) =>
			{
				string path = this.PromptImportPath();
				if (!string.IsNullOrEmpty(path))
				{
					this.ProfileImportRequested?.Invoke(path);
				}
			};
			menu.Items.Add(otherItem);

			ToolStripMenuItem folderItem = new ToolStripMenuItem(this.TabText("ProfilesTabPage", "ImportOtherFolder", "Other folder..."));
			folderItem.Click += (s, e) =>
			{
				string folder = this.PromptImportFolder();
				if (!string.IsNullOrEmpty(folder))
				{
					this.ProfileImportRequested?.Invoke(folder);
				}
			};
			menu.Items.Add(folderItem);

			menu.Show(importButton, new Point(0, importButton.Height));
		}

		public ProfileImportChoice PromptProfileImportPreview(Configuration.Import.ProfileImportReport report, string defaultName, Func<string, bool> isNameTaken)
		{
			using (ProfileImportDialog dialog = new ProfileImportDialog(report, defaultName, isNameTaken))
			{
				return (dialog.ShowDialog(this) == DialogResult.OK) ? dialog.Choice : null;
			}
		}

		public Action<string> ProfileActivateRequested { get; set; }
		public Action ProfileNewRequested { get; set; }
		public Action<string> ProfileDeleteRequested { get; set; }
		public Action ProfileResetRequested { get; set; }
		public Action ProfileExportRequested { get; set; }
		public Action<string> ProfileImportRequested { get; set; }
		public Func<IReadOnlyList<Configuration.Import.DiscoveredConfigFile>> DiscoveredImportFilesRequested { get; set; }
		public Action<string> ProfileSelected { get; set; }
		public Action<string, Keys> ProfileHotkeyChanged { get; set; }

	}
}
