using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;

namespace EveOPreview.View
{
	sealed partial class ProfileImportDialog : DialogBase
	{
		private readonly MainForm _owner;
		private readonly ProfileImportReport _report;
		private ProfileImportReport _shownReport;
		private readonly TabControl _listsTabControl;
		private readonly TabPage _summaryPage;
		private readonly ListView _summaryView;
		private readonly Label _summaryFooter;
		private readonly Label _brokenSettingsLabel;
		private readonly Func<string, bool> _isNameTaken;
		private readonly bool _isMultiProfile;
		private readonly TextBox _nameTextBox;
		private readonly CheckedListBox _profilesCheckList;
		private readonly Label _validationLabel;
		private readonly Button _saveReportButton;
		private readonly Button _importButton;
		private readonly Dictionary<ProfileImportSection, CheckBox> _sectionCheckBoxes;
		private readonly TabPage _keptPage;
		private readonly TabPage _changedPage;
		private readonly TabPage _droppedPage;
		private readonly ListView _keptView;
		private readonly ListView _changedView;
		private readonly ListView _droppedView;

		public ProfileImportChoice Choice { get; private set; }
		internal Button SaveReportButton => this._saveReportButton;
		internal Func<string> SaveReportPathSeam = null;

		public ProfileImportDialog(ProfileImportReport report, string defaultName, Func<string, bool> isNameTaken, MainForm owner)
		{
			this._owner = owner ?? throw new ArgumentNullException(nameof(owner));
			this._report = report;
			this._isNameTaken = isNameTaken ?? (_ => false);
			this._sectionCheckBoxes = new Dictionary<ProfileImportSection, CheckBox>();
			this._isMultiProfile = report.AvailableProfiles != null && report.AvailableProfiles.Count > 1;

			this.Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportPreviewTitle", "Import Profile Preview");
			this.ClientSize = new Size(680, 560);
			this.MinimumSize = new Size(540, 420);
			this.StartPosition = FormStartPosition.CenterParent;
			this.FormBorderStyle = FormBorderStyle.Sizable;
			this.MaximizeBox = true;
			this.MinimizeBox = false;
			this.ShowInTaskbar = false;

			Panel topPanel = new Panel
			{
				Dock = DockStyle.Top,
				Height = this._isMultiProfile ? 115 : 72,
				Padding = new Padding(8)
			};

			Label sourceLabel = new Label
			{
				Dock = DockStyle.Top,
				Height = 22,
				// A file path may hold an "&"
				UseMnemonic = false,
				Text = LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSourceFile", "Source: {0}"), "Source: {0}", report.SourcePath),
				AutoEllipsis = true
			};

			if (this._isMultiProfile)
			{
				Panel profilesRow = new Panel { Dock = DockStyle.Fill };
				Label profilesLabel = new Label
				{
					Location = new Point(0, 5),
					Size = new Size(95, 20),
					Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportProfilesPrompt", "Profiles:"),
					TextAlign = ContentAlignment.MiddleLeft
				};

				this._profilesCheckList = new CheckedListBox
				{
					Location = new Point(95, 5),
					Size = new Size(240, 75),
					CheckOnClick = true,
					IntegralHeight = false
				};

				for (int i = 0; i < report.AvailableProfiles.Count; i++)
				{
					string p = report.AvailableProfiles[i];
					int idx = this._profilesCheckList.Items.Add(p);
					if (string.Equals(p, report.DefaultProfileName, StringComparison.OrdinalIgnoreCase))
					{
						this._profilesCheckList.SetItemChecked(idx, true);
						this._profilesCheckList.SelectedIndex = idx;
					}
				}

				this._profilesCheckList.SelectedIndexChanged += (s, e) =>
				{
					string selectedProf = this._profilesCheckList.SelectedItem?.ToString();
					if (!string.IsNullOrEmpty(selectedProf))
					{
						ProfileImportReport sub = this._report.GetReportForProfile(selectedProf);
						this.PopulateReportViews(sub);
					}
				};

				this._profilesCheckList.ItemCheck += (s, e) =>
				{
					this.BeginInvoke(new Action(this.ValidateMultiProfiles));
				};

				this._validationLabel = new Label
				{
					Location = new Point(345, 5),
					Size = new Size(320, 20),
					TextAlign = ContentAlignment.MiddleLeft,
					ForeColor = Color.Red
				};

				profilesRow.Controls.Add(profilesLabel);
				profilesRow.Controls.Add(this._profilesCheckList);
				profilesRow.Controls.Add(this._validationLabel);

				topPanel.Controls.Add(profilesRow);
				topPanel.Controls.Add(sourceLabel);
			}
			else
			{
				Panel nameRow = new Panel { Dock = DockStyle.Top, Height = 32 };
				Label nameLabel = new Label
				{
					Location = new Point(0, 5),
					Size = new Size(90, 20),
					Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportProfileNamePrompt", "Profile name:"),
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
			}

			// Section switches
			GroupBox sectionsGroup = new GroupBox
			{
				Dock = DockStyle.Top,
				Height = 65,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(6),
				Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSectionsToImport", "Sections to import:")
			};

			// Longer texts wrap the switches onto a second row, so the box grows with them
			FlowLayoutPanel switchesLayout = new FlowLayoutPanel
			{
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true
			};

			this.AddSectionSwitch(switchesLayout, ProfileImportSection.Previews, LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSectionPreviews", "Previews"));
			this.AddSectionSwitch(switchesLayout, ProfileImportSection.PerClient, LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSectionPerClient", "Per-client"));
			this.AddSectionSwitch(switchesLayout, ProfileImportSection.CycleAndHotkeys, LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSectionCycleAndHotkeys", "Cycle & Hotkeys"));
			this.AddSectionSwitch(switchesLayout, ProfileImportSection.ColorsAndOverlay, LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSectionColorsAndOverlay", "Colours & Overlay"));
			this.AddSectionSwitch(switchesLayout, ProfileImportSection.Behaviour, LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSectionBehaviour", "Behaviour"));
			// The app-wide answers of an EVE-O Preview configuration's app-settings file, only when the import brings some: ticked like
			// the others, and unticked the player keeps the answers they have now
			if (report.HasPermissions)
			{
				this.AddSectionSwitch(switchesLayout, ProfileImportSection.Permissions, SectionLabel(ProfileImportSection.Permissions));
			}

			sectionsGroup.Controls.Add(switchesLayout);

			// Lists TabControl
			TabControl listsTabControl = new TabControl { Name = "ImportListsTabControl", Dock = DockStyle.Fill, Padding = new Point(6, 4) };
			this._listsTabControl = listsTabControl;

			// The readable summary is the first tab and so the one shown; the raw lists follow it
			this._summaryPage = new TabPage
			{
				Name = "ImportSummaryPage",
				Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSummaryTab", "Summary")
			};
			this._summaryView = CreateSummaryView();
			this._summaryFooter = new Label
			{
				Name = "ImportSummaryFooter",
				// The footer names sections ("Cycle & Hotkeys") and shows no mnemonic
				UseMnemonic = false,
				Dock = DockStyle.Bottom,
				Height = 64,
				Padding = new Padding(4, 4, 4, 0)
			};
			this._summaryPage.Controls.Add(this._summaryView);
			this._summaryPage.Controls.Add(this._summaryFooter);

			string headerSection = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportHeaderSection", "Section");
			string headerKey = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportHeaderKey", "Key");
			string headerValue = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportHeaderValue", "Value");
			string headerOldValue = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportHeaderOldValue", "Old Value");
			string headerNewValue = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportHeaderNewValue", "New Value");
			string headerReason = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportHeaderReason", "Reason");
			string headerDetail = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportHeaderDetail", "Detail");

			this._keptPage = new TabPage();
			this._keptView = CreateListView(new[] { headerSection, headerKey, headerValue }, new[] { 110, 200, 280 });
			this._keptPage.Controls.Add(this._keptView);

			this._changedPage = new TabPage();
			this._changedView = CreateListView(new[] { headerSection, headerKey, headerOldValue, headerNewValue, headerReason }, new[] { 100, 160, 100, 100, 160 });
			this._changedPage.Controls.Add(this._changedView);

			this._droppedPage = new TabPage();
			this._droppedView = CreateListView(new[] { headerSection, headerKey, headerReason, headerDetail }, new[] { 100, 180, 100, 240 });
			this._droppedPage.Controls.Add(this._droppedView);

			listsTabControl.TabPages.Add(this._summaryPage);
			listsTabControl.TabPages.Add(this._keptPage);
			listsTabControl.TabPages.Add(this._changedPage);
			listsTabControl.TabPages.Add(this._droppedPage);

			// Bottom button panel
			Panel bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 45, Padding = new Padding(8) };
			this._saveReportButton = new Button
			{
				Name = "SaveReportButton",
				Location = new Point(8, 8),
				Size = new Size(110, 26),
				Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSaveReport", "Save report...")
			};
			this._saveReportButton.Click += (s, e) => this.RunAfterSaveClick(() => this.SaveReportClick(s, e));

			// Import and Cancel sit in a row docked to the right of the bottom row, so they follow its right edge at any width and scale
			// (a fixed x with an Anchor was taken against the bottom panel's width before it was docked, and put both outside the dialog)
			FlowLayoutPanel buttonRow = new FlowLayoutPanel
			{
				Name = "ImportButtonRow",
				Dock = DockStyle.Right,
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};

			this._importButton = new Button
			{
				Name = "ImportButton",
				Size = new Size(90, 26),
				Margin = new Padding(8, 0, 0, 0),
				Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ProfileImportButton", "Import"),
				DialogResult = DialogResult.None
			};
			this._importButton.Click += this.ImportClick;

			Button cancelButton = new Button
			{
				Name = "ImportCancelButton",
				Size = new Size(90, 26),
				Margin = new Padding(8, 0, 0, 0),
				Text = LocalizationExtensions.GetString("MainForm.DialogCancelButton", "Cancel"),
				DialogResult = DialogResult.Cancel
			};

			// Right to left: the first button added is the rightmost
			buttonRow.Controls.Add(cancelButton);
			buttonRow.Controls.Add(this._importButton);

			bottomPanel.Controls.Add(this._saveReportButton);
			bottomPanel.Controls.Add(buttonRow);

			this.AcceptButton = this._importButton;
			this.CancelButton = cancelButton;

			// Settings the reader cut out of a broken file: one line above the section boxes, none when nothing was cut
			this._brokenSettingsLabel = new Label
			{
				Name = "ImportBrokenSettingsLabel",
				Dock = DockStyle.Top,
				AutoSize = true,
				// The names come from the file and may hold an "&"
				UseMnemonic = false,
				ForeColor = Color.Red,
				Padding = new Padding(8, 2, 8, 4),
				Text = BrokenSettingsText(report.Dropped)
			};
			this._brokenSettingsLabel.Visible = this._brokenSettingsLabel.Text.Length > 0;

			this.Controls.Add(listsTabControl);
			this.Controls.Add(sectionsGroup);
			this.Controls.Add(this._brokenSettingsLabel);
			this.Controls.Add(topPanel);
			this.Controls.Add(bottomPanel);

			this.PopulateReportViews(report);

			if (this._isMultiProfile)
			{
				this.ValidateMultiProfiles();
			}
			else
			{
				this.ValidateProfileName();
			}

			this.ResumeLayout(false);
			this.PerformLayout();
		}

		private void PopulateReportViews(ProfileImportReport rep)
		{
			this._keptPage.Text = LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportKeptTab", "Kept ({0})"), "Kept ({0})", rep.KeptCount);
			this._changedPage.Text = LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportChangedTab", "Changed ({0})"), "Changed ({0})", rep.ChangedCount);
			this._droppedPage.Text = LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportDroppedTab", "Dropped ({0})"), "Dropped ({0})", rep.DroppedCount);

			PopulateKeptView(this._keptView, rep.Kept);
			PopulateChangedView(this._changedView, rep.Changed);
			PopulateDroppedView(this._droppedView, rep.Dropped);

			this._shownReport = rep;
			this.RefreshSummary();
		}

		private void AddSectionSwitch(Control parent, ProfileImportSection section, string label)
		{
			CheckBox cb = new CheckBox
			{
				Name = "ImportSection" + section,
				Text = label,
				// "Cycle & Hotkeys" is shown whole: no mnemonic takes the "&"
				UseMnemonic = false,
				Checked = true,
				AutoSize = true,
				Margin = new Padding(4, 3, 12, 3)
			};
			cb.CheckedChanged += (s, e) => this.RefreshSummary();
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

		private void ValidateMultiProfiles()
		{
			if (this._profilesCheckList == null)
			{
				return;
			}

			bool anyChecked = this._profilesCheckList.CheckedItems.Count > 0;
			if (!anyChecked)
			{
				this._validationLabel.Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSelectProfilePrompt", "Select at least one profile to import.");
				this._importButton.Enabled = false;
			}
			else
			{
				this._validationLabel.Text = "";
				this._importButton.Enabled = true;
			}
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
			if (this._isMultiProfile)
			{
				List<string> selected = this._profilesCheckList.CheckedItems.Cast<string>().ToList();
				if (selected.Count == 0)
				{
					return;
				}

				this.Choice = new ProfileImportChoice(selected[0], this.GetEnabledSections(), selected);
				this.DialogResult = DialogResult.OK;
				this.Close();
			}
			else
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
		}

		// The Save click runs after the click, on the settings window's next message-loop turn (see MainForm.RunAfterClick)
		private void RunAfterSaveClick(Action action)
		{
			this._owner.RunAfterClick(() =>
			{
				if (!this.IsDisposed)
				{
					action();
				}
			});
		}

		private void SaveReportClick(object sender, EventArgs e)
		{
			string targetPath = null;
			if (this.SaveReportPathSeam != null)
			{
				targetPath = this.SaveReportPathSeam();
			}
			else
			{
				using (SaveFileDialog sfd = new SaveFileDialog())
				{
					sfd.Title = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSaveReportTitle", "Save Import Report");
					sfd.Filter = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportSaveFilter", "Text files (*.txt)|*.txt|All files (*.*)|*.*");
					sfd.FileName = "profile-import-report.txt";
					if (this._owner.ShowCommonDialog(sfd, this) == DialogResult.OK)
					{
						targetPath = sfd.FileName;
					}
				}
			}

			if (string.IsNullOrEmpty(targetPath))
			{
				return;
			}

			try
			{
				StringBuilder sb = new StringBuilder();
				if (this._isMultiProfile)
				{
					List<string> selected = this._profilesCheckList.CheckedItems.Cast<string>().ToList();
					if (selected.Count == 0)
					{
						selected = this._report.AvailableProfiles.ToList();
					}

					for (int i = 0; i < selected.Count; i++)
					{
						string profName = selected[i];
						ProfileImportReport sub = this._report.GetReportForProfile(profName);
						sb.AppendLine(sub.FormatAsText(profName, this.GetEnabledSections()));
						if (i < selected.Count - 1)
						{
							sb.AppendLine();
						}
					}
				}
				else
				{
					sb.Append(this._report.FormatAsText(this._nameTextBox.Text.Trim(), this.GetEnabledSections()));
				}

				File.WriteAllText(targetPath, sb.ToString());
				this.ShowReportNotice(
					LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage.ImportReportSaved", "Report saved."));
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) // File write failure or access denied
			{
				this.ShowReportNotice(ex.Message);
			}
		}

		private void ShowReportNotice(string message)
		{
			DialogBase dialog = this._owner.BuildMessageDialog(message, this.Text);
			this._owner.RunPopup(dialog, null, null);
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
			lv.Items.Clear();
			foreach (ProfileImportEntry entry in entries)
			{
				ListViewItem item = new ListViewItem(SectionLabel(entry.Section));
				item.SubItems.Add(entry.Key);
				item.SubItems.Add(entry.NewValue ?? "");
				lv.Items.Add(item);
			}
			lv.EndUpdate();
			FitColumns(lv);
		}

		private static void PopulateChangedView(ListView lv, IReadOnlyList<ProfileImportEntry> entries)
		{
			lv.BeginUpdate();
			lv.Items.Clear();
			foreach (ProfileImportEntry entry in entries)
			{
				ListViewItem item = new ListViewItem(SectionLabel(entry.Section));
				item.SubItems.Add(entry.Key);
				item.SubItems.Add(entry.OldValue ?? "");
				item.SubItems.Add(entry.NewValue ?? "");
				item.SubItems.Add($"{ReasonLabel(entry.Reason)}: {entry.Detail}");
				lv.Items.Add(item);
			}
			lv.EndUpdate();
			FitColumns(lv);
		}

		private static void PopulateDroppedView(ListView lv, IReadOnlyList<ProfileImportEntry> entries)
		{
			lv.BeginUpdate();
			lv.Items.Clear();
			foreach (ProfileImportEntry entry in entries)
			{
				ListViewItem item = new ListViewItem(SectionLabel(entry.Section));
				item.SubItems.Add(entry.Key);
				item.SubItems.Add(ReasonLabel(entry.Reason));
				item.SubItems.Add(entry.Detail ?? "");
				lv.Items.Add(item);
			}
			lv.EndUpdate();
			FitColumns(lv);
		}
	}
}
