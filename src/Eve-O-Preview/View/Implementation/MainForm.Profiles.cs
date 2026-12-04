using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// Debug mode's card and its reminder, as the presenter sees them; wired as ILaunchGroupsView is, so IMainFormView keeps its
	// members. The card is in the Setup page's "EVE-O files and logs" window (MainForm.FilesAndLogs.cs)
	public interface IDebugModeView
	{
		Action<bool> DebugModeChanged { get; set; }
		Action DeleteLogsRequested { get; set; }
		// The card was made (its window opened): the card's folder size is read again
		Action DebugModeCardShown { get; set; }
		// The clients the active profile has settings for ("EVE - Name"), asked for when Collect diagnostics leaves character names
		// out. A default member, like the view's others: a view with no card ignores it
		Func<IReadOnlyList<string>> DiagnosticsClientTitles { get => null; set { } }
		void SetDebugMode(bool on, string folder, long folderBytes);
		void ShowDebugModeReminder(int days, int sessions, long folderBytes, Action<Services.Implementation.DebugModeReminderChoice> chosen);
	}

	public partial class MainForm : IDebugModeView
	{
		private string _activeProfileName;
		// Profiles tab + tray submenu.
		private ListBox _profilesList;
		private Button _profileNewButton;
		private Button _profileDuplicateButton;
		private Button _profileRenameButton;
		private Button _profileActivateButton;
		private Button _profileDeleteButton;
		private Label _activeProfileLabel;
		private ToolStripMenuItem _profilesTrayMenuItem;
		private HotkeyInputControl _profileHotkeyControl;
		private Label IconLabel;
		private ComboBox IconCombo;
		private PictureBox IconPreviewBox;

		public ListBox ProfilesList => this._profilesList;
		public Button ProfileNewButton => this._profileNewButton;
		public Button ProfileDuplicateButton => this._profileDuplicateButton;
		public Button ProfileRenameButton => this._profileRenameButton;
		public Label ActiveProfileLabel => this._activeProfileLabel;
		public HotkeyInputControl ProfileHotkeyControl => this._profileHotkeyControl;
		public Label ProfilesIntroLabel { get; private set; }
		public GroupBox ProfilesGroupBox { get; private set; }

		internal sealed class IconChoiceItem
		{
			public string Id { get; }
			public string DisplayName { get; }
			public IconChoiceItem(string id, string displayName) { this.Id = id; this.DisplayName = displayName; }
			public override string ToString() => this.DisplayName;
			public override bool Equals(object obj) =>
				obj is IconChoiceItem other ? string.Equals(this.Id, other.Id, StringComparison.OrdinalIgnoreCase) :
				obj is string str && (string.Equals(this.Id, str, StringComparison.OrdinalIgnoreCase) || string.Equals(this.DisplayName, str, StringComparison.OrdinalIgnoreCase));
			public override int GetHashCode() => this.Id != null ? StringComparer.OrdinalIgnoreCase.GetHashCode(this.Id) : 0;
		}

		// --- Profiles tab + tray submenu ---
		private void InitProfilesTab()
		{
			FlowLayoutPanel activeProfileTopPanel = new FlowLayoutPanel
			{
				Name = "ActiveProfileTopPanel",
				Dock = DockStyle.Top,
				Height = Ui.Px(this, 34),
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = false,
				// this row, the list, the hotkey row and the buttons all start at the card's content edge (no padding or margin at the
				// left)
				Padding = new Padding(0, 2, 2, 2),
				Margin = new Padding(0)
			};

			this._activeProfileLabel = new Label
			{
				Name = "ActiveProfileLabel",
				Text = "Active profile:",
				AutoSize = true,
				Margin = new Padding(0, 7, 12, 3)
			};

			this.IconLabel = new Label
			{
				Name = "ProfileIconLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.ProfileIconLabel", "Profile icon:"),
				AutoSize = true,
				Margin = new Padding(8, 7, 2, 3)
			};

			this.IconCombo = new ComboBox
			{
				Name = "IconCombo",
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = Ui.Px(this, 110),
				Margin = new Padding(2, 3, 4, 3)
			};
			this.IconCombo.Items.AddRange(this.BuildIconChoices());
			this.FitIconComboWidth();
			this.IconCombo.SelectedItem = this._appIcon.Name ?? AppIcon.DEFAULT_NAME;
			this.IconCombo.SelectedIndexChanged += this.IconCombo_SelectedIndexChanged;

			this.IconPreviewBox = new PictureBox
			{
				Name = "IconPreviewBox",
				// (R3x, rule R6): logical px, which the page's AutoScaleMode.Dpi scales once (24 at 150 %), with the picture zoomed to the box:
				// CenterImage drew the 16 px picture in the middle of a scaled box
				Size = new Size(16, 16),
				SizeMode = PictureBoxSizeMode.Zoom,
				Margin = new Padding(2, 6, 8, 3)
			};
			this.UpdateIconPreview(this._appIcon.Name);

			ToolTip iconToolTip = FormToolTips.For(this);
			string iconTip = LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ProfilesTabPage.ProfileIcon.ToolTip",
				"The colour that shows which profile is active in the window's top-left corner, the taskbar and the tray");
			iconToolTip.SetToolTip(this.IconCombo, iconTip);
			iconToolTip.SetToolTip(this.IconLabel, iconTip);

			activeProfileTopPanel.Controls.Add(this._activeProfileLabel);
			activeProfileTopPanel.Controls.Add(this.IconLabel);
			activeProfileTopPanel.Controls.Add(this.IconCombo);
			activeProfileTopPanel.Controls.Add(this.IconPreviewBox);

			this._profilesList = new ListBox
			{
				Dock = DockStyle.Fill,
				IntegralHeight = false
			};
			this._profilesList.DoubleClick += (sender, e) => this.RunAfterClick(this.RaiseActivateSelected);
			this._profilesList.SelectedIndexChanged += (sender, e) =>
			{
				this.UpdateProfileActionButtons();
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
				Location = new Point(0, 7),
				Size = new Size(150, 20),
				TextAlign = ContentAlignment.MiddleLeft
			};

			this._profileHotkeyControl = new HotkeyInputControl
			{
				Name = "ProfileHotkeyInputControl",
				Location = new Point(156, 5),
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
				WrapContents = true,
				Margin = new Padding(0)
			};

			// The margins of the buttons: the first of each row starts at the card's content edge, and the gap between two buttons is 6 px
			Button activateButton = new Button { Name = "ProfileActivateButton", Text = "Activate", Size = new Size(90, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(activateButton, 90);
			activateButton.Click += (sender, e) => this.RunAfterClick(this.RaiseActivateSelected);
			this._profileActivateButton = activateButton;

			// (R4x, rule R4): no button narrower than 75. The page scales these sizes itself (AutoScaleMode.Dpi below), so they stay logical
			// px here: Ui.Px would scale them twice
			Button newButton = new Button { Name = "ProfileNewButton", Text = "New", Size = new Size(75, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(newButton, 75);
			newButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileNewRequested?.Invoke());
			this._profileNewButton = newButton;

			Button duplicateButton = new Button { Name = "ProfileDuplicateButton", Text = "Duplicate", Size = new Size(85, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(duplicateButton, 85);
			duplicateButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileDuplicateRequested?.Invoke());
			this._profileDuplicateButton = duplicateButton;

			Button renameButton = new Button { Name = "ProfileRenameButton", Text = "Rename", Size = new Size(75, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(renameButton, 75);
			renameButton.Click += (sender, e) => this.RunAfterClick(() =>
			{
				if (this._profilesList.SelectedItem != null)
				{
					this.ProfileRenameRequested?.Invoke(this._profilesList.SelectedItem.ToString());
				}
			});
			this._profileRenameButton = renameButton;

			Button deleteButton = new Button { Name = "ProfileDeleteButton", Text = "Delete", Size = new Size(75, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(deleteButton, 75);
			this._profileDeleteButton = deleteButton;
			deleteButton.Click += (sender, e) => this.RunAfterClick(() =>
			{
				string selected = this._profilesList.SelectedItem?.ToString();
				if (!string.IsNullOrEmpty(selected))
				{
					string prompt = LocalizationExtensions.Format(
						this.TabText("ProfilesTabPage", "DeletePrompt", "Delete profile \"{0}\"? This cannot be undone."),
						"Delete profile \"{0}\"? This cannot be undone.",
						selected);
					string title = this.TabText("ProfilesTabPage", "DeleteTitle", "Delete Profile");
					if (this.ShowConfirmDialog(prompt, title))
					{
						this.ProfileDeleteRequested?.Invoke(selected);
					}
				}
			});

			Button importButton = new Button { Name = "ProfileImportButton", Text = "Import", Size = new Size(80, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(importButton, 80);
			importButton.Click += (sender, e) => this.HandleImportButtonClick(importButton);

			Button exportButton = new Button { Name = "ProfileExportButton", Text = "Export Active", Size = new Size(110, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(exportButton, 110);
			exportButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileExportRequested?.Invoke());

			Button resetButton = new Button { Name = "ProfileResetButton", Text = "Reset Active to Defaults", Size = new Size(200, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(resetButton, 200);
			resetButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileResetRequested?.Invoke());

			buttons.Controls.Add(activateButton);
			buttons.Controls.Add(newButton);
			buttons.Controls.Add(duplicateButton);
			buttons.Controls.Add(renameButton);
			buttons.Controls.Add(deleteButton);
			buttons.Controls.Add(importButton);
			buttons.SetFlowBreak(importButton, true);
			buttons.Controls.Add(exportButton);
			buttons.Controls.Add(resetButton);

			FlowLayoutPanel topPanel = new FlowLayoutPanel
			{
				Name = "ProfilesTopFlowPanel",
				Dock = DockStyle.Top,
				Height = Ui.Px(this, 20),
				AutoSize = false,
				WrapContents = false,
				// The page's padding carries Ui.PageContentInset on this page (ApplyV6PageStyle), where the other pages' intro lines carry it
				Padding = new Padding(0, 2, 2, 0),
				Margin = new Padding(0)
			};

			this.ProfilesIntroLabel = new Label
			{
				Name = "ProfilesIntroLabel",
				Text = this.ProfilesIntroText(),
				AutoSize = true,
				Margin = new Padding(0, 2, 2, 0)
			};
			topPanel.Controls.Add(this.ProfilesIntroLabel);

			GroupBox profilesGroup = new GroupBox
			{
				Name = "ProfilesGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.ProfilesGroupBox", "Profiles"),
				Dock = DockStyle.Fill
			};
			this.ProfilesGroupBox = profilesGroup;

			profilesGroup.Controls.Add(this._profilesList);
			profilesGroup.Controls.Add(hotkeyPanel);
			profilesGroup.Controls.Add(buttons);
			profilesGroup.Controls.Add(activeProfileTopPanel);
			activeProfileTopPanel.SendToBack();
			this._profilesList.BringToFront();

			UserControl profilesPage = new UserControl
			{
				Name = "ProfilesTabPage",
				Dock = DockStyle.Fill,
				AutoScroll = true,
				MinimumSize = new Size(400, 345)
			};
			profilesPage.SuspendLayout();
			profilesPage.AutoScaleMode = AutoScaleMode.Dpi;
			profilesPage.AutoScaleDimensions = new SizeF(96F, 96F);
			profilesPage.Padding = new Padding(6);

			// The page's one card: the Files and logs card that was under it is in the Setup page's "EVE-O files and logs" window
			profilesPage.Controls.Add(profilesGroup);
			profilesPage.Controls.Add(topPanel);
			topPanel.SendToBack();
			profilesGroup.BringToFront();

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
			this.SetProfiles(names, activeName, null);
		}

		public void SetProfiles(IReadOnlyList<string> names, string activeName, IReadOnlyDictionary<string, string> icons)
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

			this._activeProfileName = activeName;
			this.SetProfileIconsRowProfiles(names, activeName, icons);
			this.UpdateProfileActionButtons();
			this.RefreshActiveProfileLabel();

			this.RebuildProfilesTrayMenu(names, activeName);
			this.UpdateTopBarLayout();
		}

		// "Active profile: <name>", in the window's language. The label has no name of its own: ApplyLocalization would
		// replace its text with the text without the profile's name
		private void RefreshActiveProfileLabel()
		{
			if (this._activeProfileLabel != null)
			{
				this._activeProfileLabel.Text = LocalizationExtensions.Format(this.TabText("ProfilesTabPage", "ActiveProfileText", "Active profile: {0}"), "Active profile: {0}", this._activeProfileName);
			}

			this.UpdateTopBarLayout();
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

		public Action<string> ProfileActivateRequested { get; set; }
		public Action ProfileNewRequested { get; set; }
		public Action ProfileDuplicateRequested { get; set; }
		public Action<string> ProfileRenameRequested { get; set; }
		public Action<string> ProfileDeleteRequested { get; set; }
		public Action ProfileResetRequested { get; set; }
		public Action ProfileExportRequested { get; set; }
		public Action<string> ProfileImportRequested { get; set; }
		public Func<IReadOnlyList<Configuration.Import.DiscoveredConfigFile>> DiscoveredImportFilesRequested { get; set; }
		public Action<string> ProfileSelected { get; set; }
		public Action<string, Keys> ProfileHotkeyChanged { get; set; }

		private void IconCombo_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (this._suppressEvents)
			{
				return;
			}

			string selected = (this.IconCombo.SelectedItem as IconChoiceItem)?.Id ?? this.IconCombo.SelectedItem?.ToString();
			if (!string.IsNullOrEmpty(selected))
			{
				this.IconName = selected;
				this.UpdateIconPreview(selected);
				this.OptionChanged_Handler(sender, e);
			}
		}

		private void UpdateIconPreview(string iconName)
		{
			if (this.IconPreviewBox == null)
			{
				return;
			}

			try
			{
				string name = string.IsNullOrEmpty(iconName) ? AppIcon.DEFAULT_NAME : iconName;
				// The icon's own image at the window's DPI, so the box shows it sharp at 150 % (R3x)
				Size pictureSize = new Size(Ui.Px(this, 16), Ui.Px(this, 16));
				object res = Properties.Resources.ResourceManager.GetObject(name);
				if (res is Icon icon)
				{
					using (icon)
					using (Icon smallIcon = new Icon(icon, pictureSize))
					{
						Bitmap bmp = smallIcon.ToBitmap();
						this.IconPreviewBox.Image?.Dispose();
						this.IconPreviewBox.Image = bmp;
					}
				}
				else if (res is byte[] bytes)
				{
					using var ms = new System.IO.MemoryStream(bytes);
					using Icon iconFromStream = new Icon(ms);
					using Icon smallIcon = new Icon(iconFromStream, pictureSize);
					Bitmap bmp = smallIcon.ToBitmap();
					this.IconPreviewBox.Image?.Dispose();
					this.IconPreviewBox.Image = bmp;
				}
			}
			catch (Exception)
			{
				// Ignore icon load failure
			}
		}
	}
}
