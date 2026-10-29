using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Import;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The Bring in settings screen (wizard redesign, step 3): the settings files found on this PC in a list, "Other file" and "Other
	// folder", and what comes after a profile was brought in: the screens after it show its settings, each with a line that says whose
	// they are. The import itself (the preview of what comes over, the saving, making the profile active) is the window's and the
	// presenter's; this form only asks for it and shows the result
	public sealed partial class WizardForm
	{
		private Label _bringInIntroLabel;
		private Label _bringInFoundLabel;
		private Label _bringInNoneLabel;
		private Label _bringInNextLabel;
		private readonly List<Label> _importedNotes = new List<Label>();
		private IReadOnlyList<DiscoveredConfigFile> _bringInFiles;
		private string _importedProfile;
		private string _bringInStatus = string.Empty;

		// The settings files found on this PC; nothing is picked to start with
		public ListBox BringInList { get; private set; }
		// Opens the preview of the picked file
		public Button BringInPreviewButton { get; private set; }
		public Button BringInOtherFileButton { get; private set; }
		public Button BringInOtherFolderButton { get; private set; }
		// What the last try did
		public Label BringInStatusLabel { get; private set; }
		// The name of the profile that was brought in and made active, or null
		public string ImportedProfile => this._importedProfile;

		private void BuildBringInScreen()
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.BringIn, "BringInScreen");
			this._bringInIntroLabel = this.NewWrappingLabel("BringInIntroLabel");
			this._bringInFoundLabel = this.NewWrappingLabel("BringInFoundLabel");
			this._bringInFoundLabel.Font = this._boldFont;
			this._bringInFoundLabel.Margin = new Padding(0, 0, 0, 2);
			this.BringInList = new ListBox
			{
				Name = "BringInList",
				IntegralHeight = false,
				HorizontalScrollbar = true,
				Height = this.LogicalToDeviceUnits(96),
				Dock = DockStyle.Top,
				Margin = new Padding(0, 0, 0, 4)
			};
			this._bringInNoneLabel = this.NewWrappingLabel("BringInNoneLabel");
			this._bringInNoneLabel.ForeColor = SystemColors.GrayText;
			this.BringInPreviewButton = this.NewButton("BringInPreviewButton");
			this.BringInPreviewButton.Enabled = false;
			this.BringInPreviewButton.Margin = new Padding(0, 4, 8, 4);
			this.BringInOtherFileButton = this.NewButton("BringInOtherFileButton");
			this.BringInOtherFileButton.Margin = new Padding(0, 4, 8, 4);
			this.BringInOtherFolderButton = this.NewButton("BringInOtherFolderButton");
			FlowLayoutPanel buttons = this.NewRow("BringInButtons");
			buttons.Controls.Add(this.BringInPreviewButton);
			buttons.Controls.Add(this.BringInOtherFileButton);
			buttons.Controls.Add(this.BringInOtherFolderButton);
			this.BringInStatusLabel = this.NewWrappingLabel("BringInStatusLabel");
			this.BringInStatusLabel.ForeColor = SystemColors.HotTrack;
			this.BringInStatusLabel.Visible = false;
			this._bringInNextLabel = this.NewWrappingLabel("BringInNextLabel");
			this._bringInNextLabel.ForeColor = SystemColors.GrayText;

			this.BringInList.SelectedIndexChanged += (sender, e) => this.BringInPreviewButton.Enabled = this.BringInList.SelectedIndex >= 0;
			this.BringInList.DoubleClick += (sender, e) => this.PreviewPickedFile();
			this.BringInPreviewButton.Click += (sender, e) => this.PreviewPickedFile();
			this.BringInOtherFileButton.Click += (sender, e) => this.BringInRequested?.Invoke(null);
			this.BringInOtherFolderButton.Click += (sender, e) => this.BringInFolderRequested?.Invoke();

			WizardForm.AddRow(screen, this._bringInIntroLabel);
			WizardForm.AddRow(screen, this._bringInFoundLabel);
			WizardForm.AddRow(screen, this.BringInList);
			WizardForm.AddRow(screen, this._bringInNoneLabel);
			WizardForm.AddRow(screen, buttons);
			WizardForm.AddRow(screen, this.BringInStatusLabel);
			WizardForm.AddRow(screen, this._bringInNextLabel);
			WizardForm.AddRow(screen, WizardForm.NewFill("BringInFill"), true);
		}

		// The picked file of the list goes to the preview (the window's import dialog, over this wizard)
		private void PreviewPickedFile()
		{
			int index = this.BringInList.SelectedIndex;
			if ((this._bringInFiles != null) && (index >= 0) && (index < this._bringInFiles.Count))
			{
				this.BringInRequested?.Invoke(this._bringInFiles[index].Path);
			}
		}

		// The list is read when the screen is first shown (the files are looked for then, not when the wizard opens)
		private void FillBringInList()
		{
			if (this._bringInFiles != null)
			{
				return;
			}

			this._bringInFiles = this.ImportFilesRequested?.Invoke() ?? Array.Empty<DiscoveredConfigFile>();
			this.BringInList.BeginUpdate();
			this.BringInList.Items.Clear();
			foreach (DiscoveredConfigFile file in this._bringInFiles)
			{
				this.BringInList.Items.Add($"{file.Path} ({file.LastModified:yyyy-MM-dd HH:mm})");
			}

			this.BringInList.EndUpdate();
			bool any = this._bringInFiles.Count > 0;
			this._bringInFoundLabel.Visible = any;
			this.BringInList.Visible = any;
			this._bringInNoneLabel.Visible = !any;
		}

		// What the last try did, in a line on the screen
		public void ShowBringInStatus(string text)
		{
			this._bringInStatus = text ?? string.Empty;
			this.BringInStatusLabel.Text = this._bringInStatus;
			this.BringInStatusLabel.Visible = this._bringInStatus.Length > 0;
			this.ApplyWidths();
		}

		// A profile was brought in and made active: the screens after this one show its settings, as the presenter read them (nothing is
		// written: these are values to show), and say whose they are
		public void ShowImportedProfile(WizardState state, string profileName)
		{
			if (state == null)
			{
				return;
			}

			this._importedProfile = profileName;
			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				this.LanguageCombo.SelectedItem = state.Language;
				this.ShowSwitchingChoice(state.Switching);
				this.SizeSmallRadio.Checked = state.PreviewSize == WizardPreviewSize.Small;
				this.SizeMediumRadio.Checked = state.PreviewSize == WizardPreviewSize.Medium;
				this.SizeLargeRadio.Checked = state.PreviewSize == WizardPreviewSize.Large;
				this.OpacityTrackBar.Value = Math.Min(Math.Max(state.OpacityPercent, this.OpacityTrackBar.Minimum), this.OpacityTrackBar.Maximum);
				this.OnTopCheckBox.Checked = state.PreviewsOnTop;
				this.SnapCheckBox.Checked = state.SnapToGrid;
				this.HideActiveCheckBox.Checked = state.HideActiveClientPreview;
				this.HighlightActiveCheckBox.Checked = state.HighlightActiveClient;
				this.ForwardKeyBox.SetHotkeySilently(state.ForwardKey);
				this.BackKeyBox.SetHotkeySilently(state.BackwardKey);
				this.GroupCheckBox.Checked = false;
				this.OutsideCheckBox.Checked = state.OutsideCheck;
			}
			finally
			{
				this._suppress = previous;
			}

			foreach (Label note in this._importedNotes)
			{
				note.Visible = true;
			}

			// The texts follow the language of the profile that came in
			this.RefreshTexts();
			this.ApplyWidths();
		}

		// A line at the top of the Switching, Cycle keys and Previews screens that says the settings shown are those of the profile brought
		// in (hidden until one was)
		private Label NewImportedNote(string name)
		{
			Label note = this.NewWrappingLabel(name);
			note.ForeColor = SystemColors.HotTrack;
			note.Visible = false;
			this._importedNotes.Add(note);
			return note;
		}

		private void RefreshBringInTexts()
		{
			this._bringInIntroLabel.Text = WizardForm.WizardText("BringInIntro",
				"Pick the settings file of your other preview program. EVE-O shows what it can take over and what it can't before anything is saved. Your file is not changed. The settings come in as a new profile.");
			this._bringInFoundLabel.Text = WizardForm.WizardText("BringInFound", "Found on this PC:");
			this._bringInNoneLabel.Text = WizardForm.WizardText("BringInNone",
				"No settings files of other programs or older EVE-O were found on this PC. Use Other file or Other folder to pick one yourself.");
			this.BringInPreviewButton.Text = WizardForm.WizardText("BringInPreview", "Look at the picked file…");
			this.BringInOtherFileButton.Text = WizardForm.WizardText("BringInOtherFile", "Other file…");
			this.BringInOtherFolderButton.Text = WizardForm.WizardText("BringInOtherFolder", "Other folder…");
			this._bringInNextLabel.Text = WizardForm.WizardText("BringInNext",
				"A profile you bring in becomes the active one, and the next screens show its settings. If you bring nothing in, they show the settings you have now.");

			const string note = "These are the settings of the profile \"{0}\" you brought in. Change what you want, or press Next to keep them as they are.";
			string noteText = LocalizationExtensions.Format(WizardForm.WizardText("ImportedNote", note), note, this._importedProfile ?? string.Empty);
			foreach (Label label in this._importedNotes)
			{
				label.Text = noteText;
			}
		}
	}
}
