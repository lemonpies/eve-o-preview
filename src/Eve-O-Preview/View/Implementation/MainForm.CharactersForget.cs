using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Characters" page, part 5: Forget and "Forget the examples" (settings GUI plan 4.1, 4.8 item 7) and their
	// confirmations. The two buttons sit in a row of their own under the filter row, above the grid and with the switch on or
	// off (plan 10.11 P12): a fresh profile's example rows can be cleared without Advanced. Forget acts on the grid's current
	// row. The presenter takes the settings out; the view asks first, and says what goes: the settings of the character in this
	// profile by name and number, and the imported rows, which leave every profile.
	public partial class MainForm
	{
		private Button _characterForgetButton;
		private Button _characterForgetExamplesButton;
		private Label _characterForgetHintLabel;

		public Button CharacterForgetButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterForgetButton;
			}
			private set => this._characterForgetButton = value;
		}

		public Button CharacterForgetExamplesButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterForgetExamplesButton;
			}
			private set => this._characterForgetExamplesButton = value;
		}

		// Why Forget is greyed (plan 3.11 rule 4): a disabled control shows no tooltip
		public Label CharacterForgetHintLabel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterForgetHintLabel;
			}
			private set => this._characterForgetHintLabel = value;
		}

		private FlowLayoutPanel BuildCharacterForgetBar()
		{
			FlowLayoutPanel bar = new FlowLayoutPanel
			{
				Name = "CharactersForgetFlowPanel",
				Dock = DockStyle.Top,
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(30)),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				WrapContents = true,
				Padding = new Padding(0, 2, 0, 2),
				Margin = new Padding(0)
			};

			this._characterForgetButton = new Button
			{
				Name = "CharacterForgetButton",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 0, 2, 0)
			};
			this._characterForgetButton.Click += (s, e) => this.RunAfterClick(() =>
			{
				CharacterRow row = this.SelectedCharacterRow();
				if (row != null)
				{
					this.CharacterForgetRequested?.Invoke(row.Title);
				}
			});

			this._characterForgetExamplesButton = new Button
			{
				Name = "CharacterForgetExamplesButton",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 0, 2, 0)
			};
			this._characterForgetExamplesButton.Click += (s, e) => this.RunAfterClick(() => this.CharacterExamplesForgetRequested?.Invoke());

			// Why Forget is greyed (plan 3.11 rule 4): a disabled control shows no tooltip
			this._characterForgetHintLabel = new Label
			{
				Name = "CharacterForgetHintLabel",
				AutoSize = true,
				Margin = new Padding(6, 5, 2, 0),
				ForeColor = SystemColors.GrayText,
				Visible = false
			};

			bar.Controls.Add(this._characterMoveUpButton);
			bar.Controls.Add(this._characterMoveDownButton);
			bar.Controls.Add(this._characterForgetButton);
			bar.Controls.Add(this._characterForgetExamplesButton);
			bar.Controls.Add(this._characterForgetHintLabel);
			// "Import characters…" (settings GUI step 12c, MainForm.CharacterImport.cs): here rather than in the filter row, which has no
			// room for a sixth control at the default window width
			bar.Controls.Add(this.BuildCharactersImportButton());
			return bar;
		}

		private void RefreshCharacterForgetTexts()
		{
			this._characterForgetButton.Text = this.CharactersText("CharacterForgetButton", "Forget…");
			this._characterForgetExamplesButton.Text = this.CharactersText("CharacterForgetExamplesButton", "Forget the examples…");
			this._characterForgetHintLabel.Text = this.CharactersText("CharacterForgetHintLabel", "Close the client first to forget it.");
			this._charactersToolTip.SetToolTip(this._characterForgetButton, this.CharactersText("CharacterForgetButton.ToolTip",
				"Takes this character's settings out of this profile, after asking. Not available while its client is open. Default: none"));
			this._charactersToolTip.SetToolTip(this._characterForgetExamplesButton, this.CharactersText("CharacterForgetExamplesButton.ToolTip",
				"Takes the settings of the example characters a new profile starts with out of this profile, after asking. Default: none"));
		}

		// The grid's current row changed, or the rows were replaced: Forget is
		// offered for the row when its client is not open and something of it is saved; the examples' button when some example
		// row can be forgotten
		private void UpdateCharactersSelection()
		{
			CharacterRow row = this.SelectedCharacterRow();
			this.CharacterForgetButton.Enabled = (row != null) && row.Details.CanForget;
			this.CharacterForgetHintLabel.Visible = (row != null) && row.IsOpen;
			this.CharacterForgetExamplesButton.Enabled = this._characterRows.Any(example => example.IsExample && example.Details.CanForget);

			int rowIndex = this._charactersGrid?.CurrentCell?.RowIndex ?? -1;
			int rowCount = this._shownCharacterRows.Count;
			string filter = (this._charactersFilterBox?.Text ?? string.Empty).Trim();
			bool canReorder = (row != null) && (filter.Length == 0) && (this.ShownKind() == CharactersShown.All);
			if (this._characterMoveUpButton != null)
			{
				this._characterMoveUpButton.Enabled = canReorder && (rowIndex > 0);
			}
			if (this._characterMoveDownButton != null)
			{
				this._characterMoveDownButton.Enabled = canReorder && (rowIndex >= 0) && (rowIndex < rowCount - 1);
			}
		}

		public bool PromptForgetCharacter(string label, IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows)
		{
			return this.ShowConfirmDialog(
				this.ForgetCharacterMessage(label, removed, importedRows),
				this.CharactersText("ForgetTitle", "Forget character"),
				defaultNo: true);
		}

		public bool PromptForgetExamples(int characters, IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows)
		{
			return this.ShowConfirmDialog(
				this.ForgetExamplesMessage(characters, removed, importedRows),
				this.CharactersText("ForgetExamplesTitle", "Forget the examples"),
				defaultNo: true);
		}

		// "Forget EVE - Alpha?", what goes ("hotkey, label, 2 cycle groups, a saved preview place"), the imported rows that leave
		// every profile, and that other profiles keep theirs
		internal string ForgetCharacterMessage(string label, IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows)
		{
			return LocalizationExtensions.Format(this.CharactersText("ForgetPrompt", "Forget {0}?"), "Forget {0}?", label) + this.ForgetDetailsText(removed, importedRows);
		}

		internal string ForgetExamplesMessage(int characters, IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows)
		{
			return LocalizationExtensions.Format(this.CharactersText("ForgetExamplesPrompt", "Forget the example characters ({0})?"), "Forget the example characters ({0})?", characters) + this.ForgetDetailsText(removed, importedRows);
		}

		private string ForgetDetailsText(IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows)
		{
			string text = string.Empty;
			string goes = string.Join(", ", (removed ?? new List<KeyValuePair<string, int>>()).Select(this.ForgetItemText));
			if (goes.Length > 0)
			{
				text += "\n\n" + LocalizationExtensions.Format(this.CharactersText("ForgetBody", "Taken out of this profile: {0}."), "Taken out of this profile: {0}.", goes);
			}

			if (importedRows > 0)
			{
				text += "\n" + LocalizationExtensions.Format(this.CharactersText("ForgetImported", "Imported rows, removed from every profile: {0}."), "Imported rows, removed from every profile: {0}.", importedRows);
			}

			return text + "\n" + this.CharactersText("ForgetOtherProfiles", "What other profiles have saved for it stays.");
		}

		// One setting of the table of 17 (ThumbnailConfiguration.GetAllClientSettings) with the places it held
		private string ForgetItemText(KeyValuePair<string, int> setting)
		{
			string key = (setting.Key == "CycleGroups") ? ((setting.Value == 1) ? "ForgetItem.CycleGroupsOne" : "ForgetItem.CycleGroupsMany") : "ForgetItem." + setting.Key;
			return LocalizationExtensions.Format(this.CharactersText(key, setting.Key), setting.Key, setting.Value);
		}
	}
}
