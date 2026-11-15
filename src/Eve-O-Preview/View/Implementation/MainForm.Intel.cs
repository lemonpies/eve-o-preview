using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Implementation.Intel;

namespace EveOPreview.View
{
	// the intel button as the settings window shows it. The Overlay page's card "Intel button" holds the on/off box, a line that says what
	// a press sends and where, and a button that puts the window back where a button never placed goes (for one left off screen). The
	// button's window (IntelButtonForm) is made the first time it is shown and kept until EVE-O closes; the presenter shows it only once
	// EVE-O's message loop runs (MainFormPresenter.Intel.cs). The clipboard is read here, once per press, and never written
	public partial class MainForm
	{
		private bool _intelButtonEnabled;
		private IntelButtonForm _intelButtonWindow;

		public GroupBox IntelGroupBox { get; private set; }
		public CheckBox IntelButtonCheckBox { get; private set; }
		public Label IntelButtonHintLabel { get; private set; }
		public Button IntelButtonResetButton { get; private set; }

		// The row of the box and the reset button; the page's layout gives it the card's width (UpdateOverlayLayout)
		internal FlowLayoutPanel IntelButtonRow { get; private set; }

		public Action<bool> IntelButtonEnabledChanged { get; set; }
		public Action IntelButtonPositionResetRequested { get; set; }
		public Action IntelButtonPressed { get; set; }
		public Action<Point> IntelButtonMoved { get; set; }

		// The button's window, or null while it was never shown
		internal IntelButtonForm IntelButtonWindow => this._intelButtonWindow;

		public bool IntelButtonEnabled
		{
			get => this._intelButtonEnabled;
			set
			{
				this._intelButtonEnabled = value;
				if ((this.IntelButtonCheckBox == null) || (this.IntelButtonCheckBox.Checked == value))
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.IntelButtonCheckBox.Checked = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		// The card's box was ticked, or its reset menu put the default back: kept, shown and reported (the presenter saves it)
		internal void IntelButtonEnabledEdited(bool value)
		{
			this.IntelButtonEnabled = value;
			this.IntelButtonEnabledChanged?.Invoke(value);
		}

		internal static string IntelCardText(string key, string fallback)
		{
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.OverlayTabPage.{key}", fallback);
		}

		internal static string IntelButtonText(string key, string fallback)
		{
			return LocalizationExtensions.GetString($"MainForm.IntelButton.{key}", fallback);
		}

		// The card, built with the Overlay page
		private GroupBox BuildIntelButtonCard()
		{
			this.IntelGroupBox = new GroupBox
			{
				Name = "IntelGroupBox",
				Text = MainForm.IntelCardText("IntelGroupBox", "Intel button"),
				Width = this.LogicalToDeviceUnits(260),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 2, 2, 2)
			};

			FlowLayoutPanel flow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			this.IntelButtonCheckBox = new CheckBox
			{
				Name = "IntelButtonCheckBox",
				Text = MainForm.IntelCardText("IntelButtonCheckBox", "Show the intel button"),
				Checked = this._intelButtonEnabled,
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.IntelButtonCheckBox.CheckedChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.IntelButtonEnabledEdited(this.IntelButtonCheckBox.Checked);
				}
			};

			this.IntelButtonHintLabel = new Label
			{
				Name = "IntelButtonHintLabel",
				Text = MainForm.IntelCardText("IntelButtonHintLabel",
					"Each click sends what you copied to ESI (for zkillboard), localthreat.xyz or dscan.info."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 2)
			};

			this.IntelButtonResetButton = new Button
			{
				Name = "IntelButtonResetButton",
				Text = MainForm.IntelCardText("IntelButtonResetButton", "Reset its position"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 2, 2, 2)
			};
			this.IntelButtonResetButton.Click += (s, e) => this.IntelButtonPositionResetRequested?.Invoke();

			// The box and the reset share a row, and the line under them is short: the Overlay page has room for one card of the
			// game log card's height and no more (Test2 at the minimum size, V6 at the default size with Advanced on). In a language
			// where they do not fit side by side the row wraps
			this.IntelButtonRow = new FlowLayoutPanel
			{
				Name = "IntelButtonRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
			this.IntelButtonRow.Controls.Add(this.IntelButtonCheckBox);
			this.IntelButtonRow.Controls.Add(this.IntelButtonResetButton);
			flow.Controls.Add(this.IntelButtonRow);
			flow.Controls.Add(this.IntelButtonHintLabel);
			this.IntelGroupBox.Controls.Add(flow);
			return this.IntelGroupBox;
		}

		private void InitIntelButtonToolTips()
		{
			this._overlayToolTip.SetToolTip(this.IntelButtonCheckBox, MainForm.IntelCardText("IntelButtonCheckBox.ToolTip",
				"A small button, always on top, that you drag where you like. Copy a character name, a local list or a d-scan in EVE, then click it: the matching site opens in your browser with what you copied. Default: Off"));
			this._overlayToolTip.SetToolTip(this.IntelButtonResetButton, MainForm.IntelCardText("IntelButtonResetButton.ToolTip",
				"Moves the button back to the top of the main monitor, for when it ends up off screen. Default: none"));
		}

		// Shown: made the first time, placed where the profile has it (moved onto the nearest monitor when it is on none), and shown without
		// taking the foreground. Not shown: hidden, and kept for the next time
		public void SetIntelButton(bool shown, Point location)
		{
			if (!shown)
			{
				this._intelButtonWindow?.Hide();
				return;
			}

			if (this._intelButtonWindow == null)
			{
				this._intelButtonWindow = new IntelButtonForm
				{
					Pressed = () => this.IntelButtonPressed?.Invoke(),
					Moved = place => this.IntelButtonMoved?.Invoke(place)
				};
				this.Disposed += (s, e) => this._intelButtonWindow?.Dispose();
			}

			this._intelButtonWindow.SetHint(MainForm.IntelButtonText("Hint", "Intel: copy a character name, a local list or a d-scan, then click. Drag to move."));
			List<Rectangle> workAreas = Screen.AllScreens.Select(screen => screen.WorkingArea).ToList();
			Rectangle primary = Screen.PrimaryScreen?.WorkingArea ?? workAreas.FirstOrDefault();
			this._intelButtonWindow.Location = IntelButtonPlacement.Place(location, this._intelButtonWindow.Size, workAreas, primary);
			this._intelButtonWindow.Invalidate();
			if (!this._intelButtonWindow.Visible)
			{
				this._intelButtonWindow.Show();
			}
		}

		public string ReadIntelClipboard()
		{
			try
			{
				return Clipboard.ContainsText() ? Clipboard.GetText() : null;
			}
			// Another program holds the clipboard open, and Windows refuses it to EVE-O (Microsoft's note on Clipboard.GetText:
			// ExternalException): read as no text, and the press says so; the next press reads it again
			catch (ExternalException)
			{
				return null;
			}
		}

		public void ShowIntelMessage(IntelOutcome outcome)
		{
			string text = MainForm.IntelMessage(outcome);
			if (text != null)
			{
				this._intelButtonWindow?.ShowMessage(text);
			}
		}

		// The one line a press that opened nothing shows, in the settings window's language; null for a press that needs none
		internal static string IntelMessage(IntelOutcome outcome)
		{
			switch (outcome.Kind)
			{
				case IntelOutcomeKind.Refused:
					return MainForm.IntelRefusalMessage(outcome.Refusal);
				case IntelOutcomeKind.UnknownName:
					return MainForm.IntelButtonText("UnknownName", "No character of that name is known.");
				case IntelOutcomeKind.Waiting:
					const string waiting = "The site asks EVE-O to wait: try again in {0} s.";
					return LocalizationExtensions.Format(MainForm.IntelButtonText("Waiting", waiting), waiting, outcome.WaitSeconds);
				case IntelOutcomeKind.SiteError:
					const string error = "The site answered with an error ({0}); nothing was opened.";
					return LocalizationExtensions.Format(MainForm.IntelButtonText("SiteError", error), error, outcome.Status);
				case IntelOutcomeKind.NoAnswer:
					return MainForm.IntelButtonText("NoAnswer", "No answer from the site; nothing was opened.");
				case IntelOutcomeKind.NoLink:
					return MainForm.IntelButtonText("NoLink", "The site's answer held no link to its own pages; nothing was opened.");
				case IntelOutcomeKind.Unavailable:
					return MainForm.IntelButtonText("Unavailable", "This build for the test suite sends nothing.");
				default:
					return null;
			}
		}

		private static string IntelRefusalMessage(IntelRefusal refusal)
		{
			switch (refusal)
			{
				case IntelRefusal.NotText:
					return MainForm.IntelButtonText("NotText", "The clipboard holds no text.");
				case IntelRefusal.TooLong:
					return MainForm.IntelButtonText("TooLong", "The copied text is too long.");
				case IntelRefusal.NotAName:
					return MainForm.IntelButtonText("NotAName", "That is no character name, so zkillboard has nothing to show.");
				case IntelRefusal.NotRecognised:
					return MainForm.IntelButtonText("NotRecognized", "That is no name, local list or d-scan.");
				default:
					return MainForm.IntelButtonText("Empty", "Nothing is copied: copy a name, a local list or a d-scan first.");
			}
		}
	}
}
