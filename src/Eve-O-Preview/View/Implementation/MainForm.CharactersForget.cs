using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Characters" page, part 5: Forget (settings GUI plan 4.1, 4.8 item 7) and its confirmation, and the row above the grid that holds the buttons
	// that move the selected character (the Available characters tab's filter). Forget is an item of the row's gear menu (MainForm.CharactersGear.cs),
	// offered with the switch on or off (plan 10.11 P12); it acts on the row whose gear was clicked, on the Available characters tab (a member's row of
	// the Cycle groups tab has the bin instead). The presenter takes the settings out; the view asks first, and says what goes: the settings of the
	// character in this profile by name and number, the cycle groups that still hold it by name, and the imported rows, which leave every profile.
	public partial class MainForm
	{
		private FlowLayoutPanel BuildCharactersViewBar()
		{
			FlowLayoutPanel bar = new FlowLayoutPanel
			{
				Name = "CharactersViewFlowPanel",
				Dock = DockStyle.Top,
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(30)),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				WrapContents = true,
				Padding = new Padding(0, 2, 0, 2),
				Margin = new Padding(0)
			};

			// The buttons that move the selected character in the view (the tabs above choose the view, MainForm.CharactersTabs.cs), and the
			// Available characters tab's filter
			bar.Controls.Add(this._characterMoveUpButton);
			bar.Controls.Add(this._characterMoveDownButton);
			bar.Controls.Add(this.BuildCharactersMoveToGroupButton());
			bar.Controls.Add(this.BuildExcludeSelectedGroupCheckBox());
			return bar;
		}

		// The grid's current row changed, or the rows were replaced: the placeholder row is shown with no rows, the move buttons follow the row,
		// and a character the player picked is the settings column's subject (a row the refresh made current is not a pick)
		private void UpdateCharactersSelection()
		{
			this.UpdateCharactersPlaceholder();
			this.UpdateCharactersMoveButtons();
			CharacterRow picked = this.SelectedCharacterRow();
			if ((this._charactersGridRefreshDepth == 0) && (picked != null) && (picked.Title != this._settingsPanelCharacterTitle))
			{
				this.ShowCharacterInSettingsPanel(picked.Title);
			}
		}

		public bool PromptForgetCharacter(string label, IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows, IReadOnlyList<string> cycleGroups = null)
		{
			return this.ShowConfirmDialog(
				this.ForgetCharacterMessage(label, removed, importedRows, cycleGroups),
				this.CharactersText("ForgetTitle", "Forget character"),
				defaultNo: true);
		}

		// "Forget EVE - Alpha?", the cycle groups that still hold it by name (nothing with none), what goes ("hotkey, label, 2 cycle groups, a
		// saved preview place"), the imported rows that leave every profile, and that other profiles keep theirs
		internal string ForgetCharacterMessage(string label, IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows, IReadOnlyList<string> cycleGroups = null)
		{
			return LocalizationExtensions.Format(this.CharactersText("ForgetPrompt", "Forget {0}?"), "Forget {0}?", label)
				+ this.ForgetStillInGroupsText(cycleGroups)
				+ this.ForgetDetailsText(removed, importedRows);
		}

		// "It is still in the cycle group Fleet." or "... the cycle groups Fleet, Scouts.", on its own line; empty with no group
		private string ForgetStillInGroupsText(IReadOnlyList<string> cycleGroups)
		{
			if ((cycleGroups == null) || (cycleGroups.Count == 0))
			{
				return string.Empty;
			}

			string names = string.Join(", ", cycleGroups);
			return "\n" + ((cycleGroups.Count == 1)
				? LocalizationExtensions.Format(this.CharactersText("ForgetStillInGroupOne", "It is still in the cycle group {0}."), "It is still in the cycle group {0}.", names)
				: LocalizationExtensions.Format(this.CharactersText("ForgetStillInGroupMany", "It is still in the cycle groups {0}."), "It is still in the cycle groups {0}.", names));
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

		// One setting of the table of 21 (ThumbnailConfiguration.GetAllClientSettings) with the places it held
		private string ForgetItemText(KeyValuePair<string, int> setting)
		{
			string key = (setting.Key == "CycleGroups") ? ((setting.Value == 1) ? "ForgetItem.CycleGroupsOne" : "ForgetItem.CycleGroupsMany") : "ForgetItem." + setting.Key;
			return LocalizationExtensions.Format(this.CharactersText(key, setting.Key), setting.Key, setting.Value);
		}
	}
}
