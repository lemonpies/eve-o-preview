using System;
using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// A configuration brought in from the wizard (wizard redesign, step 3: from the Characters page's "Import configuration…",
	// MainForm.CharactersImportConfiguration.cs, where the Import configuration screen's list and its "Other file…" and "Other folder…"
	// went): the line on the Characters page that says what the last try did, and what comes after a profile was brought: the screens
	// after it show its settings, each with a line that says whose they are. The import itself (the preview of what comes over, the
	// saving, making the profile active) is the window's and the presenter's; this form only shows the result
	public sealed partial class WizardForm
	{
		private readonly List<Label> _importedNotes = new List<Label>();
		private string _importedProfile;

		// What the last try did, on the Characters page under its intro (hidden before the first try)
		public Label BringInStatusLabel { get; private set; }
		// The name of the profile that was brought in and made active, or null
		public string ImportedProfile => this._importedProfile;

		private Label NewBringInStatusLabel()
		{
			this.BringInStatusLabel = this.MarkMuted(this.NewWrappingLabel("BringInStatusLabel"));
			this.BringInStatusLabel.Visible = false;
			return this.BringInStatusLabel;
		}

		// What the last try did, in a line on the screen
		public void ShowBringInStatus(string text)
		{
			string status = text ?? string.Empty;
			this.BringInStatusLabel.Text = status;
			this.BringInStatusLabel.Visible = status.Length > 0;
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
				this.OpacityTrackBar.Value = Math.Min(Math.Max(state.OpacityPercent, this.OpacityTrackBar.Minimum), this.OpacityTrackBar.Maximum);
				this.OnTopCheckBox.Checked = state.PreviewsOnTop;
				this.SnapCheckBox.Checked = state.SnapToGrid;
				this.HideActiveCheckBox.Checked = state.HideActiveClientPreview;
				this.HighlightActiveCheckBox.Checked = state.HighlightActiveClient;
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

			// The Done screen's tray line follows the profile that came in, not the one the wizard opened with
			this._state.MinimizeToTray = state.MinimizeToTray;

			// The texts follow the language of the profile that came in
			this.RefreshTexts();
			this.ApplyWidths();
		}

		// A line at the top of the Switching and Previews screens that says the settings shown are those of the profile brought
		// in (hidden until one was)
		private Label NewImportedNote(string name)
		{
			Label note = this.MarkMuted(this.NewWrappingLabel(name));
			note.Visible = false;
			this._importedNotes.Add(note);
			return note;
		}

		private void RefreshImportedNoteTexts()
		{
			const string note = "These are the settings of the profile \"{0}\" you brought in. Change what you want, or press Next to keep them as they are.";
			string noteText = LocalizationExtensions.Format(WizardForm.WizardText("ImportedNote", note), note, this._importedProfile ?? string.Empty);
			foreach (Label label in this._importedNotes)
			{
				label.Text = noteText;
			}
		}
	}
}
