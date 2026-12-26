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
	// the intel button as the settings window keeps it. The drawn Intel page's Intel card shows it (05-intel; MainForm.IntelCanvas.cs): its
	// mode bar, its paste hotkey, and its Button size with its spawn slot beside it (the shared bar's Reset positions puts the button there,
	// 1263e). The button's window (IntelButtonForm) is made the
	// first time it is shown and kept until EVE-O closes; the presenter shows it only once EVE-O's message loop runs
	// (MainFormPresenter.Intel.cs). The clipboard is read here, once per press, and never written
	public partial class MainForm
	{
		private bool _intelButtonEnabled;
		private bool _intelButtonHidden;
		private Keys _intelClipboardHotkey;
		private int _intelButtonScalePercent = ThumbnailLimits.IntelButtonScalePercentDefault;
		private IntelButtonForm _intelButtonWindow;
		// The place and size the window was last given, and the centre of the spawn slot the page shows, or null
		private FloatingButtonShown _intelButtonShown;
		private Point? _intelSlotCentre;

		public Action<bool> IntelButtonEnabledChanged { get; set; }
		public Action<bool> IntelButtonHiddenChanged { get; set; }
		public Action<Keys> IntelClipboardHotkeyChanged { get; set; }
		public Action<int> IntelButtonScalePercentChanged { get; set; }
		public Action IntelButtonPositionResetRequested { get; set; }
		public Action IntelButtonPressed { get; set; }
		public Action<Point> IntelButtonMoved { get; set; }

		// The button's window, or null while it was never shown
		internal IntelButtonForm IntelButtonWindow => this._intelButtonWindow;

		// The feature's switch, pushed without an event: the Intel card's mode bar shows it with the hide setting (item 28)
		public bool IntelButtonEnabled
		{
			get => this._intelButtonEnabled;
			set
			{
				this._intelButtonEnabled = value;
				this.ShowIntelCard();
			}
		}

		// The mode bar left Off, or went to it: kept, shown and reported (the presenter saves it)
		internal void IntelButtonEnabledEdited(bool value)
		{
			this.IntelButtonEnabled = value;
			this.IntelButtonEnabledChanged?.Invoke(value);
		}

		// The hide setting, pushed without an event: Hotkey only on the mode bar while the feature is on
		public bool IntelButtonHidden
		{
			get => this._intelButtonHidden;
			set
			{
				this._intelButtonHidden = value;
				this.ShowIntelCard();
			}
		}

		// The mode bar went to On or to Hotkey only: kept, shown and reported (the presenter saves it)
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
				this.ShowIntelCard();
			}
		}

		// The key box took a key (or was cleared): kept, shown and reported (the presenter refuses a key another hotkey has, and pushes the
		// old one back)
		internal void IntelClipboardHotkeyEdited(Keys hotkey)
		{
			this.IntelClipboardHotkey = hotkey;
			this.IntelClipboardHotkeyChanged?.Invoke(hotkey);
		}

		// The Intel card's Button size, pushed without an event. A value outside 50 to 300 is held at the nearest end
		public int IntelButtonScalePercent
		{
			get => this._intelButtonScalePercent;
			set
			{
				this._intelButtonScalePercent = ThumbnailLimits.ClampIntelButtonScalePercent(value);
				this.ShowIntelCard();
			}
		}

		// The slider was moved: a step of 10, kept, shown and reported (the presenter saves it as the intel button's size, 05 D17)
		internal void IntelButtonScalePercentEdited(int value)
		{
			this.IntelButtonScalePercent = ThumbnailLimits.SnapIntelButtonScalePercent(value);
			this.IntelButtonScalePercentChanged?.Invoke(this._intelButtonScalePercent);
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

			window.RaiseAboveWindow();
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
					Moved = place => this.IntelButtonMoved?.Invoke(this.DroppedFloatingButton(this._intelButtonWindow, this._intelButtonShown, place)),
					MonitorDpiTaken = () => this.FloatingButtonDpiTaken(this._intelButtonWindow, this._intelButtonShown, this._intelSlotCentre, 0)
				};
				this.Disposed += (s, e) => this._intelButtonWindow?.Dispose();
			}

			return this._intelButtonWindow;
		}

		// at a size, on the spawn slot the Intel page shows (05 D13), or null while it shows none
		public Point? IntelButtonResetPlace(int scalePercent)
		{
			return this.FloatingButtonResetPlace(scalePercent, this._intelSlotCentre);
		}

		// the page that draws the Intel card's spawn slot tells where its centre is on the screen while it shows it, and null once it no longer
		// does; a button standing on the slot is placed again
		public void ShowIntelButtonSlot(Point? centre)
		{
			this._intelSlotCentre = centre;
			if ((this._intelButtonWindow != null) && (this._intelButtonShown != null))
			{
				this.PlaceFloatingButton(this._intelButtonWindow, this._intelButtonShown, centre, 0);
				this._intelButtonWindow.RaiseAboveWindow();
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
