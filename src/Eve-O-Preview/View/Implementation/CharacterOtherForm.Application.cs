using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Other…" window, part 3 (GUI G7 step 2, design note 2.3): the card of an application row, another program's window. A
	// character's window has none: the card is made only for a row of another program, with the window.
	// - An entry: what the former Other programs page edited per entry, saved to the same entry the same way (the presenter's
	//   SaveApplicationEntry goes through the page's former edit, ApplyOtherProgramEntryEdit): its name (a rename takes its settings
	//   along and must be free), the text its window's title contains, its app window, keep until closed, what its preview shows
	//   while another tab is in front, and whether its window's position is restored. Every edit is reported whole
	//   (ApplicationEntryChanged), as the page reported an entry's row.
	// - A program's windows without an entry: "Create a permanent entry for this window" (ApplicationEntryCreateRequested). A
	// window that goes by its title has its program found from the open window, so the action waits until it is open; one of the
	// program's name ("every window") knows its program. A typed text is reported when it is taken: the box is left, Enter is
	// pressed, or the window closes (OnFormClosing). A push of the rows leaves a box alone while a text is being typed there, as it
	// leaves the size numbers. The program's own settings and the removal of the entry or the program (GUI G7 step 3):
	// CharacterOtherForm.ApplicationProgram.cs
	internal sealed partial class CharacterOtherForm
	{
		private CardControl _applicationCard;
		private FlowLayoutPanel _applicationContent;
		private TableLayoutPanel _applicationEntryTable;
		private FlowLayoutPanel _applicationNoEntryPanel;
		private Label _applicationNameLabel;
		private Label _applicationMatchLabel;
		private Label _applicationAppWindowLabel;
		// The texts the boxes were last filled with or reported: a box whose text differs is being typed in
		private string _filledName = string.Empty;
		private string _filledMatch = string.Empty;
		private string _filledAppWindow = string.Empty;

		// The card, or null in a character's window
		public CardControl ApplicationCard => this._applicationCard;
		public Label ApplicationProgramLabel { get; private set; }
		public TextBox ApplicationNameBox { get; private set; }
		public TextBox ApplicationMatchBox { get; private set; }
		public TextBox ApplicationAppWindowBox { get; private set; }
		public CheckBox ApplicationKeepCheckBox { get; private set; }
		public Label ApplicationBackgroundLabel { get; private set; }
		public SegmentedButton ApplicationBackgroundPlaceholderRadio { get; private set; }
		public SegmentedButton ApplicationBackgroundShowRadio { get; private set; }
		public SegmentedButton ApplicationBackgroundHideRadio { get; private set; }
		public CheckBox ApplicationRestoreCheckBox { get; private set; }
		public Label ApplicationNoEntryLabel { get; private set; }
		public Button ApplicationCreateEntryButton { get; private set; }
		public Label ApplicationCreateHintLabel { get; private set; }

		// The row's entry or windows without one moved to another name (MainForm.RetitleCharacterOther): the next push fills the
		// window from that name's row
		internal void Retitle(string title)
		{
			this._characterTitle = title;
		}

		// The card at the top of an application row's window, made with the window
		private void AddApplicationCard(CharacterRow row)
		{
			if ((row == null) || (row.Kind != KnownCharacterKind.OtherProgram))
			{
				return;
			}

			// The card lies in a column of its own beside the other settings, not above them (finding F4): above them the window was 764 to
			// 910 px high, more than the smallest work area (a 1280 x 720 screen less a 48 px taskbar: 672 px at 100 %), and its buttons lay
			// off the screen. Side by side the window is as high as a character's window, which fits; the right margin is the gap between the
			// columns
			this._applicationCard = new CardControl
			{
				Name = "CharacterApplicationCard",
				Margin = new Padding(0, 0, this.U(12), this.U(8))
			};
			this._content.WrapContents = true;
			this._applicationContent = new FlowLayoutPanel
			{
				Name = "CharacterApplicationContent",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};

			this.ApplicationProgramLabel = new Label { Name = "CharacterApplicationProgramLabel", AutoSize = true, Margin = new Padding(0, 0, 0, this.U(8)) };
			this._applicationContent.Controls.Add(this.ApplicationProgramLabel);
			this._applicationContent.Controls.Add(this.BuildApplicationEntryTable());
			this._applicationContent.Controls.Add(this.BuildApplicationNoEntryPanel());
			this._applicationContent.Controls.Add(this.BuildApplicationProgramPanel());
			this._applicationCard.Controls.Add(this._applicationContent);
			this._content.Controls.Add(this._applicationCard);
			this._content.SetFlowBreak(this._applicationCard, true);
		}

		// An entry's settings: the three texts beside their labels, then the switches and the background choice under them
		private Control BuildApplicationEntryTable()
		{
			TableLayoutPanel table = new TableLayoutPanel
			{
				Name = "CharacterApplicationEntryTable",
				ColumnCount = 2,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

			this._applicationNameLabel = this.NewApplicationLabel("CharacterApplicationNameLabel");
			this.ApplicationNameBox = this.NewApplicationBox("CharacterApplicationNameBox", 256);
			this._applicationMatchLabel = this.NewApplicationLabel("CharacterApplicationMatchLabel");
			this.ApplicationMatchBox = this.NewApplicationBox("CharacterApplicationMatchBox", 32767);
			this._applicationAppWindowLabel = this.NewApplicationLabel("CharacterApplicationAppWindowLabel");
			this.ApplicationAppWindowBox = this.NewApplicationBox("CharacterApplicationAppWindowBox", 32767);
			CharacterOtherForm.AddTableRow(table, this._applicationNameLabel, this.ApplicationNameBox);
			CharacterOtherForm.AddTableRow(table, this._applicationMatchLabel, this.ApplicationMatchBox);
			CharacterOtherForm.AddTableRow(table, this._applicationAppWindowLabel, this.ApplicationAppWindowBox);

			this.ApplicationKeepCheckBox = this.NewCheckBox("CharacterApplicationKeepCheckBox");
			this.ApplicationKeepCheckBox.CheckedChanged += (sender, e) => this.ReportApplicationEntry();
			CharacterOtherForm.AddTableRow(table, this.ApplicationKeepCheckBox, null);

			this.ApplicationBackgroundLabel = new Label { Name = "CharacterApplicationBackgroundLabel", AutoSize = true, Margin = new Padding(0, this.U(2), 0, this.U(4)) };
			CharacterOtherForm.AddTableRow(table, this.ApplicationBackgroundLabel, null);
			FlowLayoutPanel background = this.NewRow("CharacterApplicationBackgroundPanel");
			this.ApplicationBackgroundPlaceholderRadio = this.NewBackgroundRadio("CharacterApplicationBackgroundPlaceholderRadio", SegmentPosition.First);
			this.ApplicationBackgroundShowRadio = this.NewBackgroundRadio("CharacterApplicationBackgroundShowRadio", SegmentPosition.Middle);
			this.ApplicationBackgroundHideRadio = this.NewBackgroundRadio("CharacterApplicationBackgroundHideRadio", SegmentPosition.Last);
			this.ApplicationBackgroundPlaceholderRadio.Checked = true;
			background.Controls.AddRange(new Control[] { this.ApplicationBackgroundPlaceholderRadio, this.ApplicationBackgroundShowRadio, this.ApplicationBackgroundHideRadio });
			CharacterOtherForm.AddTableRow(table, background, null);

			this.ApplicationRestoreCheckBox = this.NewCheckBox("CharacterApplicationRestoreCheckBox");
			this.ApplicationRestoreCheckBox.Margin = new Padding(0, this.U(2), this.U(10), 0);
			this.ApplicationRestoreCheckBox.CheckedChanged += (sender, e) => this.ReportApplicationEntry();
			CharacterOtherForm.AddTableRow(table, this.ApplicationRestoreCheckBox, null);
			CharacterOtherForm.AddTableRow(table, this.BuildApplicationRemoveEntryButton(), null);

			this._applicationEntryTable = table;
			return table;
		}

		// Windows without an entry: what they go by, and the action that gives one of them an entry
		private Control BuildApplicationNoEntryPanel()
		{
			this._applicationNoEntryPanel = new FlowLayoutPanel
			{
				Name = "CharacterApplicationNoEntryPanel",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty,
				Visible = false
			};
			this.ApplicationNoEntryLabel = new Label
			{
				Name = "CharacterApplicationNoEntryLabel",
				AutoSize = true,
				MaximumSize = new Size(this.U(360), 0),
				Margin = new Padding(0, 0, 0, this.U(8))
			};
			this.ApplicationCreateEntryButton = new Button
			{
				Name = "CharacterApplicationCreateEntryButton",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(70), this.U(26)),
				MaximumSize = new Size(0, this.U(26)),
				Margin = Padding.Empty
			};
			// After the click's own turn, as the page's buttons that open a dialog (RunAfterClick): the presenter asks for the entry
			this.ApplicationCreateEntryButton.Click += (sender, e) =>
				this.Edit(row => this._owner.RunAfterClick(() => this._owner.ApplicationEntryCreateRequested?.Invoke(row.Title)));
			// The V6 look colours a button's text by whether it is enabled when the window is styled (MainForm.StyleV6Control); this
			// one is switched as the rows are pushed, so its text follows: the palette's disabled text while greyed, as the saved places' resets are
			this.ApplicationCreateEntryButton.EnabledChanged += (sender, e) =>
				this.ApplicationCreateEntryButton.ForeColor = this.ApplicationCreateEntryButton.Enabled ? Ui.CurrentPalette.BodyText : Ui.CurrentPalette.DisabledText;
			// Why the action is greyed (a disabled button shows no tooltip): a window by its title, closed
			this.ApplicationCreateHintLabel = new Label
			{
				Name = "CharacterApplicationCreateHintLabel",
				AutoSize = true,
				MaximumSize = new Size(this.U(360), 0),
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(0, this.U(4), 0, 0),
				Visible = false
			};
			this._applicationNoEntryPanel.Controls.Add(this.ApplicationNoEntryLabel);
			this._applicationNoEntryPanel.Controls.Add(this.ApplicationCreateEntryButton);
			this._applicationNoEntryPanel.Controls.Add(this.ApplicationCreateHintLabel);
			return this._applicationNoEntryPanel;
		}

		private Label NewApplicationLabel(string name)
		{
			return new Label { Name = name, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, this.U(3), this.U(10), this.U(6)) };
		}

		// A text box reports when its text is taken: when it is left, or on Enter
		private TextBox NewApplicationBox(string name, int maxLength)
		{
			TextBox box = new TextBox { Name = name, Width = this.U(240), MaxLength = maxLength, Margin = new Padding(0, 0, 0, this.U(6)) };
			box.Leave += (sender, e) => this.ReportApplicationEntry();
			box.KeyDown += (sender, e) =>
			{
				if (e.KeyCode == Keys.Enter)
				{
					e.SuppressKeyPress = true;
					this.ReportApplicationEntry();
				}
			};
			return box;
		}

		private SegmentedButton NewBackgroundRadio(string name, SegmentPosition position)
		{
			SegmentedButton radio = new SegmentedButton { Name = name, Position = position, Margin = new Padding(0) };
			radio.CheckedChanged += (sender, e) =>
			{
				if (radio.Checked)
				{
					this.ReportApplicationEntry();
				}
			};
			return radio;
		}

		// A row of the table: a label and its value, or one control over both columns
		private static void AddTableRow(TableLayoutPanel table, Control first, Control second)
		{
			int row = table.RowCount++;
			table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			table.Controls.Add(first, 0, row);
			if (second != null)
			{
				table.Controls.Add(second, 1, row);
			}
			else
			{
				table.SetColumnSpan(first, 2);
			}
		}

		// The texts of the card (ApplyTexts), each tooltip ending in "Default: ..."; the label of a text box shares its tooltip
		private void ApplyApplicationTexts()
		{
			if (this._applicationCard == null)
			{
				return;
			}

			this._applicationCard.Text = this.T("ApplicationCard", "Another program's window");
			this.SetApplicationBoxTexts(this._applicationNameLabel, this.ApplicationNameBox, "AddApplicationEntryName", "Entry name:", "ApplicationNameBox.ToolTip",
				"The window's name in EVE-O: its hotkey, hidden preview, cycle groups, preview place, colors, name and label are saved under it, and go with it when it is renamed. Default: the name it was made with");
			this.SetApplicationBoxTexts(this._applicationMatchLabel, this.ApplicationMatchBox, "AddApplicationMatch", "Title contains:", "ApplicationMatchBox.ToolTip",
				"Text the window's title contains, in any case; a * stands for any text in between. * alone matches every window. Default: empty (no window)");
			this.SetApplicationBoxTexts(this._applicationAppWindowLabel, this.ApplicationAppWindowBox, "ApplicationAppWindowLabel", "App window:", "ApplicationAppWindowBox.ToolTip",
				"The app ID of an installed web app's window: matched instead of the title. Default: empty (the title is matched)");

			this.ApplicationKeepCheckBox.Text = this.T("ApplicationKeepCheckBox", "Keep until closed");
			this._toolTip.SetToolTip(this.ApplicationKeepCheckBox, this.T("ApplicationKeepCheckBox.ToolTip",
				"The window keeps this entry whatever its title becomes, until it closes. Off: it lets go when the title stops matching. Default: On"));
			this.ApplicationBackgroundLabel.Text = this.T("ApplicationBackgroundLabel", "While another tab is in front:");
			string backgroundTip = this.T("ApplicationBackgroundLabel.ToolTip",
				"What the preview shows while the window's title doesn't match (another tab in front). A preview hidden on the Characters page stays hidden. Default: Placeholder");
			this.ApplicationBackgroundPlaceholderRadio.Text = this.T("ApplicationBackgroundPlaceholder", "Placeholder");
			this.ApplicationBackgroundShowRadio.Text = this.T("ApplicationBackgroundShow", "Show it");
			this.ApplicationBackgroundHideRadio.Text = this.T("ApplicationBackgroundHide", "Hide the preview");
			foreach (Control control in new Control[] { this.ApplicationBackgroundLabel, this.ApplicationBackgroundPlaceholderRadio, this.ApplicationBackgroundShowRadio, this.ApplicationBackgroundHideRadio })
			{
				this._toolTip.SetToolTip(control, backgroundTip);
				(control as SegmentedButton)?.AdjustSize();
			}

			this.ApplicationRestoreCheckBox.Text = this.T("ApplicationRestoreCheckBox", "Restore this window's position");
			this._toolTip.SetToolTip(this.ApplicationRestoreCheckBox, this.T("ApplicationRestoreCheckBox.ToolTip",
				"With Track client locations on: the window's position is saved under the entry and restored when the window appears. Default: Off"));

			this.ApplicationCreateEntryButton.Text = this.T("ApplicationCreateEntryButton", "Create a permanent entry for this window");
			this._toolTip.SetToolTip(this.ApplicationCreateEntryButton, this.T("ApplicationCreateEntryButton.ToolTip",
				"Gives this window an entry: a name of its own that stays whatever its title shows, for its hotkey, cycle groups and preview. Default: no entry"));
			this.ApplicationCreateHintLabel.Text = this.T("ApplicationCreateEntryHint", "Open this window first: its program is known only while it is open.");
			this.ApplyApplicationProgramTexts();
			this.UpdateApplicationTexts(this._row?.Details.Application);
		}

		private void SetApplicationBoxTexts(Label label, TextBox box, string labelKey, string labelText, string tipKey, string tipText)
		{
			label.Text = this.T(labelKey, labelText);
			box.AccessibleName = label.Text.TrimEnd(':', ' ', '：');
			string tip = this.T(tipKey, tipText);
			this._toolTip.SetToolTip(label, tip);
			this._toolTip.SetToolTip(box, tip);
		}

		// The texts that name the row's program
		private void UpdateApplicationTexts(ApplicationDetails application)
		{
			string program = application?.Program;
			this.ApplicationProgramLabel.Visible = program != null;
			this.ApplicationProgramLabel.Text = LocalizationExtensions.Format(this.T("ApplicationProgramLabel", "Program: {0}"), "Program: {0}", program ?? string.Empty);
			this.ApplicationNoEntryLabel.Text = ((application != null) && application.IsProgramWindows)
				? LocalizationExtensions.Format(this.T("ApplicationNoEntryProgramLabel", "The windows of {0} without an entry share this row and its settings."),
					"The windows of {0} without an entry share this row and its settings.", program ?? string.Empty)
				: this.T("ApplicationNoEntryLabel", "This window has no entry: its settings are saved under its title.");
			this.UpdateApplicationProgramTexts(program);
		}

		// Fills the card from the row (Fill, while nothing is reported). A row that is gone leaves it as it was, greyed with the rest
		private void FillApplication(CharacterRow row)
		{
			if ((this._applicationCard == null) || (row == null))
			{
				return;
			}

			ApplicationDetails application = row.Details.Application;
			OtherProgramEntry entry = application?.Entry;
			this.UpdateApplicationTexts(application);
			this._applicationEntryTable.Visible = entry != null;
			this._applicationNoEntryPanel.Visible = entry == null;
			if (entry != null)
			{
				this.FillApplicationText(this.ApplicationNameBox, entry.Name ?? string.Empty, ref this._filledName);
				this.FillApplicationText(this.ApplicationMatchBox, entry.TitleContains ?? string.Empty, ref this._filledMatch);
				this.FillApplicationText(this.ApplicationAppWindowBox, entry.AppWindow ?? string.Empty, ref this._filledAppWindow);
				CharacterOtherForm.SetChecked(this.ApplicationKeepCheckBox, entry.KeepUntilClosed);
				CharacterOtherForm.SetChecked(this.ApplicationRestoreCheckBox, entry.RestorePosition);
				CharacterOtherForm.SetChecked((entry.Background == EntryBackground.Show) ? this.ApplicationBackgroundShowRadio
					: (entry.Background == EntryBackground.Hide) ? this.ApplicationBackgroundHideRadio : this.ApplicationBackgroundPlaceholderRadio, true);
			}
			else
			{
				// The program is known by the row's name ("every window"), or found from the window while it is open
				bool canCreate = (application?.Program != null) || row.IsOpen;
				this.ApplicationCreateEntryButton.Enabled = canCreate;
				this.ApplicationCreateHintLabel.Visible = !canCreate;
			}

			this.FillApplicationProgram(application);
		}

		// A box is set unless a text is being typed there (it has the focus and differs from what was last filled or reported)
		private void FillApplicationText(TextBox box, string value, ref string filled)
		{
			if (this.IsBoxActive(box) && !string.Equals(box.Text, filled, StringComparison.Ordinal))
			{
				return;
			}

			if (!string.Equals(box.Text, value, StringComparison.Ordinal))
			{
				box.Text = value;
			}

			filled = value;
		}

		private static void SetChecked(CheckBox box, bool value)
		{
			if (box.Checked != value)
			{
				box.Checked = value;
			}
		}

		private static void SetChecked(RadioButton radio, bool value)
		{
			if (radio.Checked != value)
			{
				radio.Checked = value;
			}
		}

		// The profile changed under an edit (CancelEdit): texts typed but not yet taken go back to the entry's
		private void ResetApplicationTexts(ApplicationDetails application)
		{
			OtherProgramEntry entry = application?.Entry;
			if ((this._applicationCard == null) || (entry == null))
			{
				return;
			}

			this._filledName = this.ApplicationNameBox.Text = entry.Name ?? string.Empty;
			this._filledMatch = this.ApplicationMatchBox.Text = entry.TitleContains ?? string.Empty;
			this._filledAppWindow = this.ApplicationAppWindowBox.Text = entry.AppWindow ?? string.Empty;
		}

		// Run when the window closes: a text still being typed is taken, as a typed size number is
		private void TakeTypedApplicationTexts()
		{
			if ((this._applicationCard != null) && !this.IsDisposed)
			{
				this.ReportApplicationEntry();
			}
		}

		// The entry as the controls show it, reported whole when it differs from the row's (as the former Other programs page reported an
		// entry's row: the name and the texts trimmed, an empty app window none)
		private void ReportApplicationEntry()
		{
			this.Edit(row =>
			{
				OtherProgramEntry shown = row.Details.Application?.Entry;
				if (shown == null)
				{
					return;
				}

				this._filledName = this.ApplicationNameBox.Text;
				this._filledMatch = this.ApplicationMatchBox.Text;
				this._filledAppWindow = this.ApplicationAppWindowBox.Text;
				OtherProgramEntry edited = shown.Clone();
				edited.Name = this.ApplicationNameBox.Text.Trim();
				edited.TitleContains = this.ApplicationMatchBox.Text.Trim();
				string appWindow = this.ApplicationAppWindowBox.Text.Trim();
				edited.AppWindow = (appWindow.Length > 0) ? appWindow : null;
				edited.KeepUntilClosed = this.ApplicationKeepCheckBox.Checked;
				edited.Background = this.ApplicationBackgroundShowRadio.Checked ? EntryBackground.Show
					: this.ApplicationBackgroundHideRadio.Checked ? EntryBackground.Hide : EntryBackground.Placeholder;
				edited.RestorePosition = this.ApplicationRestoreCheckBox.Checked;
				if (CharacterOtherForm.SameEntrySettings(edited, shown))
				{
					return;
				}

				// The row shows the edit until the presenter pushes the rows again (a rename it refuses comes back then)
				row.Details.Application.Entry = edited.Clone();
				this._owner.ApplicationEntryChanged?.Invoke(row.Title, edited);
			});
		}

		private static bool SameEntrySettings(OtherProgramEntry a, OtherProgramEntry b)
		{
			return string.Equals(a.Name ?? string.Empty, b.Name ?? string.Empty, StringComparison.Ordinal)
				&& string.Equals(a.TitleContains ?? string.Empty, b.TitleContains ?? string.Empty, StringComparison.Ordinal)
				&& string.Equals(a.AppWindow ?? string.Empty, b.AppWindow ?? string.Empty, StringComparison.Ordinal)
				&& (a.KeepUntilClosed == b.KeepUntilClosed) && (a.Background == b.Background) && (a.RestorePosition == b.RestorePosition);
		}

		// The card as wide as the window's content (ContentWidthBeside) and as high as what it shows; again when that changes
		private void SizeApplicationCard()
		{
			if (this._applicationCard == null)
			{
				return;
			}

			this.SizeApplicationPreviewCombo();
			Rectangle inner = this._applicationCard.DisplayRectangle;
			this._applicationContent.Location = inner.Location;
			Size need = this._applicationContent.GetPreferredSize(Size.Empty);
			int pad = inner.Left;
			this._applicationCard.Size = new Size(Math.Max(need.Width + 2 * pad, this.ContentWidthBeside(this._applicationCard)), inner.Top + need.Height + pad);
		}

		// The width a card of the window takes beside the other rows: the widest other row, its margins included, and the width the
		// other card needs (not its width, which follows this one's). A card's right margin is the gap to the next column (the
		// application card's), not width the other cards must match, so only its left margin counts
		private int ContentWidthBeside(CardControl card)
		{
			int width = 0;
			foreach (Control row in this._content.Controls)
			{
				if (ReferenceEquals(row, card))
				{
					continue;
				}

				if (row is CardControl other)
				{
					Rectangle inner = other.DisplayRectangle;
					width = Math.Max(width, other.Controls[0].GetPreferredSize(Size.Empty).Width + 2 * inner.Left + other.Margin.Left);
				}
				else
				{
					width = Math.Max(width, Math.Max(row.Width, row.GetPreferredSize(Size.Empty).Width) + row.Margin.Horizontal);
				}
			}

			return width;
		}
	}
}
