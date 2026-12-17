using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Other…" window, part 4 (GUI G7 step 3): in the card of an application row, what was left only on the Other programs page
	// before it went.
	// - The program's Preview setting (which of its windows get a preview: only those with an entry, every window, or the main window
	//   only), on every row whose program is known: an entry's row, the row of an "every window" program's windows, and a window by its
	//   title once its program was found from the open window (MainForm.ApplicationProgramRequested). It is the program's, not the
	//   row's: the line under it says so. On a row of windows without an entry a change names those windows anew: the presenter asks
	//   first, then closes the window, or refuses "only windows with an entry" for a program without an entry.
	// - "Remove this entry…" under an entry's settings, and "Remove the program…" under the Preview setting. The presenter asks first
	//   (the page's questions; the last entry of a program on "only windows with an entry" takes the program with it) and closes the
	//   window when the entry or the program is gone.
	// Each is reported after the click's or the pick's own turn (MainForm.RunAfterClick, as the create button), since the presenter may
	// close the window then
	internal sealed partial class CharacterOtherForm
	{
		// The Preview choices, in the order the list shows them (the Other programs page's order)
		private static readonly OtherProgramPreview[] ApplicationPreviewChoices = { OtherProgramPreview.WithEntry, OtherProgramPreview.EveryWindow, OtherProgramPreview.MainWindowOnly };

		private FlowLayoutPanel _applicationProgramPanel;

		public Label ApplicationPreviewLabel { get; private set; }
		public ComboBox ApplicationPreviewCombo { get; private set; }
		public Label ApplicationPreviewHintLabel { get; private set; }
		public Button ApplicationRemoveProgramButton { get; private set; }
		public Button ApplicationRemoveEntryButton { get; private set; }

		// "Remove this entry…", the last row of an entry's settings
		private Control BuildApplicationRemoveEntryButton()
		{
			this.ApplicationRemoveEntryButton = this.NewApplicationButton("CharacterApplicationRemoveEntryButton");
			this.ApplicationRemoveEntryButton.Margin = new Padding(0, this.U(6), 0, 0);
			this.ApplicationRemoveEntryButton.Click += (sender, e) =>
				this.Edit(row => this._owner.RunAfterClick(() => this._owner.ApplicationEntryRemoveRequested?.Invoke(row.Title)));
			return this.ApplicationRemoveEntryButton;
		}

		// The program's settings, under the entry's or under the windows without one: the Preview choice with its label above it (so a
		// long label in any language doesn't widen the card), the line saying whose setting it is, and "Remove the program…"
		private Control BuildApplicationProgramPanel()
		{
			this._applicationProgramPanel = new FlowLayoutPanel
			{
				Name = "CharacterApplicationProgramPanel",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, this.U(12), 0, 0),
				Visible = false
			};

			this.ApplicationPreviewLabel = new Label { Name = "CharacterApplicationPreviewLabel", AutoSize = true, Margin = new Padding(0, 0, 0, this.U(4)) };
			this.ApplicationPreviewCombo = new ComboBox { Name = "CharacterApplicationPreviewCombo", DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 0, 0, this.U(4)) };
			this.ApplicationPreviewCombo.SelectedIndexChanged += (sender, e) => this.ReportApplicationPreview();
			// A hint by its name, so the V6 look keeps it muted when the window is styled again (MainForm.StyleV6Control)
			this.ApplicationPreviewHintLabel = new Label
			{
				Name = "CharacterApplicationPreviewHintLabel",
				AutoSize = true,
				MaximumSize = new Size(this.U(360), 0),
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(0, 0, 0, this.U(8))
			};
			this.ApplicationRemoveProgramButton = this.NewApplicationButton("CharacterApplicationRemoveProgramButton");
			this.ApplicationRemoveProgramButton.Click += (sender, e) =>
				this.Edit(row => this._owner.RunAfterClick(() => this._owner.ApplicationProgramRemoveRequested?.Invoke(row.Title)));

			this._applicationProgramPanel.Controls.Add(this.ApplicationPreviewLabel);
			this._applicationProgramPanel.Controls.Add(this.ApplicationPreviewCombo);
			this._applicationProgramPanel.Controls.Add(this.ApplicationPreviewHintLabel);
			this._applicationProgramPanel.Controls.Add(this.ApplicationRemoveProgramButton);
			return this._applicationProgramPanel;
		}

		// A button of the card: 26 px high ('s rule) and as wide as its text
		private Button NewApplicationButton(string name)
		{
			return new Button
			{
				Name = name,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(70), this.U(26)),
				MaximumSize = new Size(0, this.U(26)),
				Margin = Padding.Empty
			};
		}

		// The texts of the program's settings and of the remove buttons (ApplyApplicationTexts), each tooltip ending in "Default: ..."
		private void ApplyApplicationProgramTexts()
		{
			this.ApplicationPreviewLabel.Text = this.T("ApplicationPreviewLabel", "Windows of the program with a preview:");
			this.ApplicationPreviewCombo.AccessibleName = this.ApplicationPreviewLabel.Text.TrimEnd(':', ' ', '：');
			string previewTip = this.T("ApplicationPreviewLabel.ToolTip",
				"Which windows of the program get a preview: only those with an entry, every window (those without an entry share one row under the program's name), or its main window only, by its title. It applies to every window of the program. On a row of windows without an entry a change asks first, then closes this window: the row no longer stands for them. Only windows with an entry needs an entry first. Default: Only windows with an entry for a program added on the Other programs tab; Main window only (as before) for one listed earlier");
			this._toolTip.SetToolTip(this.ApplicationPreviewLabel, previewTip);
			this._toolTip.SetToolTip(this.ApplicationPreviewCombo, previewTip);

			// The choices keep their pick; nothing is reported while they are filled in again
			this._filling++;
			try
			{
				int selected = this.ApplicationPreviewCombo.SelectedIndex;
				this.ApplicationPreviewCombo.Items.Clear();
				this.ApplicationPreviewCombo.Items.Add(this.ProgramChoiceText("PreviewWithEntry", "Only windows with an entry"));
				this.ApplicationPreviewCombo.Items.Add(this.ProgramChoiceText("PreviewEveryWindow", "Every window"));
				this.ApplicationPreviewCombo.Items.Add(this.ProgramChoiceText("PreviewMainWindowOnly", "Main window only (as before)"));
				this.ApplicationPreviewCombo.SelectedIndex = selected;
			}
			finally
			{
				this._filling--;
			}

			this.ApplicationRemoveEntryButton.Text = this.T("ApplicationRemoveEntryButton", "Remove this entry…");
			this._toolTip.SetToolTip(this.ApplicationRemoveEntryButton, this.T("ApplicationRemoveEntryButton.ToolTip",
				"Takes this entry from its program, after a question. The settings saved under its name stay in the profile; its window is then one of the program's windows without an entry. The last entry of a program that shows only its windows with an entry takes the program off the list with it. Default: none"));
			this.ApplicationRemoveProgramButton.Text = this.T("ApplicationRemoveProgramButton", "Remove the program…");
			this._toolTip.SetToolTip(this.ApplicationRemoveProgramButton, this.T("ApplicationRemoveProgramButton.ToolTip",
				"Takes the program off the list of programs whose windows get a preview, with all its entries, after a question. The settings saved under their names stay in the profile. Default: none"));
		}

		// The three choices are the Other programs page's own texts, translated in every language (MainForm.OtherProgramsLocaleSection)
		private string ProgramChoiceText(string name, string english)
		{
			return this._owner.TabText(MainForm.OtherProgramsLocaleSection, name, english);
		}

		// The line that names the row's program (UpdateApplicationTexts)
		private void UpdateApplicationProgramTexts(string program)
		{
			this.ApplicationPreviewHintLabel.Text = LocalizationExtensions.Format(this.T("ApplicationPreviewHintLabel", "Applies to every window of {0}, not only to this row."),
				"Applies to every window of {0}, not only to this row.", program ?? string.Empty);
		}

		// Fills the program's settings from the row (FillApplication, while nothing is reported): shown while the program is known
		private void FillApplicationProgram(ApplicationDetails application)
		{
			string program = application?.Program;
			this._applicationProgramPanel.Visible = program != null;
			if (program == null)
			{
				return;
			}

			int index = Array.IndexOf(CharacterOtherForm.ApplicationPreviewChoices, application.Preview);
			if (this.ApplicationPreviewCombo.SelectedIndex != index)
			{
				this.ApplicationPreviewCombo.SelectedIndex = index;
			}
		}

		// A pick of the Preview choice, reported when it differs from the row's
		private void ReportApplicationPreview()
		{
			int index = this.ApplicationPreviewCombo.SelectedIndex;
			if ((index < 0) || (index >= CharacterOtherForm.ApplicationPreviewChoices.Length))
			{
				return;
			}

			OtherProgramPreview preview = CharacterOtherForm.ApplicationPreviewChoices[index];
			this.Edit(row =>
			{
				ApplicationDetails application = row.Details.Application;
				if ((application?.Program == null) || (application.Preview == preview))
				{
					return;
				}

				// The row shows the pick until the presenter pushes the rows again
				application.Preview = preview;
				string title = row.Title;
				this._owner.RunAfterClick(() => this._owner.ApplicationPreviewChanged?.Invoke(title, preview));
			});
		}

		// The Preview list as wide as its longest choice in the window's font (SizeApplicationCard, after the window is styled)
		private void SizeApplicationPreviewCombo()
		{
			if (this.ApplicationPreviewCombo == null)
			{
				return;
			}

			int widest = this.ApplicationPreviewCombo.Items.Cast<object>()
				.Select(item => TextRenderer.MeasureText(item.ToString(), this.ApplicationPreviewCombo.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width)
				.DefaultIfEmpty(this.U(120)).Max();
			this.ApplicationPreviewCombo.Width = widest + SystemInformation.VerticalScrollBarWidth + this.U(16);
		}
	}
}
