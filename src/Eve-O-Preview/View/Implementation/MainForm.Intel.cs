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
	// the intel button as the settings window shows it. The Intel page's card "Intel button" (MainForm.IntelPage.cs) holds the on/off box,
	// a line that says what a press sends and where, and a button that puts the window next to it (for one left off screen). The button's
	// window (IntelButtonForm) is made the first time it is shown and kept until EVE-O closes; the presenter shows it only once EVE-O's
	// message loop runs (MainFormPresenter.Intel.cs). The clipboard is read here, once per press, and never written
	public partial class MainForm
	{
		private bool _intelButtonEnabled;
		private bool _intelButtonHidden;
		private Keys _intelClipboardHotkey;
		// The size slider's width in logical pixels, narrower than a line of the narrowest card (Ui.CardMinWidth)
		private const int IntelScaleSliderWidth = 150;
		private int _intelButtonScalePercent = ThumbnailLimits.IntelButtonScalePercentDefault;
		private IntelButtonForm _intelButtonWindow;
		// The place and size the window was last given, and the centre of the spawn slot an open page shows, or null
		private FloatingButtonShown _intelButtonShown;
		private Point? _intelSlotCentre;
		// The paste hotkey's row: its label and its box, fitted to the card's line (FitIntelKeyRow)
		private FlowLayoutPanel _intelKeyRow;
		// The size row: its label and its slider, fitted to the card's line (FitIntelScaleRow)
		private FlowLayoutPanel _intelScaleRow;

		public GroupBox IntelGroupBox { get; private set; }
		public CheckBox IntelButtonCheckBox { get; private set; }
		public CheckBox IntelButtonHideCheckBox { get; private set; }
		public Label IntelClipboardHotkeyLabel { get; private set; }
		public HotkeyInputControl IntelClipboardHotkeyControl { get; private set; }
		public Label IntelButtonScaleLabel { get; private set; }
		public TrackBar IntelButtonScaleSlider { get; private set; }
		public Label IntelButtonHintLabel { get; private set; }
		public Button IntelButtonResetButton { get; private set; }

		public Action<bool> IntelButtonEnabledChanged { get; set; }
		public Action<bool> IntelButtonHiddenChanged { get; set; }
		public Action<Keys> IntelClipboardHotkeyChanged { get; set; }
		public Action<int> IntelButtonScalePercentChanged { get; set; }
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

		// The size slider, pushed without an event. A value outside 50 to 300 is held at the nearest end
		public int IntelButtonScalePercent
		{
			get => this._intelButtonScalePercent;
			set
			{
				this._intelButtonScalePercent = Math.Max(ThumbnailLimits.IntelButtonScalePercentMin, Math.Min(ThumbnailLimits.IntelButtonScalePercentMax, value));
				if ((this.IntelButtonScaleSlider == null) || (this.IntelButtonScaleSlider.Value == this._intelButtonScalePercent))
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.IntelButtonScaleSlider.Value = this._intelButtonScalePercent;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		// The slider was moved, or its reset menu put the default back: a step of 10, kept, shown and reported (the presenter saves it as the
		// size of both buttons)
		internal void IntelButtonScalePercentEdited(int value)
		{
			this.IntelButtonScalePercent = ThumbnailLimits.SnapIntelButtonScalePercent(value);
			this.IntelButtonScalePercentChanged?.Invoke(this._intelButtonScalePercent);
		}

		internal static string IntelCardText(string key, string fallback)
		{
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.{MainForm.IntelPage}.{key}", fallback);
		}

		// The card, built with the Intel page
		private GroupBox BuildIntelButtonCard()
		{
			this.IntelGroupBox = new GroupBox
			{
				Name = "IntelGroupBox",
				Text = MainForm.IntelCardText("IntelGroupBox", "Intel button"),
				Width = Ui.Px(this, 260),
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
				Height = Ui.Px(this, 26),
				MinimumSize = new Size(0, Ui.Px(this, 26)),
				MaximumSize = new Size(0, Ui.Px(this, 26)),
				Margin = new Padding(2, 2, 2, 2)
			};
			this.IntelButtonResetButton.Click += (s, e) => this.IntelButtonPositionResetRequested?.Invoke();

			flow.Controls.Add(this.IntelButtonCheckBox);
			flow.Controls.Add(this.IntelButtonHideCheckBox);
			flow.Controls.Add(this._intelKeyRow);
			flow.Controls.Add(this.IntelButtonHintLabel);
			// the size of both buttons (each has its own, this slider sets both), in the card below its other rows, a row like the key row's
			this.IntelButtonScaleLabel = MainForm.DotlanRowLabel("IntelButtonScaleLabel", "Button size (intel and Dotlan):");
			this.IntelButtonScaleSlider = this.NewSlider("IntelButtonScaleSlider", ThumbnailLimits.IntelButtonScalePercentMin, ThumbnailLimits.IntelButtonScalePercentMax,
				MainForm.IntelScaleSliderWidth);
			this.IntelButtonScaleSlider.SmallChange = ThumbnailLimits.IntelButtonScalePercentStep;
			this.IntelButtonScaleSlider.LargeChange = ThumbnailLimits.IntelButtonScalePercentStep;
			this.IntelButtonScaleSlider.Value = this._intelButtonScalePercent;
			this.IntelButtonScaleSlider.ValueChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.IntelButtonScalePercentEdited(this.IntelButtonScaleSlider.Value);
				}
			};
			this._intelScaleRow = MainForm.DotlanRow("IntelButtonScaleRow", this.IntelButtonScaleLabel, this.IntelButtonScaleSlider);

			flow.Controls.Add(this.IntelButtonResetButton);
			flow.Controls.Add(this._intelScaleRow);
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
			toolTip.SetToolTip(this.IntelButtonScaleSlider, MainForm.IntelCardText("IntelButtonScaleSlider.ToolTip",
				"The size of the intel button and the Dotlan button, both the same, in percent of their usual size (50 to 300). Default: 100"));
		}

		// The size row no wider than the card's line, its slider no wider than what the line has left under the label
		private void FitIntelScaleRow(int width)
		{
			Size max = new Size(width, 0);
			if (this._intelScaleRow.MaximumSize != max)
			{
				this._intelScaleRow.MaximumSize = max;
			}

			TrackBar slider = this.IntelButtonScaleSlider;
			int wanted = Ui.Px(this, IntelScaleSliderWidth);
			int fitted = Math.Min(wanted, Math.Max(1, width - slider.Margin.Horizontal));
			if (slider.Width != fitted)
			{
				slider.Width = fitted;
			}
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
			int wanted = Ui.Px(this, HotkeyInputControl.DialogBoxWidth);
			int fitted = Math.Min(wanted, Math.Max(1, width - key.Margin.Horizontal));
			if (key.Width != fitted)
			{
				key.Width = fitted;
			}
		}

		// Test seam: the monitors' work areas and the main one's, as both buttons' windows are placed on them, so a test places a window on
		// areas of its own and never on the desktop it runs on
		internal Func<(List<Rectangle> WorkAreas, Rectangle Primary)> ReadMonitors = () =>
		{
			List<Rectangle> workAreas = Screen.AllScreens.Select(screen => screen.WorkingArea).ToList();
			return (workAreas, Screen.PrimaryScreen?.WorkingArea ?? workAreas.FirstOrDefault());
		};

		// Drawn: made the first time, sized by its scale, placed where the profile has it (moved onto the nearest monitor when it is on none;
		// on the spawn slot while it stands there), and shown without taking the foreground. Not drawn, the feature off or the button hidden:
		// hidden, and kept for the next time
		public void SetIntelButton(bool enabled, bool hidden, Point location, int scalePercent)
		{
			if (!enabled || hidden)
			{
				this._intelButtonWindow?.Hide();
				return;
			}

			IntelButtonForm window = this.PrepareIntelButton(location, scalePercent);
			if (!window.Visible)
			{
				window.Show();
			}
		}

		// The window of SetIntelButton made, sized and placed, and not shown (PlaceFloatingButton). Internal for the tests, which show nothing
		internal IntelButtonForm PrepareIntelButton(Point location, int scalePercent)
		{
			this._intelButtonShown = new FloatingButtonShown(location, scalePercent);
			this.PlaceFloatingButton(this.IntelButtonWindowMade(), this._intelButtonShown, this._intelSlotCentre, 0);
			return this._intelButtonWindow;
		}

		// The window, made the first time it is asked for. A drag that ends saves where the window is then (DroppedFloatingButton)
		private IntelButtonForm IntelButtonWindowMade()
		{
			if (this._intelButtonWindow == null)
			{
				this._intelButtonWindow = new IntelButtonForm
				{
					// Ctrl changes nothing on the intel button: only the Dotlan button's Ctrl+click is a press of its own
					Pressed = _ => this.IntelButtonPressed?.Invoke(),
					Moved = place => this.IntelButtonMoved?.Invoke(this.DroppedFloatingButton(this._intelButtonWindow, this._intelButtonShown, place))
				};
				this.Disposed += (s, e) => this._intelButtonWindow?.Dispose();
			}

			return this._intelButtonWindow;
		}

		// next to Reset position, at a size: on the open page's spawn slot, or next to this card's reset button
		public Point? IntelButtonResetPlace(int scalePercent)
		{
			return this.FloatingButtonResetPlace(this._intelButtonWindow, scalePercent, this._intelSlotCentre, this.IntelButtonResetButton);
		}

		// the page that draws the Intel card's spawn slot tells where its centre is on the screen while it shows it, and null once it no longer
		// does; a button standing on the slot is placed again
		public void ShowIntelButtonSlot(Point? centre)
		{
			this._intelSlotCentre = centre;
			if ((this._intelButtonWindow != null) && (this._intelButtonShown != null))
			{
				this.PlaceFloatingButton(this._intelButtonWindow, this._intelButtonShown, centre, 0);
			}
		}

		public string ReadIntelClipboard()
		{
			try
			{
				return Clipboard.ContainsText() ? Clipboard.GetText() : null;
			}
			// Another program holds the clipboard open, and Windows refuses it to EVE-O (Microsoft's note on Clipboard.GetText:
			// ExternalException): read as no text, and the press opens nothing; the next press reads it again
			catch (ExternalException)
			{
				return null;
			}
		}
	}
}
