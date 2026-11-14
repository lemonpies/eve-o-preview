using System;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Game log screen of the setup wizard (game-log design 4.1 and question 6): the main switch with what it does, and where the logs
	// are, the default folder or one of the player's own. It shows the settings as they are and writes nothing until the player acts; the
	// tick boxes are in the "Which events…" window, not here
	public sealed partial class WizardForm
	{
		private Label _gameLogIntroLabel;
		private Label _gameLogHintLabel;
		private Label _gameLogFolderHeadingLabel;
		private Label _gameLogCustomHintLabel;

		public CheckBox GameLogCheckBox { get; private set; }
		public RadioButton GameLogDefaultFolderRadio { get; private set; }
		public RadioButton GameLogCustomFolderRadio { get; private set; }
		public TextBox GameLogFolderTextBox { get; private set; }

		public Action<bool> GameLogChosen { get; set; }
		// The folder the player chose; empty for the default one
		public Action<string> GameLogFolderChosen { get; set; }

		private void BuildGameLogScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.GameLog, "GameLogScreen");
			this._gameLogIntroLabel = this.NewWrappingLabel("GameLogIntroLabel");
			this.GameLogCheckBox = this.NewCheckBox("GameLogCheckBox");
			this._gameLogHintLabel = this.NewHint("GameLogHintLabel");
			this._gameLogFolderHeadingLabel = this.NewWrappingLabel("GameLogFolderHeadingLabel");
			this.GameLogDefaultFolderRadio = this.NewRadio("GameLogDefaultFolderRadio", true);
			this.GameLogCustomFolderRadio = this.NewRadio("GameLogCustomFolderRadio", true);
			this.GameLogFolderTextBox = new TextBox { Name = "GameLogWizardFolderTextBox", Width = this.LogicalToDeviceUnits(420), Margin = new Padding(this.LogicalToDeviceUnits(20), 0, 0, 2) };
			this._gameLogCustomHintLabel = this.NewHint("GameLogCustomHintLabel");
			this.ShowGameLogSettings(state);

			this.GameLogCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.GameLogChosen?.Invoke(this.GameLogCheckBox.Checked);
				}
			};
			this.GameLogDefaultFolderRadio.CheckedChanged += (sender, e) =>
			{
				if (this.GameLogDefaultFolderRadio.Checked && !this._suppress)
				{
					this.GameLogFolderTextBox.Enabled = false;
					this.GameLogFolderChosen?.Invoke(string.Empty);
				}
			};
			this.GameLogCustomFolderRadio.CheckedChanged += (sender, e) =>
			{
				if (this.GameLogCustomFolderRadio.Checked && !this._suppress)
				{
					this.GameLogFolderTextBox.Enabled = true;
					this.ReportGameLogFolder();
				}
			};
			// Taken when the box is left and at Next, not per key: a half-typed path is no folder
			this.GameLogFolderTextBox.Leave += (sender, e) => this.ReportGameLogFolder();

			WizardForm.AddRow(screen, this._gameLogIntroLabel);
			WizardForm.AddRow(screen, this.NewImportedNote("GameLogImportedNote"));
			WizardForm.AddRow(screen, this.GameLogCheckBox);
			WizardForm.AddRow(screen, this._gameLogHintLabel);
			WizardForm.AddRow(screen, this._gameLogFolderHeadingLabel);
			WizardForm.AddRow(screen, this.GameLogDefaultFolderRadio);
			WizardForm.AddRow(screen, this.GameLogCustomFolderRadio);
			WizardForm.AddRow(screen, this.GameLogFolderTextBox);
			WizardForm.AddRow(screen, this._gameLogCustomHintLabel);
			this.BuildUpdateCheckRow(screen, state);
			WizardForm.AddRow(screen, WizardForm.NewFill("GameLogFill"), true);
		}

		// Shows the settings without reporting them
		private void ShowGameLogSettings(WizardState state)
		{
			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				bool custom = !string.IsNullOrEmpty(state.GameLogFolder);
				this.GameLogCheckBox.Checked = state.GameLogEnabled;
				this.GameLogDefaultFolderRadio.Checked = !custom;
				this.GameLogCustomFolderRadio.Checked = custom;
				this.GameLogFolderTextBox.Text = state.GameLogFolder ?? string.Empty;
				this.GameLogFolderTextBox.Enabled = custom;
			}
			finally
			{
				this._suppress = previous;
			}
		}

		// The custom folder as it is typed; nothing while the default one is ticked
		private void ReportGameLogFolder()
		{
			if (this.GameLogCustomFolderRadio.Checked && !this._suppress)
			{
				this.GameLogFolderChosen?.Invoke(this.GameLogFolderTextBox.Text.Trim());
			}
		}

		private void RefreshGameLogTexts()
		{
			this._gameLogIntroLabel.Text = WizardForm.WizardText("GameLogIntro",
				"EVE-O can read EVE's log files, read only, and show what they say on the previews. Nothing leaves this PC.");
			this.GameLogCheckBox.Text = WizardForm.WizardText("GameLogCheckBox", "Read EVE's game logs");
			this._gameLogHintLabel.Text = WizardForm.WizardText("GameLogHint",
				"Ticked: previews show the system name and markers from the game log. Unticked: they show none of them, and the reader never starts. The events are chosen in \"Which events…\" on the Overlay page.");
			this._gameLogFolderHeadingLabel.Text = WizardForm.WizardText("GameLogFolderHeading", "Where are the logs?");
			this.GameLogDefaultFolderRadio.Text = WizardForm.WizardText("GameLogDefaultFolder", "The default folder (EVE\\logs in your documents)");
			this.GameLogCustomFolderRadio.Text = WizardForm.WizardText("GameLogCustomFolder", "A folder of my own:");
			this._gameLogCustomHintLabel.Text = WizardForm.WizardText("GameLogCustomHint",
				"The folder that holds Gamelogs and Chatlogs. Only needed when EVE runs under Wine or Proton in another prefix than EVE-O.");
		}
	}
}
