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
		private Label _switchMinimizeHintLabel;
		private Label _switchKeepOpenHintLabel;
		private Label _switchLaterHintLabel;
		private Label _previewsIntroLabel;
		private Label _sizeHintLabel;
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
		public RadioButton SwitchKeepOpenRadio { get; private set; }
		public RadioButton SwitchLaterRadio { get; private set; }
		// The Previews screen
		public RadioButton SizeSmallRadio { get; private set; }
		public RadioButton SizeMediumRadio { get; private set; }
		public RadioButton SizeLargeRadio { get; private set; }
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
		public Button OpenCharactersButton { get; private set; }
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

		// What a choice does, under it: grey, indented to the choice's text
		private Label NewHint(string name)
		{
			Label label = new Label { Name = name, AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(this.LogicalToDeviceUnits(20), 0, 0, 8) };
			this._hints.Add(label);
			return label;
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

		// The Characters screen: the import panel of step 12c as it is (its ESI box is the panel's own)
		private void BuildCharactersScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.Characters, "CharactersScreen");
			this.ImportPanel = new CharacterImportPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };
			this.ImportPanel.ShowState(state.Import);
			WizardForm.AddRow(screen, this.ImportPanel, true);
		}

		// The Switching screen: how inactive clients are handled. The keys are the next screen's
		private void BuildSwitchingScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.Switching, "SwitchingScreen");
			this._switchingIntroLabel = this.NewWrappingLabel("SwitchingIntroLabel");

			this.SwitchMinimizeRadio = this.NewRadio("SwitchMinimizeRadio", true);
			this._switchMinimizeHintLabel = this.NewHint("SwitchMinimizeHintLabel");
			this.SwitchKeepOpenRadio = this.NewRadio("SwitchKeepOpenRadio", true);
			this._switchKeepOpenHintLabel = this.NewHint("SwitchKeepOpenHintLabel");
			this.SwitchLaterRadio = this.NewRadio("SwitchLaterRadio", true);
			this._switchLaterHintLabel = this.NewHint("SwitchLaterHintLabel");
			// Nothing is chosen for the player: Decide later is the one that is ticked, and writes nothing (after a profile was brought in,
			// the screen shows the settings it came with)
			this.ShowSwitchingChoice(state.Switching);
			this.SwitchMinimizeRadio.CheckedChanged += (sender, e) => this.SwitchingPicked(this.SwitchMinimizeRadio, WizardSwitchingChoice.MinimizeAndPrepare);
			this.SwitchKeepOpenRadio.CheckedChanged += (sender, e) => this.SwitchingPicked(this.SwitchKeepOpenRadio, WizardSwitchingChoice.KeepOpen);
			this.SwitchLaterRadio.CheckedChanged += (sender, e) => this.SwitchingPicked(this.SwitchLaterRadio, WizardSwitchingChoice.DecideLater);

			WizardForm.AddRow(screen, this._switchingIntroLabel);
			WizardForm.AddRow(screen, this.NewImportedNote("SwitchingImportedNote"));
			WizardForm.AddRow(screen, this.SwitchMinimizeRadio);
			WizardForm.AddRow(screen, this._switchMinimizeHintLabel);
			WizardForm.AddRow(screen, this.SwitchKeepOpenRadio);
			WizardForm.AddRow(screen, this._switchKeepOpenHintLabel);
			WizardForm.AddRow(screen, this.SwitchLaterRadio);
			WizardForm.AddRow(screen, this._switchLaterHintLabel);
			WizardForm.AddRow(screen, WizardForm.NewFill("SwitchingFill"), true);
		}

		// Ticks the choice without reporting it (the screen shows settings; it writes only when the player picks)
		private void ShowSwitchingChoice(WizardSwitchingChoice choice)
		{
			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				this.SwitchMinimizeRadio.Checked = choice == WizardSwitchingChoice.MinimizeAndPrepare;
				this.SwitchKeepOpenRadio.Checked = choice == WizardSwitchingChoice.KeepOpen;
				this.SwitchLaterRadio.Checked = choice == WizardSwitchingChoice.DecideLater;
			}
			finally
			{
				this._suppress = previous;
			}
		}

		private void SwitchingPicked(RadioButton radio, WizardSwitchingChoice choice)
		{
			if (radio.Checked && !this._suppress)
			{
				this.SwitchingChosen?.Invoke(choice);
			}
		}

		// The Previews screen: the size, the opacity, on top, snap to a grid, hiding the preview of the client in front, and the
		// border that marks it
		private void BuildPreviewsScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.Previews, "PreviewsScreen");
			this._previewsIntroLabel = this.NewWrappingLabel("PreviewsIntroLabel");
			this._previewsIntroLabel.Margin = new Padding(0, 0, 0, 4);

			this.SizeSmallRadio = this.NewRadio("SizeSmallRadio", false);
			this.SizeMediumRadio = this.NewRadio("SizeMediumRadio", false);
			this.SizeLargeRadio = this.NewRadio("SizeLargeRadio", false);
			this.SizeSmallRadio.Checked = state.PreviewSize == WizardPreviewSize.Small;
			this.SizeMediumRadio.Checked = state.PreviewSize == WizardPreviewSize.Medium;
			this.SizeLargeRadio.Checked = state.PreviewSize == WizardPreviewSize.Large;
			this.SizeSmallRadio.CheckedChanged += (sender, e) => this.SizePicked(this.SizeSmallRadio, WizardPreviewSize.Small);
			this.SizeMediumRadio.CheckedChanged += (sender, e) => this.SizePicked(this.SizeMediumRadio, WizardPreviewSize.Medium);
			this.SizeLargeRadio.CheckedChanged += (sender, e) => this.SizePicked(this.SizeLargeRadio, WizardPreviewSize.Large);
			this._sizeHintLabel = this.NewHint("SizeHintLabel");
			this._sizeHintLabel.Margin = new Padding(0, 2, 0, 6);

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
			WizardForm.AddRow(screen, this.SizeSmallRadio);
			WizardForm.AddRow(screen, this.SizeMediumRadio);
			WizardForm.AddRow(screen, this.SizeLargeRadio);
			WizardForm.AddRow(screen, this._sizeHintLabel);
			WizardForm.AddRow(screen, opacityRow);
			WizardForm.AddRow(screen, this._opacityHintLabel);
			WizardForm.AddRow(screen, this.OnTopCheckBox);
			WizardForm.AddRow(screen, this._onTopHintLabel);
			WizardForm.AddRow(screen, this.SnapCheckBox);
			WizardForm.AddRow(screen, this._snapHintLabel);
			WizardForm.AddRow(screen, this.HideActiveCheckBox);
			WizardForm.AddRow(screen, this._hideActiveHintLabel);
			WizardForm.AddRow(screen, this.HighlightActiveCheckBox);
			WizardForm.AddRow(screen, this._highlightActiveHintLabel);
			WizardForm.AddRow(screen, WizardForm.NewFill("PreviewsFill"), true);
		}

		private void SizePicked(RadioButton radio, WizardPreviewSize size)
		{
			if (radio.Checked && !this._suppress)
			{
				this.PreviewSizeChosen?.Invoke(size);
			}
		}

		// The Done screen: what is set, as a list, Show advanced options, the way to the Characters page, and the choice of keeping the
		// settings next to EVE-O
		private void BuildDoneScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.Done, "DoneScreen");
			this._doneIntroLabel = this.NewWrappingLabel("DoneIntroLabel");
			this.SummaryList = new ListBox { Name = "SummaryList", Dock = DockStyle.Fill, IntegralHeight = false, Margin = new Padding(0, 0, 0, 8), HorizontalScrollbar = true };
			this.ShowAdvancedCheckBox = this.NewCheckBox("ShowAdvancedCheckBox");
			this.ShowAdvancedCheckBox.Checked = !state.ShowAdvancedOptions;
			this.ShowAdvancedCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.ShowAdvancedChosen?.Invoke(!this.ShowAdvancedCheckBox.Checked);
				}
			};
			this.OpenCharactersButton = new Button
			{
				Name = "OpenCharactersButton",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.LogicalToDeviceUnits(84), this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(0, 0, 0, 4),
				// Closes the wizard as Finish does
				DialogResult = DialogResult.OK,
				Visible = false
			};
			this.OpenCharactersButton.Click += (sender, e) =>
			{
				this.MarkFinished();
				this.OpenCharactersRequested?.Invoke();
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
			// previews). The summary list above fills the rest of the screen and gives up the height the line takes
			this.MouseNoteLabel = this.NewWrappingLabel("MouseNoteLabel");

			WizardForm.AddRow(screen, this._doneIntroLabel);
			WizardForm.AddRow(screen, this.SummaryList, true);
			WizardForm.AddRow(screen, this.KeysNoticeLabel);
			WizardForm.AddRow(screen, this.MouseNoteLabel);
			WizardForm.AddRow(screen, this.ShowAdvancedCheckBox);
			WizardForm.AddRow(screen, this.OpenCharactersButton);
			WizardForm.AddRow(screen, this.PortableCheckBox);
			WizardForm.AddRow(screen, this._portableHintLabel);
		}

		private bool _portableIsOn;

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

			string notice = this.CycleKeysNoticeRequested?.Invoke();
			this.KeysNoticeLabel.Text = notice ?? string.Empty;
			this.KeysNoticeLabel.Visible = !string.IsNullOrEmpty(notice);
		}

		// After the import panel's Bring in: the characters that came in, which the Cycle keys screen offers as one cycle group
		public void ShowImported(IReadOnlyList<string> titles)
		{
			this._importTitles = (titles != null) ? titles.ToList() : new List<string>();
			bool any = this._importTitles.Count > 0;
			this.GroupCheckBox.Visible = any;
			this._groupHintLabel.Visible = any;
			this.ImportedLabel.Visible = (this.CurrentScreen == WizardScreenId.Characters) && any;
			this.RefreshScreenTexts();
			this.ApplyWidths();
		}
	}
}
