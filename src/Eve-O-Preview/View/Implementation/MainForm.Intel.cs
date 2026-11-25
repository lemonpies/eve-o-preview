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
	// the intel button as the settings window shows it. The Intel page's card "Intel button" (MainForm.IntelPage.cs) holds the on/off box, a line that says
	// what a press sends and where, and a button that puts the window back where a button never placed goes (for one left off screen). The button's window
	// (IntelButtonForm) is made the first time it is shown and kept until EVE-O closes; the presenter shows it only once EVE-O's message loop runs
	// (MainFormPresenter.Intel.cs). The clipboard is read here, once per press, and never written
	public partial class MainForm
	{
		private bool _intelButtonEnabled;
		private bool _intelButtonHidden;
		private Keys _intelClipboardHotkey;
		private IntelButtonForm _intelButtonWindow;
		// The paste hotkey's row: its label and its box, fitted to the card's line (FitIntelKeyRow)
		private FlowLayoutPanel _intelKeyRow;

		public GroupBox IntelGroupBox { get; private set; }
		public CheckBox IntelButtonCheckBox { get; private set; }
		public CheckBox IntelButtonHideCheckBox { get; private set; }
		public Label IntelClipboardHotkeyLabel { get; private set; }
		public HotkeyInputControl IntelClipboardHotkeyControl { get; private set; }
		public Label IntelButtonHintLabel { get; private set; }
		public Button IntelButtonResetButton { get; private set; }

		public Action<bool> IntelButtonEnabledChanged { get; set; }
		public Action<bool> IntelButtonHiddenChanged { get; set; }
		public Action<Keys> IntelClipboardHotkeyChanged { get; set; }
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

		// The hide box, pushed without an event
		public bool IntelButtonHidden
		{
			get => this._intelButtonHidden;
			set
			{
				this._intelButtonHidden = value;
				if ((this.IntelButtonHideCheckBox == null) || (this.IntelButtonHideCheckBox.Checked == value))
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.IntelButtonHideCheckBox.Checked = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		// The hide box was ticked, or its reset menu put the default back: kept, shown and reported (the presenter saves it)
		internal void IntelButtonHiddenEdited(bool value)
		{
			this.IntelButtonHidden = value;
			this.IntelButtonHiddenChanged?.Invoke(value);
		}

		// The paste hotkey's box, pushed without an event
		public Keys IntelClipboardHotkey
		{
			get => this._intelClipboardHotkey;
			set
			{
				this._intelClipboardHotkey = value;
				this.IntelClipboardHotkeyControl?.SetHotkeySilently(value);
			}
		}

		// The key box took a key (or was cleared), or its reset menu cleared it: kept, shown and reported (the presenter refuses a key another
		// hotkey has, and pushes the old one back)
		internal void IntelClipboardHotkeyEdited(Keys hotkey)
		{
			this.IntelClipboardHotkey = hotkey;
			this.IntelClipboardHotkeyChanged?.Invoke(hotkey);
		}

		internal static string IntelCardText(string key, string fallback)
		{
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.{MainForm.IntelPage}.{key}", fallback);
		}

		internal static string IntelButtonText(string key, string fallback)
		{
			return LocalizationExtensions.GetString($"MainForm.IntelButton.{key}", fallback);
		}

		// The card, built with the Intel page
		private GroupBox BuildIntelButtonCard()
		{
			this.IntelGroupBox = new GroupBox
			{
				Name = "IntelGroupBox",
				Text = MainForm.IntelCardText("IntelGroupBox", "Intel button"),
				Width = this.LogicalToDeviceUnits(260),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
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

			// the hide box under the on/off box, never greyed out, and the paste hotkey's row under it, a row like the Dotlan card's
			this.IntelButtonHideCheckBox = new CheckBox
			{
				Name = "IntelButtonHideCheckBox",
				Text = MainForm.IntelCardText("IntelButtonHideCheckBox", "Hide the button (its hotkey still works)"),
				Checked = this._intelButtonHidden,
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.IntelButtonHideCheckBox.CheckedChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.IntelButtonHiddenEdited(this.IntelButtonHideCheckBox.Checked);
				}
			};

			this.IntelClipboardHotkeyLabel = MainForm.DotlanRowLabel("IntelClipboardHotkeyLabel", "Paste hotkey:");
			this.IntelClipboardHotkeyControl = this.DotlanKeyBox("IntelClipboardHotkeyControl", this._intelClipboardHotkey, this.IntelClipboardHotkeyEdited);
			this._intelKeyRow = MainForm.DotlanRow("IntelClipboardHotkeyRow", this.IntelClipboardHotkeyLabel, this.IntelClipboardHotkeyControl);

			this.IntelButtonHintLabel = new Label
			{
				Name = "IntelButtonHintLabel",
				Text = MainForm.IntelCardText("IntelButtonHintLabel",
					"Each click sends the text you copied, and nothing else: a name to CCP's ESI for its zkillboard.com page, a local list to localthreat.xyz, a d-scan to dscan.info."),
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

			flow.Controls.Add(this.IntelButtonCheckBox);
			flow.Controls.Add(this.IntelButtonHideCheckBox);
			flow.Controls.Add(this._intelKeyRow);
			flow.Controls.Add(this.IntelButtonHintLabel);
			flow.Controls.Add(this.IntelButtonResetButton);
			this.IntelGroupBox.Controls.Add(flow);
			return this.IntelGroupBox;
		}

		private void InitIntelButtonToolTips(ToolTip toolTip)
		{
			toolTip.SetToolTip(this.IntelButtonCheckBox, MainForm.IntelCardText("IntelButtonCheckBox.ToolTip",
				"A small button, always on top, that you drag where you like. Copy a character name, a local list or a d-scan in EVE, then click it: the matching site opens in your browser with what you copied. Default: Off"));
			toolTip.SetToolTip(this.IntelButtonResetButton, MainForm.IntelCardText("IntelButtonResetButton.ToolTip",
				"Moves the button back to the top of the main monitor, for when it ends up off screen. Default: none"));
			toolTip.SetToolTip(this.IntelButtonHideCheckBox, MainForm.IntelCardText("IntelButtonHideCheckBox.ToolTip",
				"The button is not drawn, and the intel lookup stays on: its paste hotkey does what a click does. Turning the intel button off turns the hotkey off too. Default: Off"));
			// A key box's tooltip is its own (HotkeyInputControl): these words go after its input instruction, so the default word comes last
			this.IntelClipboardHotkeyControl.HintSuffix = MainForm.IntelCardText("IntelClipboardHotkeyControl.ToolTip",
				"A hotkey that does what a click on the intel button does: EVE-O reads the clipboard once, at the press, and sends what you copied. It works only while the intel button is on. Default: none");
		}

		// The paste hotkey's row no wider than the card's line, its box as wide as the Dotlan card's key boxes (HotkeyInputControl.DialogBoxWidth)
		private void FitIntelKeyRow(int width)
		{
			Size max = new Size(width, 0);
			if (this._intelKeyRow.MaximumSize != max)
			{
				this._intelKeyRow.MaximumSize = max;
			}

			HotkeyInputControl key = this.IntelClipboardHotkeyControl;
			int wanted = this.LogicalToDeviceUnits(HotkeyInputControl.DialogBoxWidth);
			int fitted = Math.Min(wanted, Math.Max(1, width - key.Margin.Horizontal));
			if (key.Width != fitted)
			{
				key.Width = fitted;
			}
		}

		// Drawn: made the first time, placed where the profile has it (moved onto the nearest monitor when it is on none), and shown without
		// taking the foreground. Not drawn, the feature off or the button hidden: hidden, and kept for the next time
		public void SetIntelButton(bool enabled, bool hidden, Point location)
		{
			if (!enabled || hidden)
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

		// The line under the button, only while the button is drawn: a hotkey's press while it is hidden shows nothing
		public void ShowIntelMessage(IntelOutcome outcome)
		{
			string text = MainForm.IntelMessage(outcome);
			if ((text != null) && (this._intelButtonWindow?.Visible == true))
			{
				this._intelButtonWindow.ShowMessage(text);
			}
		}

		public void GlowIntelButton(ButtonGlow glow)
		{
			this._intelButtonWindow?.Glow(glow);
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
