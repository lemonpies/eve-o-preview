using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "Characters" page, part 5: Forget and "Forget the examples" (settings GUI plan 4.1, 4.8 item 7) in the detail panel,
	// and their confirmations. The presenter takes the settings out; the view asks first, and says what goes: the settings of
	// the character in this profile by name and number, and the imported rows, which leave every profile.
	public partial class MainForm
	{
		private void BuildCharacterForgetControls(FlowLayoutPanel column)
		{
			this.CharacterForgetButton = new Button
			{
				Name = "CharacterForgetButton",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, this.LogicalToDeviceUnits(2), this.LogicalToDeviceUnits(6), 0)
			};
			this.CharacterForgetButton.Click += (s, e) =>
			{
				CharacterRow row = this._characterDetailsRow;
				if (row != null)
				{
					this.CharacterForgetRequested?.Invoke(row.Title);
				}
			};

			this.CharacterForgetExamplesButton = new Button
			{
				Name = "CharacterForgetExamplesButton",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, this.LogicalToDeviceUnits(2), 0, 0)
			};
			this.CharacterForgetExamplesButton.Click += (s, e) => this.CharacterExamplesForgetRequested?.Invoke();

			this.AddDetailsRow(column, this.CharacterForgetButton, this.CharacterForgetExamplesButton);

			// Why Forget is greyed (plan 3.11 rule 4): a disabled control shows no tooltip
			this.CharacterForgetHintLabel = new Label
			{
				Name = "CharacterForgetHintLabel",
				AutoSize = false,
				Size = new Size(this.LogicalToDeviceUnits(MainForm.CharacterDetailsLeftWidth), this.LogicalToDeviceUnits(16)),
				AutoEllipsis = true,
				Margin = new Padding(0, this.LogicalToDeviceUnits(2), 0, 0),
				ForeColor = SystemColors.GrayText,
				Visible = false
			};
			column.Controls.Add(this.CharacterForgetHintLabel);
		}

		private void RefreshCharacterForgetTexts()
		{
			this.CharacterForgetButton.Text = this.CharactersText("CharacterForgetButton", "Forget…");
			this.CharacterForgetExamplesButton.Text = this.CharactersText("CharacterForgetExamplesButton", "Forget the examples…");
			this.CharacterForgetHintLabel.Text = this.CharactersText("CharacterForgetHintLabel", "Close the client first to forget it.");
			this._charactersToolTip.SetToolTip(this.CharacterForgetButton, this.CharactersText("CharacterForgetButton.ToolTip",
				"Takes this character's settings out of this profile, after asking. Not available while its client is open. Default: none"));
			this._charactersToolTip.SetToolTip(this.CharacterForgetExamplesButton, this.CharactersText("CharacterForgetExamplesButton.ToolTip",
				"Takes the settings of the example characters a new profile starts with out of this profile, after asking. Default: none"));
		}

		// Forget is offered for the row shown when its client is not open and something of it is saved; the examples' button
		// when some example row can be forgotten
		private void UpdateCharacterForgetControls(CharacterRow row)
		{
			this.CharacterForgetButton.Enabled = (row != null) && row.Details.CanForget;
			this.CharacterForgetHintLabel.Visible = (row != null) && row.IsOpen;
			this.CharacterForgetExamplesButton.Enabled = this._characterRows.Any(example => example.IsExample && example.Details.CanForget);
		}

		public virtual bool PromptForgetCharacter(string label, IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows)
		{
			return MessageBox.Show(this, this.ForgetCharacterMessage(label, removed, importedRows),
				this.CharactersText("ForgetTitle", "Forget character"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
		}

		public virtual bool PromptForgetExamples(int characters, IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows)
		{
			return MessageBox.Show(this, this.ForgetExamplesMessage(characters, removed, importedRows),
				this.CharactersText("ForgetExamplesTitle", "Forget the examples"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
		}

		// "Forget EVE - Alpha?", what goes ("hotkey, alias, 2 cycle groups, a saved preview place"), the imported rows that leave
		// every profile, and that other profiles keep theirs
		internal string ForgetCharacterMessage(string label, IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows)
		{
			return string.Format(this.CharactersText("ForgetPrompt", "Forget {0}?"), label) + this.ForgetDetailsText(removed, importedRows);
		}

		internal string ForgetExamplesMessage(int characters, IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows)
		{
			return string.Format(this.CharactersText("ForgetExamplesPrompt", "Forget the example characters ({0})?"), characters) + this.ForgetDetailsText(removed, importedRows);
		}

		private string ForgetDetailsText(IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows)
		{
			string text = string.Empty;
			string goes = string.Join(", ", (removed ?? new List<KeyValuePair<string, int>>()).Select(this.ForgetItemText));
			if (goes.Length > 0)
			{
				text += "\n\n" + string.Format(this.CharactersText("ForgetBody", "Taken out of this profile: {0}."), goes);
			}

			if (importedRows > 0)
			{
				text += "\n" + string.Format(this.CharactersText("ForgetImported", "Imported rows, removed from every profile: {0}."), importedRows);
			}

			return text + "\n" + this.CharactersText("ForgetOtherProfiles", "What other profiles have saved for it stays.");
		}

		// One setting of the table of 17 (ThumbnailConfiguration.GetAllClientSettings) with the places it held
		private string ForgetItemText(KeyValuePair<string, int> setting)
		{
			string key = (setting.Key == "CycleGroups") ? ((setting.Value == 1) ? "ForgetItem.CycleGroupsOne" : "ForgetItem.CycleGroupsMany") : "ForgetItem." + setting.Key;
			return string.Format(this.CharactersText(key, setting.Key), setting.Value);
		}
	}
}
