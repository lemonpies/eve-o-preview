using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The screens of the setup wizard (settings GUI plan 3.10): what each asks, and the choices it reports. Every choice has a hint
	// under it that says what it does in plain words
	public sealed partial class WizardForm
	{
		private Label _switchingIntroLabel;
		private Label _switchingDetailLabel;
		private Label _switchMinimizeHintLabel;
		private Label _switchPrewarmHintLabel;
		private Label _switchKeepOpenHintLabel;
		private Label _previewsIntroLabel;
		private Label _opacityLabel;
		private Label _opacityHintLabel;
		private Label _onTopHintLabel;
		private Label _snapHintLabel;
		private Label _hideActiveHintLabel;
		private Label _highlightActiveHintLabel;
		private Label _doneIntroLabel;
		private Label _portableHintLabel;
		private bool _opacityDragging;

		// The Switching screen
		public RadioButton SwitchMinimizeRadio { get; private set; }
		// Under the first radio: prewarm (UnminimizeNextInCycle), clear and greyed while the second radio is picked
		public CheckBox SwitchPrewarmCheckBox { get; private set; }
		public RadioButton SwitchKeepOpenRadio { get; private set; }
		// The player ticked or unticked "Hotkeys should be disabled while I'm using other applications ..." (the profile's ContextualDisable,
		// true when ticked): the page's first choice
		public Action<bool> OutsideCheckChosen { get; set; }
		public CheckBox OutsideCheckBox { get; private set; }
		// The Previews screen (its size editor: WizardForm.PreviewSize.cs)
		public TrackBar OpacityTrackBar { get; private set; }
		public Label OpacityValueLabel { get; private set; }
		public CheckBox OnTopCheckBox { get; private set; }
		public CheckBox SnapCheckBox { get; private set; }
		public CheckBox HideActiveCheckBox { get; private set; }
		// Highlight active client (the Overlay page's setting), off by default
		public CheckBox HighlightActiveCheckBox { get; private set; }
		// The Done screen
		public ListBox SummaryList { get; private set; }
		public Label KeysNoticeLabel { get; private set; }
		// the main gestures on a preview, and where the list of every one is
		public Label MouseNoteLabel { get; private set; }
		public CheckBox ShowAdvancedCheckBox { get; private set; }
		// Keep my settings next to EVE-O (portable): ticked and unavailable once they are; not shown where the choice does not apply
		public CheckBox PortableCheckBox { get; private set; }

		// A screen of the wizard
		public Control ScreenAt(WizardScreenId id)
		{
			return this._screens[(int)id];
		}

		// A screen: one column of rows that take the height they need, on the host
		private TableLayoutPanel NewScreen(WizardScreenId id, string name)
		{
			TableLayoutPanel screen = new TableLayoutPanel
			{
				Name = name,
				Dock = DockStyle.Fill,
				ColumnCount = 1,
				Margin = new Padding(0),
				Padding = new Padding(0)
			};
			screen.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
			this._screens[(int)id] = screen;
			this._host.Controls.Add(screen);
			return screen;
		}

		private static void AddRow(TableLayoutPanel screen, Control control, bool fill = false)
		{
			screen.RowStyles.Add(fill ? new RowStyle(SizeType.Percent, 100F) : new RowStyle(SizeType.AutoSize));
			screen.RowCount = screen.RowStyles.Count;
			screen.Controls.Add(control, 0, screen.RowCount - 1);
		}

		private static Panel NewFill(string name)
		{
			return new Panel { Name = name, Margin = new Padding(0) };
		}

		private Label NewWrappingLabel(string name)
		{
			Label label = new Label { Name = name, AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
			this._wrapping.Add(label);
			return label;
		}

		// What a choice does, under it: muted, indented to the choice's text
		private Label NewHint(string name)
		{
			Label label = new Label { Name = name, AutoSize = true, Margin = new Padding(this.LogicalToDeviceUnits(20), 0, 0, 8) };
			this._hints.Add(label);
			return this.MarkMuted(label);
		}

		private Button NewButton(string name)
		{
			return new Button
			{
				Name = name,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.LogicalToDeviceUnits(84), this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(0, 4, 0, 4)
			};
		}

		private RadioButton NewRadio(string name, bool wrap)
		{
			RadioButton radio = new RadioButton { Name = name, AutoSize = true, Margin = new Padding(0, 0, 0, 2) };
			if (wrap)
			{
				this._wrapping.Add(radio);
			}

			return radio;
		}

		private CheckBox NewCheckBox(string name)
		{
			CheckBox box = new CheckBox { Name = name, AutoSize = true, Margin = new Padding(0, 4, 0, 2) };
			this._wrapping.Add(box);
			return box;
		}

		private FlowLayoutPanel NewRow(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, 0, 0, 6),
				Padding = new Padding(0)
			};
		}

		// The Characters screen: the import panel of step 12c (its ESI box is the panel's own). In the wizard it lists the characters as the
		// screen is first shown (ShowScreen); the standalone "Bring characters in" screen keeps the panel's Scan button
		private void BuildCharactersScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.Characters, "CharactersScreen");
			this.ImportPanel = new CharacterImportPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };
			this.ImportPanel.Mode = this._standalone ? CharacterImportPanelMode.ScanButton : CharacterImportPanelMode.ScanOnShow;
			this.ImportPanel.ShowState(state.Import);
			WizardForm.AddRow(screen, this.ImportPanel, true);
		}

		// The Switching screen: how inactive clients are handled, and (first on the page) whether the keys stand back while another program is
		// in front. The cycle keys are the next screen's
		private void BuildSwitchingScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.Switching, "SwitchingScreen");
			this._switchingIntroLabel = this.NewWrappingLabel("SwitchingIntroLabel");
			this._switchingDetailLabel = this.NewWrappingLabel("SwitchingDetailLabel");

			// whether the keys stand back while another program is in front; unticked by default. It is the page's first choice and has
			// no hint of its own. A control has one parent: it is added to this screen only
			this.OutsideCheckBox = this.NewCheckBox("OutsideCheckBox");
			this.OutsideCheckBox.Checked = state.OutsideCheck;
			this.OutsideCheckBox.Margin = new Padding(0, 4, 0, 10);
			// Its text is the longest of any box in the wizard, so in a language that runs longer than English it wraps; an auto-sized box
			// measures its text at the width the layout offers and was left one line high, with the second line cut off
			this.OutsideCheckBox.TextChanged += (sender, e) => this.FitWrappedBoxHeight(this.OutsideCheckBox);
			this.OutsideCheckBox.SizeChanged += (sender, e) => this.FitWrappedBoxHeight(this.OutsideCheckBox);
			this.OutsideCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.OutsideCheckChosen?.Invoke(this.OutsideCheckBox.Checked);
				}
			};

			this.SwitchMinimizeRadio = this.NewRadio("SwitchMinimizeRadio", true);
			this._switchMinimizeHintLabel = this.NewHint("SwitchMinimizeHintLabel");
			// Prewarm sits under the first radio: it means something only with minimize (the Setup page greys its box without). It is
			// indented to the radio's text, its hint to the box's
			this.SwitchPrewarmCheckBox = this.NewCheckBox("SwitchPrewarmCheckBox");
			this.SwitchPrewarmCheckBox.Margin = new Padding(this.LogicalToDeviceUnits(20), 2, 0, 2);
			this._switchPrewarmHintLabel = this.NewHint("SwitchPrewarmHintLabel");
			this._switchPrewarmHintLabel.Margin = new Padding(this.LogicalToDeviceUnits(40), 0, 0, 8);
			this.SwitchKeepOpenRadio = this.NewRadio("SwitchKeepOpenRadio", true);
			this._switchKeepOpenHintLabel = this.NewHint("SwitchKeepOpenHintLabel");
			// The screen shows the settings as they are (Keep clients open on a fresh profile), so it writes nothing until the player picks
			this.ShowSwitchingChoice(state.Switching);
			this.SwitchMinimizeRadio.CheckedChanged += (sender, e) => this.SwitchingPicked(this.SwitchMinimizeRadio);
			this.SwitchKeepOpenRadio.CheckedChanged += (sender, e) => this.SwitchingPicked(this.SwitchKeepOpenRadio);
			this.SwitchPrewarmCheckBox.CheckedChanged += (sender, e) => this.SwitchingPicked(this.SwitchPrewarmCheckBox);

			WizardForm.AddRow(screen, this._switchingIntroLabel);
			WizardForm.AddRow(screen, this._switchingDetailLabel);
			WizardForm.AddRow(screen, this.NewImportedNote("SwitchingImportedNote"));
			WizardForm.AddRow(screen, this.OutsideCheckBox);
			WizardForm.AddRow(screen, this.SwitchMinimizeRadio);
			WizardForm.AddRow(screen, this._switchMinimizeHintLabel);
			WizardForm.AddRow(screen, this.SwitchPrewarmCheckBox);
			WizardForm.AddRow(screen, this._switchPrewarmHintLabel);
			WizardForm.AddRow(screen, this.SwitchKeepOpenRadio);
			WizardForm.AddRow(screen, this._switchKeepOpenHintLabel);
			WizardForm.AddRow(screen, WizardForm.NewFill("SwitchingFill"), true);
		}

		// Gives a box whose text wraps the height of its wrapped text: the text is measured at the box's own width less the check mark and
		// its gap (a little more than the glyph takes, so the box is never shorter than the text). A box whose text fits one line is left
		// to its own height. The minimum is set only when it changes, so the layout it starts settles
		private void FitWrappedBoxHeight(CheckBox box)
		{
			if (string.IsNullOrEmpty(box.Text) || (box.Width <= 0))
			{
				return;
			}

			int room = Math.Max(1, box.Width - this.LogicalToDeviceUnits(24));
			Size text = TextRenderer.MeasureText(box.Text, box.Font, new Size(room, int.MaxValue),
				TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak);
			int height = (text.Height > (box.Font.Height * 3 / 2)) ? (text.Height + this.LogicalToDeviceUnits(4)) : 0;
			if (box.MinimumSize.Height != height)
			{
				box.MinimumSize = new Size(0, height);
			}
		}

		// Ticks the choice without reporting it (the screen shows settings; it writes only when the player picks). The box is only usable
		// under the first radio, where prewarm has an effect: with the second it is clear and greyed (not hidden; its text stays readable,
		// DisabledBoxText)
		private void ShowSwitchingChoice(WizardSwitchingChoice choice)
		{
			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				this.SwitchMinimizeRadio.Checked = choice.Minimize;
				this.SwitchKeepOpenRadio.Checked = !choice.Minimize;
				this.SwitchPrewarmCheckBox.Checked = choice.Minimize && choice.Prewarm;
				this.SwitchPrewarmCheckBox.Enabled = choice.Minimize;
			}
			finally
			{
				this._suppress = previous;
			}
		}

		// The player picked a radio or ticked the box: the choice the three controls show now is reported. Picking the second radio clears
		// the box (prewarm without minimize does nothing), and picking the first leaves it as it is, clear after the second
		private void SwitchingPicked(Control control)
		{
			if (this._suppress)
			{
				return;
			}

			if ((control is RadioButton radio) && !radio.Checked)
			{
				return;
			}

			if (control == this.SwitchKeepOpenRadio)
			{
				this.ShowSwitchingChoice(WizardSwitchingChoice.KeepOpen);
			}
			else if (control == this.SwitchMinimizeRadio)
			{
				this.ShowSwitchingChoice(new WizardSwitchingChoice(true, this.SwitchPrewarmCheckBox.Checked));
			}

			this.SwitchingChosen?.Invoke(new WizardSwitchingChoice(this.SwitchMinimizeRadio.Checked, this.SwitchMinimizeRadio.Checked && this.SwitchPrewarmCheckBox.Checked));
		}

		// The Previews screen: the size editor, the opacity, on top, snap to a grid, hiding the preview of the client in front, and the
		// border that marks it
		private void BuildPreviewsScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.Previews, "PreviewsScreen");
			this._previewsIntroLabel = this.NewWrappingLabel("PreviewsIntroLabel");
			this._previewsIntroLabel.Margin = new Padding(0, 0, 0, 4);

			this.BuildPreviewSizeEditor();

			this._opacityLabel = new Label { Name = "OpacityLabel", AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
			this.OpacityTrackBar = new TrackBar
			{
				Name = "OpacityTrackBar",
				Minimum = ThumbnailLimits.OpacityMin,
				Maximum = ThumbnailLimits.OpacityMax,
				TickFrequency = 10,
				SmallChange = 5,
				LargeChange = 10,
				Width = this.LogicalToDeviceUnits(220),
				AutoSize = false,
				Height = this.LogicalToDeviceUnits(32),
				Margin = new Padding(0)
			};
			this.OpacityTrackBar.Value = Math.Min(Math.Max(state.OpacityPercent, ThumbnailLimits.OpacityMin), ThumbnailLimits.OpacityMax);
			this.OpacityValueLabel = new Label { Name = "OpacityValueLabel", AutoSize = true, Margin = new Padding(8, 6, 0, 0) };
			this.OpacityValueLabel.Text = this.OpacityTrackBar.Value + "%";
			// A drag reports once, when the button is let go (a save for every step of it would be a save per pixel)
			this.OpacityTrackBar.MouseDown += (sender, e) => this._opacityDragging = true;
			this.OpacityTrackBar.MouseUp += (sender, e) =>
			{
				this._opacityDragging = false;
				if (!this._suppress)
				{
					this.OpacityChosen?.Invoke(this.OpacityTrackBar.Value);
				}
			};
			this.OpacityTrackBar.ValueChanged += (sender, e) =>
			{
				this.OpacityValueLabel.Text = this.OpacityTrackBar.Value + "%";
				if (!this._suppress && !this._opacityDragging)
				{
					this.OpacityChosen?.Invoke(this.OpacityTrackBar.Value);
				}
			};
			FlowLayoutPanel opacityRow = this.NewRow("OpacityRow");
			opacityRow.Controls.Add(this._opacityLabel);
			opacityRow.Controls.Add(this.OpacityTrackBar);
			opacityRow.Controls.Add(this.OpacityValueLabel);
			this._opacityHintLabel = this.NewHint("OpacityHintLabel");
			this._opacityHintLabel.Margin = new Padding(0, 0, 0, 6);

			this.OnTopCheckBox = this.NewCheckBox("OnTopCheckBox");
			this.OnTopCheckBox.Checked = state.PreviewsOnTop;
			this.OnTopCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.PreviewsOnTopChosen?.Invoke(this.OnTopCheckBox.Checked);
				}
			};
			this._onTopHintLabel = this.NewHint("OnTopHintLabel");

			this.SnapCheckBox = this.NewCheckBox("SnapCheckBox");
			this.SnapCheckBox.Checked = state.SnapToGrid;
			this.SnapCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.SnapChosen?.Invoke(this.SnapCheckBox.Checked);
				}
			};
			this._snapHintLabel = this.NewHint("SnapHintLabel");

			this.HideActiveCheckBox = this.NewCheckBox("HideActiveCheckBox");
			this.HideActiveCheckBox.Checked = state.HideActiveClientPreview;
			this.HideActiveCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.HideActiveChosen?.Invoke(this.HideActiveCheckBox.Checked);
				}
			};
			this._hideActiveHintLabel = this.NewHint("HideActiveHintLabel");

			this.HighlightActiveCheckBox = this.NewCheckBox("HighlightActiveCheckBox");
			this.HighlightActiveCheckBox.Checked = state.HighlightActiveClient;
			this.HighlightActiveCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.HighlightActiveChosen?.Invoke(this.HighlightActiveCheckBox.Checked);
				}
			};
			this._highlightActiveHintLabel = this.NewHint("HighlightActiveHintLabel");

			WizardForm.AddRow(screen, this._previewsIntroLabel);
			WizardForm.AddRow(screen, this.NewImportedNote("PreviewsImportedNote"));
			WizardForm.AddRow(screen, this.SizeEditor);
			WizardForm.AddRow(screen, opacityRow);
			WizardForm.AddRow(screen, this._opacityHintLabel);
			WizardForm.AddRow(screen, this.OnTopCheckBox);
			WizardForm.AddRow(screen, this._onTopHintLabel);
			WizardForm.AddRow(screen, this.SnapCheckBox);
			WizardForm.AddRow(screen, this._snapHintLabel);
			WizardForm.AddRow(screen, this.HighlightActiveCheckBox);
			WizardForm.AddRow(screen, this._highlightActiveHintLabel);
			WizardForm.AddRow(screen, this.HideActiveCheckBox);
			WizardForm.AddRow(screen, this._hideActiveHintLabel);
			WizardForm.AddRow(screen, WizardForm.NewFill("PreviewsFill"), true);
		}

		// The Done screen: what is set, as a list, Show advanced options, the "Where next?" list of pages, a line on window mode, and the
		// choice of keeping the settings next to EVE-O
		private void BuildDoneScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.Done, "DoneScreen");
			this._doneIntroLabel = this.NewWrappingLabel("DoneIntroLabel");
			// the list takes the height its lines need (ShowSummary), with its own scroll bar past that
			this.SummaryList = new ListBox { Name = "SummaryList", Dock = DockStyle.Top, IntegralHeight = false, Margin = new Padding(0, 0, 0, 8), HorizontalScrollbar = true };
			this.BuildWhereNext();
			this.ShowAdvancedCheckBox = this.NewCheckBox("ShowAdvancedCheckBox");
			this.ShowAdvancedCheckBox.Checked = !state.ShowAdvancedOptions;
			this.ShowAdvancedCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.ShowAdvancedChosen?.Invoke(!this.ShowAdvancedCheckBox.Checked);
				}

				// The list follows the box, whoever ticked it (the window's boxes set this one too)
				this.RefreshWhereNextTexts();
				this.ApplyWidths();
			};

			// The opt-out of the AppData default: asked for here, done when the wizard closes (so it copies the settings as they end up)
			this.PortableCheckBox = this.NewCheckBox("PortableCheckBox");
			this._portableHintLabel = this.NewHint("PortableHintLabel");
			bool portable = state.Storage == StorageLocationSource.ApplicationDirectory;
			bool offered = portable || (state.Storage == StorageLocationSource.DefaultAppData);
			this.PortableCheckBox.Visible = offered;
			this._portableHintLabel.Visible = offered;
			this.PortableCheckBox.Checked = portable;
			this.PortableCheckBox.Enabled = !portable;
			this._portableIsOn = portable;
			this.PortableCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.PortableChosen?.Invoke(this.PortableCheckBox.Checked);
				}
			};

			// which keys the cycle group got by itself, and that they can go on mouse buttons; shown only when it got them
			this.KeysNoticeLabel = this.NewWrappingLabel("KeysNoticeLabel");
			this.KeysNoticeLabel.Visible = false;

			// a click, Shift + click and a right-button drag on a preview, and that the Previews page lists every mouse action (its card Mouse on
			// previews)
			this.MouseNoteLabel = this.NewWrappingLabel("MouseNoteLabel");

			WizardForm.AddRow(screen, this._doneIntroLabel);
			WizardForm.AddRow(screen, this.SummaryList);
			WizardForm.AddRow(screen, this.KeysNoticeLabel);
			WizardForm.AddRow(screen, this.MouseNoteLabel);
			WizardForm.AddRow(screen, this.ShowAdvancedCheckBox);
			WizardForm.AddRow(screen, this._whereNextHeadingLabel);
			WizardForm.AddRow(screen, this.WhereNextList);
			WizardForm.AddRow(screen, this.StartNoteLabel);
			WizardForm.AddRow(screen, this.PortableCheckBox);
			WizardForm.AddRow(screen, this._portableHintLabel);
		}

		private bool _portableIsOn;
		private const int SummaryMinLines = 3;
		private const int SummaryMaxLines = 6;

		// The Done screen's list, as the presenter reads it back from the settings
		private void ShowSummary()
		{
			this.SummaryList.BeginUpdate();
			this.SummaryList.Items.Clear();
			IReadOnlyList<string> lines = this.SummaryRequested?.Invoke();
			if (lines != null)
			{
				foreach (string line in lines)
				{
					this.SummaryList.Items.Add(line);
				}
			}

			this.SummaryList.EndUpdate();

			// the list is as high as its lines (at least three, at most SummaryMaxLines, then it scrolls), plus its border
			int shown = Math.Min(Math.Max(this.SummaryList.Items.Count, WizardForm.SummaryMinLines), WizardForm.SummaryMaxLines);
			int height = (shown * this.SummaryList.ItemHeight) + (2 * SystemInformation.Border3DSize.Height);
			this.SummaryList.MinimumSize = new Size(0, height);
			this.SummaryList.MaximumSize = new Size(0, height);

			string notice = this.CycleKeysNoticeRequested?.Invoke();
			this.KeysNoticeLabel.Text = notice ?? string.Empty;
			this.KeysNoticeLabel.Visible = !string.IsNullOrEmpty(notice);
		}

		// After the import panel's Bring in: the characters that came in, which the Cycle groups screen puts in a group (it joins the steps
		// of the way from now on)
		public void ShowImported(IReadOnlyList<string> titles)
		{
			this.ShowImported(titles, (titles != null) ? titles.Count : 0);
		}

		// counted: how many of the titles the footer says were brought in or typed. On the by-hand screen the titles also hold the clients
		// open, which the footer does not count (the Cycle groups screen does take them)
		private void ShowImported(IReadOnlyList<string> titles, int counted)
		{
			this._importTitles = (titles != null) ? titles.ToList() : new List<string>();
			this._importedCounted = counted;
			bool any = counted > 0;
			this.ImportedLabel.Visible = (this.CurrentScreen == WizardScreenId.Characters) && any;
			this.RefreshFlow();
			this.RefreshScreenTexts();
			this.ApplyWidths();
		}
	}
}
