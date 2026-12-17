using System;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Implementation.Intel;

namespace EveOPreview.View
{
	// The Login screens screen (on every way, after Cycle groups where the way has it), as drawn on 2026-11-24: three titled sections. Login
	// Screen Support holds one box, the two settings that let EVE-O give a login screen its character's keys and place
	// (KeepCharacterAfterLogOff and TellLoginScreensApart) as one; Intel Routing Support the intel button's box and what a paste opens;
	// Dotlan Routing Support the Dotlan button's box, its two keys and its page. The boxes start ticked the first time the screen is shown,
	// and Next takes what is shown; the keys and the page are written as they are changed. each section's hide box under its box, and the
	// intel paste key under the intel one, where drew them; the hide boxes show and write the profile's own value as they are changed,
	// unticked by default, and are never greyed out
	public sealed partial class WizardForm
	{
		private Label _loginTitleLabel;
		// The login and Dotlan boxes were ticked as the screen was first shown, or are left unticked by the first screen's game log refusal,
		// which names both features (LeaveLoginScreenUnticked)
		private bool _loginPrimed;
		private Label _intelTitleLabel;
		private Label _intelSingleLabel;
		private Label _intelLocalLabel;
		private Label _intelDscanLabel;
		private Label _dotlanTitleLabel;
		private Label _dotlanSystemKeyLabel;
		private Label _dotlanClipboardKeyLabel;
		private Label _dotlanPageLabel;
		private Label _intelPasteKeyLabel;
		// The size row under the Dotlan section: its label, and a drag of its slider that reports once, when it is let go
		private Label _buttonScaleLabel;
		private bool _buttonScaleDragging;
		// The intel box was ticked as the screen was first shown (it reads no game log, so the refusal leaves it alone)
		private bool _routingPrimed;

		// The one login box: ticked, both settings are on; unticked, both are off
		public CheckBox LoginScreensCheckBox { get; private set; }
		public CheckBox IntelRoutingCheckBox { get; private set; }
		public CheckBox IntelHideCheckBox { get; private set; }
		public HotkeyInputControl IntelPasteKeyBox { get; private set; }
		public CheckBox DotlanRoutingCheckBox { get; private set; }
		public CheckBox DotlanHideCheckBox { get; private set; }
		public HotkeyInputControl DotlanSystemKeyBox { get; private set; }
		public HotkeyInputControl DotlanClipboardKeyBox { get; private set; }
		public ComboBox DotlanPageCombo { get; private set; }
		public TrackBar ButtonScaleTrackBar { get; private set; }
		public Label ButtonScaleValueLabel { get; private set; }

		// The intel and Dotlan sections read what they show whenever the screen is shown (null: nothing to show), and write as the Intel
		// page's cards write
		public Func<WizardRoutingSource> RoutingRequested { get; set; }
		public Action<bool> IntelRoutingChosen { get; set; }
		public Action<bool> DotlanRoutingChosen { get; set; }
		public Action<DotlanPage> DotlanPageChosen { get; set; }
		public Action<DotlanAction, Keys> DotlanHotkeyChosen { get; set; }
		public Action<bool> IntelHideChosen { get; set; }
		public Action<Keys> IntelHotkeyChosen { get; set; }
		public Action<bool> DotlanHideChosen { get; set; }
		public Action<int> ButtonScaleChosen { get; set; }

		private void BuildLoginScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.LoginScreens, "LoginScreensScreen");
			this._loginTitleLabel = this.NewSectionTitle("LoginTitleLabel");
			this.LoginScreensCheckBox = this.NewCheckBox("LoginScreensCheckBox");
			this.LoginScreensCheckBox.Checked = state.KeepCharacterAfterLogOff && state.TellLoginScreensApart;
			this.LoginScreensCheckBox.CheckedChanged += (sender, e) => this.ReportLoginIfUserEdit();

			WizardForm.AddRow(screen, this._loginTitleLabel);
			WizardForm.AddRow(screen, this.LoginScreensCheckBox);
			this.BuildIntelRoutingRows(screen);
			this.BuildDotlanRoutingRows(screen);
			WizardForm.AddRow(screen, WizardForm.NewFill("LoginFill"), true);

			// Before the panel places its rows, each of the long sentences takes the height it needs at the width ApplyWidths gave it
			CheckBox[] longBoxes = { this.LoginScreensCheckBox, this.IntelRoutingCheckBox, this.DotlanRoutingCheckBox };
			screen.Layout += (sender, e) =>
			{
				foreach (CheckBox box in longBoxes)
				{
					this.WrapLongBox(box);
				}
			};
			foreach (CheckBox box in longBoxes)
			{
				box.TextChanged += (sender, e) => this.WrapLongBox(box);
			}
		}

		// A section's title, in the screen title's font. Close to its rows (3 px above, 1 px below): the size row took the page's last free
		// height, so in a language with longer words the window would have to grow
		private Label NewSectionTitle(string name)
		{
			return new Label { Name = name, AutoSize = true, Font = this._titleFont, Margin = new Padding(0, 3, 0, 1) };
		}

		// The intel button's box, its hide box and its paste key, and the three routes of a paste under them (what IntelPaste tells
		// apart)
		private void BuildIntelRoutingRows(TableLayoutPanel screen)
		{
			this._intelTitleLabel = this.NewSectionTitle("IntelTitleLabel");
			this.IntelRoutingCheckBox = this.NewCheckBox("IntelRoutingCheckBox");
			this.IntelRoutingCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.IntelRoutingChosen?.Invoke(this.IntelRoutingCheckBox.Checked);
				}
			};
			this.IntelHideCheckBox = this.NewHideBox("IntelHideCheckBox", hide => this.IntelHideChosen?.Invoke(hide));

			this._intelPasteKeyLabel = WizardForm.NewRowLabel("IntelPasteKeyLabel");
			this.IntelPasteKeyBox = this.NewKeyBox("IntelPasteKeyBox", key => this.IntelHotkeyChosen?.Invoke(key));
			FlowLayoutPanel pasteRow = WizardForm.NewKeyRow(this.NewRow("IntelPasteKeyRow"));
			pasteRow.Controls.Add(this._intelPasteKeyLabel);
			pasteRow.Controls.Add(this.IntelPasteKeyBox);

			this._intelSingleLabel = this.NewRouteLine("IntelSingleLabel", false);
			this._intelLocalLabel = this.NewRouteLine("IntelLocalLabel", false);
			this._intelDscanLabel = this.NewRouteLine("IntelDscanLabel", true);

			WizardForm.AddRow(screen, this._intelTitleLabel);
			WizardForm.AddRow(screen, this.IntelRoutingCheckBox);
			WizardForm.AddRow(screen, this.IntelHideCheckBox);
			WizardForm.AddRow(screen, pasteRow);
			WizardForm.AddRow(screen, this._intelSingleLabel);
			WizardForm.AddRow(screen, this._intelLocalLabel);
			WizardForm.AddRow(screen, this._intelDscanLabel);
		}

		// A section's hide box: written at once as it is ticked, as the card's hide box writes it. It sits close under its section's
		// box, with no gap above, so the page's three new rows still fit the window's height
		private CheckBox NewHideBox(string name, Action<bool> chosen)
		{
			CheckBox box = this.NewCheckBox(name);
			box.Margin = new Padding(box.Margin.Left, 0, box.Margin.Right, box.Margin.Bottom);
			box.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					chosen(box.Checked);
				}
			};
			return box;
		}

		// One of the three lines on what a paste opens: a hint, the three set as one block (only the last keeps the gap under it)
		private Label NewRouteLine(string name, bool last)
		{
			Label label = this.NewHint(name);
			label.Margin = new Padding(label.Margin.Left, 0, 0, last ? label.Margin.Bottom : 0);
			return label;
		}

		// The Dotlan button's box, its two keys (the actions' own keys, DotlanSystemHotkey and DotlanClipboardHotkey) and its page
		private void BuildDotlanRoutingRows(TableLayoutPanel screen)
		{
			this._dotlanTitleLabel = this.NewSectionTitle("DotlanTitleLabel");
			this.DotlanRoutingCheckBox = this.NewCheckBox("DotlanRoutingCheckBox");
			this.DotlanRoutingCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.DotlanRoutingChosen?.Invoke(this.DotlanRoutingCheckBox.Checked);
				}
			};
			this.DotlanHideCheckBox = this.NewHideBox("DotlanHideCheckBox", hide => this.DotlanHideChosen?.Invoke(hide));

			this._dotlanSystemKeyLabel = WizardForm.NewRowLabel("DotlanSystemKeyLabel");
			this.DotlanSystemKeyBox = this.NewDotlanKeyBox("DotlanSystemKeyBox", DotlanAction.FrontSystem);
			FlowLayoutPanel systemRow = WizardForm.NewKeyRow(this.NewRow("DotlanSystemKeyRow"));
			systemRow.Controls.Add(this._dotlanSystemKeyLabel);
			systemRow.Controls.Add(this.DotlanSystemKeyBox);

			this._dotlanClipboardKeyLabel = WizardForm.NewRowLabel("DotlanClipboardKeyLabel");
			this.DotlanClipboardKeyBox = this.NewDotlanKeyBox("DotlanClipboardKeyBox", DotlanAction.Clipboard);
			FlowLayoutPanel clipboardRow = WizardForm.NewKeyRow(this.NewRow("DotlanClipboardKeyRow"));
			clipboardRow.Controls.Add(this._dotlanClipboardKeyLabel);
			clipboardRow.Controls.Add(this.DotlanClipboardKeyBox);

			this._dotlanPageLabel = WizardForm.NewRowLabel("DotlanPageLabel");
			// Not the Intel page's DotlanPageCombo, the name SettingControls binds DotlanButtonPage's tooltip to: this box has no tooltip
			this.DotlanPageCombo = new ComboBox { Name = "WizardDotlanPageCombo", DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 0, 0) };
			this.DotlanPageCombo.SelectedIndexChanged += (sender, e) =>
			{
				if (!this._suppress && (this.DotlanPageCombo.SelectedItem is MainForm.DotlanPageChoice choice))
				{
					this.DotlanPageChosen?.Invoke(choice.Page);
				}
			};
			FlowLayoutPanel pageRow = WizardForm.NewKeyRow(this.NewRow("DotlanPageRow"));
			pageRow.Controls.Add(this._dotlanPageLabel);
			pageRow.Controls.Add(this.DotlanPageCombo);

			WizardForm.AddRow(screen, this._dotlanTitleLabel);
			WizardForm.AddRow(screen, this.DotlanRoutingCheckBox);
			WizardForm.AddRow(screen, this.DotlanHideCheckBox);
			WizardForm.AddRow(screen, systemRow);
			WizardForm.AddRow(screen, clipboardRow);
			WizardForm.AddRow(screen, pageRow);
			WizardForm.AddRow(screen, this.BuildButtonScaleRow());
		}

		// The size of both buttons (each has its own, this slider sets both), the Intel page's slider in the wizard's own row: written as it
		// is moved, snapped to a step of 10, and a drag reports once, when it is let go, as the opacity slider's does
		private FlowLayoutPanel BuildButtonScaleRow()
		{
			this._buttonScaleLabel = WizardForm.NewRowLabel("ButtonScaleLabel");
			this.ButtonScaleTrackBar = new TrackBar
			{
				Name = "ButtonScaleTrackBar",
				Minimum = ThumbnailLimits.IntelButtonScalePercentMin,
				Maximum = ThumbnailLimits.IntelButtonScalePercentMax,
				Value = ThumbnailLimits.IntelButtonScalePercentDefault,
				TickStyle = TickStyle.None,
				SmallChange = ThumbnailLimits.IntelButtonScalePercentStep,
				LargeChange = ThumbnailLimits.IntelButtonScalePercentStep,
				Width = this.LogicalToDeviceUnits(180),
				AutoSize = false,
				Height = this.LogicalToDeviceUnits(24),
				Margin = new Padding(0)
			};
			this.ButtonScaleValueLabel = new Label { Name = "ButtonScaleValueLabel", AutoSize = true, Margin = new Padding(8, 6, 0, 0), Text = ThumbnailLimits.IntelButtonScalePercentDefault + "%" };
			this.ButtonScaleTrackBar.MouseDown += (sender, e) => this._buttonScaleDragging = true;
			this.ButtonScaleTrackBar.MouseUp += (sender, e) =>
			{
				this._buttonScaleDragging = false;
				if (!this._suppress)
				{
					this.ButtonScaleChosen?.Invoke(this.ButtonScaleTrackBar.Value);
				}
			};
			this.ButtonScaleTrackBar.ValueChanged += (sender, e) => this.ButtonScaleMoved();
			FlowLayoutPanel row = WizardForm.NewKeyRow(this.NewRow("ButtonScaleRow"));
			// The screen's last row, with the fill under it: no gap below it, so the page keeps its height in the pseudo-locale
			row.Margin = new Padding(row.Margin.Left, row.Margin.Top, row.Margin.Right, 0);
			row.Controls.Add(this._buttonScaleLabel);
			row.Controls.Add(this.ButtonScaleTrackBar);
			row.Controls.Add(this.ButtonScaleValueLabel);
			return row;
		}

		// The slider moved: onto a step of 10 (which moves it again, once), its value shown, and written unless the screen was only showing it
		// or a drag is going on
		private void ButtonScaleMoved()
		{
			int snapped = ThumbnailLimits.SnapIntelButtonScalePercent(this.ButtonScaleTrackBar.Value);
			if (!this._suppress && (snapped != this.ButtonScaleTrackBar.Value))
			{
				this._suppress = true;
				try
				{
					this.ButtonScaleTrackBar.Value = snapped;
				}
				finally
				{
					this._suppress = false;
				}
			}

			this.ButtonScaleValueLabel.Text = this.ButtonScaleTrackBar.Value + "%";
			if (!this._suppress && !this._buttonScaleDragging)
			{
				this.ButtonScaleChosen?.Invoke(this.ButtonScaleTrackBar.Value);
			}
		}

		// A row of a key box or the page box: 2 px under it rather than a screen row's 6, so the rows stand as one block and the page, with
		// 's three rows, keeps room in the window's height
		private static FlowLayoutPanel NewKeyRow(FlowLayoutPanel row)
		{
			row.Margin = new Padding(row.Margin.Left, row.Margin.Top, row.Margin.Right, 2);
			return row;
		}

		private static Label NewRowLabel(string name)
		{
			return new Label { Name = name, AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
		}

		// A key pressed is the action's key as the Intel page's key box writes it: refused when something else has it, and the box then
		// shows what the profile kept
		private HotkeyInputControl NewDotlanKeyBox(string name, DotlanAction action)
		{
			return this.NewKeyBox(name, key => this.DotlanHotkeyChosen?.Invoke(action, key));
		}

		// A key box of the page, the Dotlan keys' and the intel paste's: the key is written, then every box shows what the profile kept
		private HotkeyInputControl NewKeyBox(string name, Action<Keys> chosen)
		{
			HotkeyInputControl box = new HotkeyInputControl { Name = name, Width = this.LogicalToDeviceUnits(190), Margin = new Padding(0, 2, 0, 0) };
			box.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					chosen(box.Hotkey);
					this.ShowRoutingKeys(this.RoutingRequested?.Invoke());
				}
			};
			return box;
		}

		// The page box's choices in the window's language, in the order of the Intel page's box (DotlanTargets.Pages), wide enough for the
		// longest; the page chosen stays chosen
		private void FillDotlanPageChoices()
		{
			DotlanPage? chosen = (this.DotlanPageCombo.SelectedItem as MainForm.DotlanPageChoice)?.Page;
			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				this.DotlanPageCombo.Items.Clear();
				foreach (DotlanPage page in DotlanTargets.Pages)
				{
					this.DotlanPageCombo.Items.Add(new MainForm.DotlanPageChoice(page, MainForm.DotlanPageText(page)));
				}

				int widest = DotlanTargets.Pages.Max(page => TextRenderer.MeasureText(MainForm.DotlanPageText(page), this.DotlanPageCombo.Font).Width);
				this.DotlanPageCombo.Width = Math.Max(this.LogicalToDeviceUnits(150), widest + SystemInformation.VerticalScrollBarWidth + this.LogicalToDeviceUnits(12));
				if (chosen.HasValue)
				{
					this.SelectDotlanPage(chosen.Value);
				}
			}
			finally
			{
				this._suppress = previous;
			}
		}

		private void SelectDotlanPage(DotlanPage page)
		{
			int index = Math.Max(0, DotlanTargets.Pages.ToList().IndexOf(page));
			if (index < this.DotlanPageCombo.Items.Count)
			{
				this.DotlanPageCombo.SelectedIndex = index;
			}
		}

		// The keys and the page as the profile has them now (null: nothing to show). Nothing is written
		private void ShowRouting(WizardRoutingSource routing)
		{
			if (routing == null)
			{
				return;
			}

			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				if (this.DotlanPageCombo.Items.Count == 0)
				{
					this.FillDotlanPageChoices();
				}

				this.SelectDotlanPage(routing.DotlanPage);
				this.IntelHideCheckBox.Checked = routing.IntelButtonHidden;
				this.DotlanHideCheckBox.Checked = routing.DotlanButtonHidden;
				this.ButtonScaleTrackBar.Value = Math.Max(ThumbnailLimits.IntelButtonScalePercentMin, Math.Min(ThumbnailLimits.IntelButtonScalePercentMax, routing.ButtonScalePercent));
			}
			finally
			{
				this._suppress = previous;
			}

			this.ShowRoutingKeys(routing);
		}

		private void ShowRoutingKeys(WizardRoutingSource routing)
		{
			if (routing == null)
			{
				return;
			}

			this.IntelPasteKeyBox.SetHotkeySilently(routing.IntelClipboardKey);
			this.DotlanSystemKeyBox.SetHotkeySilently(routing.DotlanSystemKey);
			this.DotlanClipboardKeyBox.SetHotkeySilently(routing.DotlanClipboardKey);
		}

		// Each time the screen is shown its Dotlan keys and page are the profile's now (a profile brought in on the way has its own). The
		// first time, every box is ticked, whatever was set before, as the page has them; the login and Dotlan boxes stay as set after the
		// first screen's game log refusal. The boxes are not written until Next or a click, and keep what the screen showed
		private void PrimeLoginScreen()
		{
			this.ShowRouting(this.RoutingRequested?.Invoke());
			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				if (!this._routingPrimed)
				{
					this._routingPrimed = true;
					this.IntelRoutingCheckBox.Checked = true;
				}

				if (!this._loginPrimed)
				{
					this._loginPrimed = true;
					this.LoginScreensCheckBox.Checked = true;
					this.DotlanRoutingCheckBox.Checked = true;
				}
			}
			finally
			{
				this._suppress = previous;
			}
		}

		private void ReportLoginIfUserEdit()
		{
			if (!this._suppress)
			{
				this.ReportLoginBoxes();
			}
		}

		// The one box writes both settings
		private void ReportLoginBoxes()
		{
			this.LoginChosen?.Invoke(this.LoginScreensCheckBox.Checked, this.LoginScreensCheckBox.Checked);
		}

		// Next hands over what the screen shows: the login box, and the intel and Dotlan boxes
		private void ReportLogin()
		{
			this.ReportLoginBoxes();
			this.IntelRoutingChosen?.Invoke(this.IntelRoutingCheckBox.Checked);
			this.DotlanRoutingChosen?.Invoke(this.DotlanRoutingCheckBox.Checked);
		}
	}
}
