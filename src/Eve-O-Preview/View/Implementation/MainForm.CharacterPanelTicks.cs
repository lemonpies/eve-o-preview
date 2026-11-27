using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "Characters" page, the third column's daily tick boxes: Show name, Hide preview and Never minimize, which were columns of the grid's
	// rows, and the Login mark, which was the grid's read-only dot. They stand under the custom label, each with its name, and their text wraps
	// in the column, so a longer name in another language has its room where a column header had a word. They are made with the page, not with
	// the rest of the character's part (EnsureCharacterPanelPart), so the settings registry, the search and the tooltips find them by name
	// before a character is picked. Every tick goes to the presenter by the path the grid's cell used, and the presenter's push of the rows
	// fills them again
	public partial class MainForm
	{
		private CheckBox _characterShowNameCheckBox;
		private CheckBox _characterHidePreviewCheckBox;
		private CheckBox _characterNeverMinimizeCheckBox;
		private Label _characterLoginMarkLabel;

		public CheckBox CharacterShowNameCheckBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterShowNameCheckBox;
			}
		}

		public CheckBox CharacterHidePreviewCheckBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterHidePreviewCheckBox;
			}
		}

		public CheckBox CharacterNeverMinimizeCheckBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterNeverMinimizeCheckBox;
			}
		}

		public Label CharacterLoginMarkLabel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterLoginMarkLabel;
			}
		}

		// The tick boxes and the Login mark, under the label box of the character's part of the column
		private void BuildCharacterPanelTicks()
		{
			this._characterShowNameCheckBox = this.NewCharacterPanelTick("ShowNameCheckBox", (row, on) =>
			{
				row.ShowName = on;
				this.CharacterShowNameChanged?.Invoke(row.Title, on);
			});
			this._characterHidePreviewCheckBox = this.NewCharacterPanelTick("HidePreviewCheckBox", (row, on) =>
			{
				row.HidePreview = on;
				this.ThumbnailStateChanged?.Invoke(row.Title, on);
			});
			this._characterNeverMinimizeCheckBox = this.NewCharacterPanelTick("NeverAutoMinimizeCheckBox", (row, on) =>
			{
				row.NeverAutoMinimize = on;
				this.CharacterNeverAutoMinimizeChanged?.Invoke(row.Title, on);
			});
			this._characterShowNameCheckBox.Margin = new Padding(0, this.LogicalToDeviceUnits(2), 0, this.LogicalToDeviceUnits(2));

			// Read only, shown for a character listed as an account's login-screen character: it is set in the Login screens… window
			this._characterLoginMarkLabel = new Label
			{
				Name = "LoginMarkLabel",
				AutoSize = true,
				Visible = false,
				Margin = new Padding(0, this.LogicalToDeviceUnits(2), 0, this.LogicalToDeviceUnits(2))
			};

			this._characterSettingsPanel.Controls.AddRange(new Control[]
			{
				this._characterShowNameCheckBox, this._characterHidePreviewCheckBox, this._characterNeverMinimizeCheckBox, this._characterLoginMarkLabel
			});
		}

		// A tick box of the character shown: the row takes the tick at once and it is reported for that row only
		private CheckBox NewCharacterPanelTick(string name, Action<CharacterRow, bool> report)
		{
			CheckBox box = new CheckBox
			{
				Name = name,
				AutoSize = true,
				Margin = new Padding(0, 0, 0, this.LogicalToDeviceUnits(2))
			};
			box.CheckedChanged += (sender, e) =>
			{
				CharacterRow row = this.CharacterPanelRow();
				if ((row == null) || this._suppressSettingsPanelEvents)
				{
					return;
				}

				report(row, box.Checked);
			};
			return box;
		}

		// The boxes from the row shown; the caller has the column's events suppressed
		private void FillCharacterPanelTicks(CharacterRow row)
		{
			this._characterShowNameCheckBox.Checked = row.ShowName;
			this._characterHidePreviewCheckBox.Checked = row.HidePreview;
			this._characterNeverMinimizeCheckBox.Checked = row.NeverAutoMinimize;
			this._characterLoginMarkLabel.Visible = row.IsLoginScreenCharacter;
		}

		private void RefreshCharacterPanelTickTexts()
		{
			this._characterShowNameCheckBox.Text = this.CharactersText("ShowNameCheckBox", "Show name");
			this._characterHidePreviewCheckBox.Text = this.CharactersText("HidePreviewCheckBox", "Hide preview");
			this._characterNeverMinimizeCheckBox.Text = this.CharactersText("NeverAutoMinimizeCheckBox", "Never minimize");
			this._characterLoginMarkLabel.Text = this.CharactersText("LoginMarkLabel", "Login-screen character");
		}

		// Each tooltip ends in its default, as every tooltip of the page does; the Login mark's says where it is set
		private void InitCharacterPanelTickToolTips()
		{
			this._charactersToolTip.SetToolTip(this._characterShowNameCheckBox, this.CharactersText("ShowNameCheckBox.ToolTip",
				"Shows the character's name on its preview; off hides the name (the global Show overlay switch hides all names). Default: On"));
			this._charactersToolTip.SetToolTip(this._characterHidePreviewCheckBox, this.CharactersText("HidePreviewCheckBox.ToolTip",
				"No preview for this client. Default: Off"));
			this._charactersToolTip.SetToolTip(this._characterNeverMinimizeCheckBox, this.CharactersText("NeverAutoMinimizeCheckBox.ToolTip",
				"Keeps this client up and its preview live; not the CPU boost. Default: Off"));
			this._charactersToolTip.SetToolTip(this._characterLoginMarkLabel, this.CharactersText("LoginMarkCellText",
				"Listed as a login-screen character (set in the Login screens… window on the General page)."));
		}

		// The label being typed is reverted (the typed text goes) when the profile changes (CancelCharactersEdit, before the other profile's rows
		// are pushed) and on Esc in the label box (SettingsPanelBoxKey): either way leaving the box writes nothing into the other profile, as the
		// grid's Label cell ended its edit while the label was typed there. It does not depend on which control has the focus
		private void CancelCharacterLabelEdit()
		{
			if ((this._characterLabelBox == null) || !this._characterLabelBox.Modified)
			{
				return;
			}

			this._characterLabelBox.Text = this.CharacterPanelRow()?.ClientLabel ?? string.Empty;
			this._characterLabelBox.Modified = false;
		}

		// The tick boxes as wide as the column, as high as their words wrapped in it; the mark's text wraps too
		private void FitCharacterPanelTicks(int inner)
		{
			foreach (CheckBox box in new[] { this._characterShowNameCheckBox, this._characterHidePreviewCheckBox, this._characterNeverMinimizeCheckBox })
			{
				this.FitCharacterPanelCheckBox(box, inner - box.Margin.Horizontal);
			}

			this._characterLoginMarkLabel.MaximumSize = new Size(Math.Max(1, inner - this._characterLoginMarkLabel.Margin.Horizontal), 0);
		}

		// The search found one of the character's settings in the column (the label box too): the column shows a character - the one it shows,
		// else the grid's current row's, else the first character's - with that row picked in the grid, and the control is focused there. False
		// when the control is no part of the character's column
		private bool FocusCharacterPanelControl(string controlName)
		{
			Control[] found = (this._characterSettingsPanel == null) ? Array.Empty<Control>() : this._characterSettingsPanel.Controls.Find(controlName, true);
			if (found.Length == 0)
			{
				return false;
			}

			string title = this._settingsPanelCharacterTitle ?? this.SelectedCharacterRow()?.Title ?? this.ShownCharacterAt(this.FirstCharacterRowIndex())?.Title;
			if (title == null)
			{
				// No character to show: the grid, where one arrives
				this.RequestSearchFocus(this._charactersGrid);
				return true;
			}

			int rowIndex = this.IndexOfShownCharacter(title);
			if ((rowIndex >= 0) && (this.SelectedCharacterRow()?.Title != title))
			{
				this._charactersGrid.CurrentCell = this._charactersGrid[this._charactersGrid.Columns[MainForm.CharacterNameColumn].Index, rowIndex];
			}

			this.ShowCharacterInSettingsPanel(title);
			this._settingsPanelFlow.ScrollControlIntoView(found[0]);
			this.RequestSearchFocus(MainForm.SearchFocusTarget(found[0]));
			return true;
		}
	}
}
