using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;

namespace EveOPreview.View
{
	sealed class ProfileImportDialog : Form
	{
		private readonly ProfileImportReport _report;
		private readonly Func<string, bool> _isNameTaken;
		private readonly TextBox _nameTextBox;
		private readonly Label _validationLabel;
		private readonly Button _importButton;
		private readonly Dictionary<ProfileImportSection, CheckBox> _sectionCheckBoxes;

		public ProfileImportChoice Choice { get; private set; }

		public ProfileImportDialog(ProfileImportReport report, string defaultName, Func<string, bool> isNameTaken)
		{
			this._report = report;
			this._isNameTaken = isNameTaken ?? (_ => false);
			this._sectionCheckBoxes = new Dictionary<ProfileImportSection, CheckBox>();

			this.Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportPreviewTitle", "Import Profile Preview");
			this.ClientSize = new Size(680, 560);
			this.MinimumSize = new Size(540, 420);
			this.StartPosition = FormStartPosition.CenterParent;
			this.FormBorderStyle = FormBorderStyle.Sizable;
			this.MaximizeBox = true;
			this.MinimizeBox = false;
			this.ShowInTaskbar = false;

			Panel topPanel = new Panel { Dock = DockStyle.Top, Height = 72, Padding = new Padding(8) };
			Label sourceLabel = new Label
			{
				Dock = DockStyle.Top,
				Height = 22,
				Text = string.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSourceFile", "Source: {0}"), report.SourcePath),
				AutoEllipsis = true
			};

			Panel nameRow = new Panel { Dock = DockStyle.Top, Height = 32 };
			Label nameLabel = new Label
			{
				Location = new Point(0, 5),
				Size = new Size(90, 20),
				Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.NewProfilePrompt", "Profile name:"),
				TextAlign = ContentAlignment.MiddleLeft
			};

			this._nameTextBox = new TextBox
			{
				Location = new Point(95, 5),
				Size = new Size(200, 23),
				Text = defaultName ?? "Imported"
			};
			this._nameTextBox.TextChanged += (s, e) => this.ValidateProfileName();

			this._validationLabel = new Label
			{
				Location = new Point(305, 5),
				Size = new Size(360, 20),
				TextAlign = ContentAlignment.MiddleLeft,
				ForeColor = Color.Red
			};

			nameRow.Controls.Add(nameLabel);
			nameRow.Controls.Add(this._nameTextBox);
			nameRow.Controls.Add(this._validationLabel);

			topPanel.Controls.Add(nameRow);
			topPanel.Controls.Add(sourceLabel);

			// Section switches
			GroupBox sectionsGroup = new GroupBox
			{
				Dock = DockStyle.Top,
				Height = 65,
				Padding = new Padding(6),
				Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSectionsToImport", "Sections to import:")
			};

			FlowLayoutPanel switchesLayout = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true
			};

			this.AddSectionSwitch(switchesLayout, ProfileImportSection.Previews, LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSectionPreviews", "Previews"));
			this.AddSectionSwitch(switchesLayout, ProfileImportSection.PerClient, LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSectionPerClient", "Per-client"));
			this.AddSectionSwitch(switchesLayout, ProfileImportSection.CycleAndHotkeys, LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSectionCycleAndHotkeys", "Cycle & Hotkeys"));
			this.AddSectionSwitch(switchesLayout, ProfileImportSection.ColorsAndOverlay, LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSectionColorsAndOverlay", "Colours & Overlay"));
			this.AddSectionSwitch(switchesLayout, ProfileImportSection.Behaviour, LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSectionBehaviour", "Behaviour"));

			sectionsGroup.Controls.Add(switchesLayout);

			// Lists TabControl
			TabControl listsTabControl = new TabControl { Dock = DockStyle.Fill, Padding = new Point(6, 4) };

			TabPage keptPage = new TabPage { Text = string.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportKeptTab", "Kept ({0})"), report.KeptCount) };
			ListView keptView = CreateListView(new[] { "Section", "Key", "Value" }, new[] { 110, 200, 280 });
			PopulateKeptView(keptView, report.Kept);
			keptPage.Controls.Add(keptView);

			TabPage changedPage = new TabPage { Text = string.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportChangedTab", "Changed ({0})"), report.ChangedCount) };
			ListView changedView = CreateListView(new[] { "Section", "Key", "Old Value", "New Value", "Reason" }, new[] { 100, 160, 100, 100, 160 });
			PopulateChangedView(changedView, report.Changed);
			changedPage.Controls.Add(changedView);

			TabPage droppedPage = new TabPage { Text = string.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportDroppedTab", "Dropped ({0})"), report.DroppedCount) };
			ListView droppedView = CreateListView(new[] { "Section", "Key", "Reason", "Detail" }, new[] { 100, 180, 100, 240 });
			PopulateDroppedView(droppedView, report.Dropped);
			droppedPage.Controls.Add(droppedView);

			listsTabControl.TabPages.Add(keptPage);
			listsTabControl.TabPages.Add(changedPage);
			listsTabControl.TabPages.Add(droppedPage);

			// Bottom button panel
			Panel bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 45, Padding = new Padding(8) };
			Button saveReportButton = new Button
			{
				Location = new Point(8, 8),
				Size = new Size(110, 28),
				Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSaveReport", "Save report...")
			};
			saveReportButton.Click += this.SaveReportClick;

			this._importButton = new Button
			{
				Anchor = AnchorStyles.Top | AnchorStyles.Right,
				Location = new Point(480, 8),
				Size = new Size(90, 28),
				Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ProfileImportButton", "Import"),
				DialogResult = DialogResult.None
			};
			this._importButton.Click += this.ImportClick;

			Button cancelButton = new Button
			{
				Anchor = AnchorStyles.Top | AnchorStyles.Right,
				Location = new Point(578, 8),
				Size = new Size(90, 28),
				Text = LocalizationExtensions.GetString("MainForm.DialogCancelButton", "Cancel"),
				DialogResult = DialogResult.Cancel
			};

			bottomPanel.Controls.Add(saveReportButton);
			bottomPanel.Controls.Add(this._importButton);
			bottomPanel.Controls.Add(cancelButton);

			this.AcceptButton = this._importButton;
			this.CancelButton = cancelButton;

			// Add controls: Fill must be added after Docked Top/Bottom
			this.Controls.Add(listsTabControl);
			this.Controls.Add(sectionsGroup);
			this.Controls.Add(topPanel);
			this.Controls.Add(bottomPanel);

			this.ValidateProfileName();
		}

		private void AddSectionSwitch(Control parent, ProfileImportSection section, string label)
		{
			CheckBox cb = new CheckBox
			{
				Text = label,
				Checked = true,
				AutoSize = true,
				Margin = new Padding(4, 3, 12, 3)
			};
			this._sectionCheckBoxes[section] = cb;
			parent.Controls.Add(cb);
		}

		private void ValidateProfileName()
		{
			string name = this._nameTextBox.Text.Trim();
			if (!ConfigurationStorage.IsValidProfileName(name))
			{
				this._validationLabel.Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportNameInvalid", "Profile name is invalid.");
				this._importButton.Enabled = false;
				return;
			}

			if (this._isNameTaken(name))
			{
				this._validationLabel.Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportNameTaken", "A profile with this name already exists.");
				this._importButton.Enabled = false;
				return;
			}

			this._validationLabel.Text = "";
			this._importButton.Enabled = true;
		}

		private HashSet<ProfileImportSection> GetEnabledSections()
		{
			HashSet<ProfileImportSection> set = new HashSet<ProfileImportSection>();
			foreach (var kvp in this._sectionCheckBoxes)
			{
				if (kvp.Value.Checked)
				{
					set.Add(kvp.Key);
				}
			}
			return set;
		}

		private void ImportClick(object sender, EventArgs e)
		{
			string name = this._nameTextBox.Text.Trim();
			if (!ConfigurationStorage.IsValidProfileName(name) || this._isNameTaken(name))
			{
				return;
			}

			this.Choice = new ProfileImportChoice(name, this.GetEnabledSections());
			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		private void SaveReportClick(object sender, EventArgs e)
		{
			using (SaveFileDialog sfd = new SaveFileDialog())
			{
				sfd.Title = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSaveReportTitle", "Save Import Report");
				sfd.Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*";
				sfd.FileName = "profile-import-report.txt";
				if (sfd.ShowDialog(this) == DialogResult.OK)
				{
					try
					{
						string text = this._report.FormatAsText(this._nameTextBox.Text.Trim(), this.GetEnabledSections());
						File.WriteAllText(sfd.FileName, text);
						MessageBox.Show(this,
							LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportReportSaved", "Report saved."),
							this.Text,
							MessageBoxButtons.OK,
							MessageBoxIcon.Information);
					}
					catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
					{
						// File write failure or access denied
						MessageBox.Show(this, ex.Message, this.Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
					}
				}
			}
		}

		private static ListView CreateListView(string[] headers, int[] widths)
		{
			ListView lv = new ListView
			{
				Dock = DockStyle.Fill,
				View = System.Windows.Forms.View.Details,
				FullRowSelect = true,
				GridLines = true
			};

			for (int i = 0; i < headers.Length; i++)
			{
				lv.Columns.Add(headers[i], widths[i]);
			}

			return lv;
		}

		private static void PopulateKeptView(ListView lv, IReadOnlyList<ProfileImportEntry> entries)
		{
			lv.BeginUpdate();
			foreach (ProfileImportEntry entry in entries)
			{
				ListViewItem item = new ListViewItem(entry.Section.ToString());
				item.SubItems.Add(entry.Key);
				item.SubItems.Add(entry.NewValue ?? "");
				lv.Items.Add(item);
			}
			lv.EndUpdate();
		}

		private static void PopulateChangedView(ListView lv, IReadOnlyList<ProfileImportEntry> entries)
		{
			lv.BeginUpdate();
			foreach (ProfileImportEntry entry in entries)
			{
				ListViewItem item = new ListViewItem(entry.Section.ToString());
				item.SubItems.Add(entry.Key);
				item.SubItems.Add(entry.OldValue ?? "");
				item.SubItems.Add(entry.NewValue ?? "");
				item.SubItems.Add($"{entry.Reason}: {entry.Detail}");
				lv.Items.Add(item);
			}
			lv.EndUpdate();
		}

		private static void PopulateDroppedView(ListView lv, IReadOnlyList<ProfileImportEntry> entries)
		{
			lv.BeginUpdate();
			foreach (ProfileImportEntry entry in entries)
			{
				ListViewItem item = new ListViewItem(entry.Section.ToString());
				item.SubItems.Add(entry.Key);
				item.SubItems.Add(entry.Reason ?? "");
				item.SubItems.Add(entry.Detail ?? "");
				lv.Items.Add(item);
			}
			lv.EndUpdate();
		}
	}
}
