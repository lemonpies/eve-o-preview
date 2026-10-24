using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using EveOPreview.Services.Interop;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The page list as a collapsing sidebar (plan 10.11 P13 item 4, P16 D). The list is always an icon strip next to the page
	// (Ui.NavStripWidth); the page keeps the rest of the width. A spacer docked to the left keeps the strip's place in the layout.
	// The list itself is not docked: on hover (after a short delay) and on keyboard focus it widens to Ui.NavListWidth over the
	// page, so the page's bounds never change. It narrows again when the mouse leaves, on Escape, and when a page is picked.
	//
	// No timer exists while the strip rests. With the Animation style "Original animation" (AnimateNavigation) the widening and
	// narrowing is a short slide driven by one timer that is created when the slide starts and disposed when it ends; with any
	// other style the strip just changes width. The hover delay needs no timer: the strip opens on the first mouse move after
	// NavHoverDelayMs inside it, or on the system's own hover message (the mouse rests).
	public partial class MainForm
	{
		private const int NavHoverDelayMs = 150;
		private const int NavSlideMs = 120;
		private const int NavSlideIntervalMs = 15;

		private Panel _navSpacer;
		private bool _navExpanded;
		private bool _navPointerInside;
		private bool _navSuppressHover;
		private bool _navFocusOpen;
		private bool _navKeyboardNavigation;
		private bool _navHoverRequested;
		private long _navEnterMs;
		private Timer _navSlideTimer;
		private readonly Stopwatch _navSlideClock = new Stopwatch();
		private int _navSlideFrom;
		private int _navSlideTo;

		/// <summary>True when the navigation strip slides out and back (the Animation style is "Original animation"); false: it just appears.</summary>
		public bool AnimateNavigation { get; set; }

		/// <summary>True while the strip is open (or opening): the state it is heading for.</summary>
		public bool NavExpanded => this._navExpanded;

		/// <summary>True while the slide timer exists: only during a slide.</summary>
		public bool NavSlideTimerExists => this._navSlideTimer != null;

		/// <summary>How many slide timers have been created in this window's life (0 when the Animation style is off).</summary>
		public int NavSlideTimersCreated { get; private set; }

		internal int NavCollapsedWidth => this.LogicalToDeviceUnits(Ui.NavStripWidth);

		internal int NavExpandedWidth => this.LogicalToDeviceUnits(Ui.NavListWidth);

		/// <summary>The width a page name can use in the open strip (after the pill and the icon, before the right margin).</summary>
		internal int NavTextWidth => this.NavExpandedWidth - this.NavTextLeft - this.LogicalToDeviceUnits(2);

		/// <summary>Where a page name starts in a row of the strip: the icon's left (7), its size (12) and a gap (4).</summary>
		internal int NavTextLeft => this.LogicalToDeviceUnits(7) + this.LogicalToDeviceUnits(12) + this.LogicalToDeviceUnits(4);

		// The hover is asked of the system for the strip's own window (never another program's): TME_HOVER with the hover time below,
		// so a resting mouse opens the strip after NavHoverDelayMs and no timer object is needed. A test replaces the call.
		private const uint TmeHover = 0x00000001;

		/// <summary>Asks for a WM_MOUSEHOVER on the window after the given time in ms: (window, flags, hover time). Replaced by tests.</summary>
		internal static Func<IntPtr, uint, int, bool> TrackHoverRequest { get; set; } = (window, flags, hoverMs) =>
		{
			TRACKMOUSEEVENT data = new TRACKMOUSEEVENT { cbSize = Marshal.SizeOf<TRACKMOUSEEVENT>(), dwFlags = flags, hwndTrack = window, dwHoverTime = hoverMs };
			return User32NativeMethods.TrackMouseEvent(ref data);
		};

		private NavStripListBox NavStrip => (NavStripListBox)this._navList;

		private void InitNavStrip()
		{
			this._navSpacer = new Panel
			{
				Name = "NavSpacerPanel",
				Dock = DockStyle.Left,
				Width = this.NavCollapsedWidth,
				TabStop = false
			};
			this._navSpacer.LocationChanged += (s, e) => this.LayoutNavStrip();
			this._navSpacer.SizeChanged += (s, e) => this.LayoutNavStrip();

			this._navList.MouseEnter += (s, e) => this.NavPointerEntered(Environment.TickCount64);
			this._navList.MouseMove += (s, e) => this.NavPointerMoved(Environment.TickCount64);
			this._navList.MouseMove += (s, e) => this.UpdateNavToolTip(e.Location);
			this._navList.MouseHover += (s, e) => this.NavPointerHovered();
			this._navList.MouseLeave += (s, e) => this.NavPointerLeft();
			this._navList.MouseUp += this.NavList_MouseUp;
			this._navList.Enter += (s, e) => this.NavFocusEntered();
			this._navList.Leave += (s, e) => this.NavFocusLeft();
			this._navList.KeyDown += this.NavList_KeyDown;

			// The slide timer must not outlive the window
			this.Disposed += (s, e) => this.StopNavSlide();
		}

		// Only the keyboard moving the focus (Tab, Shift+Tab, the arrow keys) opens the strip on focus: not the window's activation or
		// restore, which give the focus back to the control that had it, and not a click. The window's key processing marks the move.
		protected override bool ProcessDialogKey(Keys keyData)
		{
			Keys key = keyData & Keys.KeyCode;
			bool moves = (keyData & (Keys.Control | Keys.Alt)) == Keys.None && (key == Keys.Tab || key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down);
			if (!moves)
			{
				return base.ProcessDialogKey(keyData);
			}

			return this.RunKeyboardNavigation(() => base.ProcessDialogKey(keyData));
		}

		// Runs a focus move that the keyboard made; the strip's focus handler reads the mark meanwhile
		internal bool RunKeyboardNavigation(Func<bool> move)
		{
			bool before = this._navKeyboardNavigation;
			this._navKeyboardNavigation = true;
			try
			{
				return move();
			}
			finally
			{
				this._navKeyboardNavigation = before;
			}
		}

		// The spacer holds the strip's width in the layout; the open strip is as wide as the state says
		internal void ApplyNavMetrics()
		{
			if (this._navSpacer == null)
			{
				return;
			}

			UiPalette pal = Ui.CurrentPalette;
			this._navSpacer.BackColor = pal.NavBack;
			this._navSpacer.Width = this.NavCollapsedWidth;
			this.NavStrip.EdgeColor = pal.CardBorder;
			this.StopNavSlide();
			this.SetNavWidth(this._navExpanded ? this.NavExpandedWidth : this.NavCollapsedWidth);
		}

		private void LayoutNavStrip()
		{
			if (this._navList == null || this._navSpacer == null)
			{
				return;
			}

			this._navList.SetBounds(this._navSpacer.Left, this._navSpacer.Top, this._navList.Width, this._navSpacer.Height);
		}

		private void SetNavWidth(int width)
		{
			this.NavStrip.EdgeVisible = width > this.NavCollapsedWidth;
			this._navList.SetBounds(this._navSpacer.Left, this._navSpacer.Top, width, this._navSpacer.Height);
			this._navList.Invalidate();
		}

		private void SetNavExpanded(bool expand)
		{
			if (this._navExpanded == expand)
			{
				return;
			}

			this._navExpanded = expand;
			int target = expand ? this.NavExpandedWidth : this.NavCollapsedWidth;
			if (expand)
			{
				this._navList.BringToFront();
			}

			if (!this.AnimateNavigation || !this.IsHandleCreated)
			{
				this.StopNavSlide();
				this.SetNavWidth(target);
				return;
			}

			this.StartNavSlide(target);
		}

		private void StartNavSlide(int target)
		{
			this._navSlideFrom = this._navList.Width;
			this._navSlideTo = target;
			if (this._navSlideFrom == target)
			{
				this.StopNavSlide();
				return;
			}

			this._navSlideClock.Restart();
			if (this._navSlideTimer == null)
			{
				this._navSlideTimer = new Timer { Interval = NavSlideIntervalMs };
				this._navSlideTimer.Tick += this.NavSlideTick;
				this.NavSlideTimersCreated++;
				this._navSlideTimer.Start();
			}
		}

		private void NavSlideTick(object sender, EventArgs e)
		{
			double t = Math.Min(1.0, this._navSlideClock.ElapsedMilliseconds / (double)NavSlideMs);
			double eased = 1.0 - Math.Pow(1.0 - t, 3);
			this.SetNavWidth(this._navSlideFrom + (int)Math.Round((this._navSlideTo - this._navSlideFrom) * eased));
			if (t >= 1.0)
			{
				this.StopNavSlide();
			}
		}

		/// <summary>Ends a slide in progress at its target width (a test, or a window that must be settled).</summary>
		internal void FinishNavSlide()
		{
			if (this._navSlideTimer != null)
			{
				this.SetNavWidth(this._navSlideTo);
				this.StopNavSlide();
			}
		}

		private void StopNavSlide()
		{
			if (this._navSlideTimer == null)
			{
				return;
			}

			this._navSlideTimer.Stop();
			this._navSlideTimer.Tick -= this.NavSlideTick;
			this._navSlideTimer.Dispose();
			this._navSlideTimer = null;
			this._navSlideClock.Reset();
		}

		// The collapsed strip shows icons only: the page name under the pointer is its tooltip (the open strip shows the names)
		private string _navToolTipText;

		internal string NavToolTipFor(int index)
		{
			if (this._navExpanded || index < 0 || index >= this._navList.Items.Count)
			{
				return string.Empty;
			}

			return this._navList.Items[index].ToString();
		}

		private void UpdateNavToolTip(Point location)
		{
			int index = this._navList.IndexFromPoint(location);
			string text = this.NavToolTipFor(index);
			if (text == this._navToolTipText)
			{
				return;
			}

			this._navToolTipText = text;
			FormToolTips.For(this).SetToolTip(this._navList, text);
		}

		// The mouse (these take the time, so a test can give it)
		internal void NavPointerEntered(long nowMs)
		{
			this._navPointerInside = true;
			this._navEnterMs = nowMs;
			this._navHoverRequested = false;
		}

		internal void NavPointerMoved(long nowMs)
		{
			// After the control's own tracking of this move: ask for the hover at our time (once per visit)
			if (this._navPointerInside && !this._navHoverRequested && this._navList.IsHandleCreated)
			{
				this._navHoverRequested = true;
				TrackHoverRequest(this._navList.Handle, TmeHover, NavHoverDelayMs);
			}

			if (this._navPointerInside && !this._navExpanded && !this._navSuppressHover && nowMs - this._navEnterMs >= NavHoverDelayMs)
			{
				this.SetNavExpanded(true);
			}
		}

		// The system's hover message: the mouse has rested inside the strip
		internal void NavPointerHovered()
		{
			if (this._navPointerInside && !this._navSuppressHover)
			{
				this.SetNavExpanded(true);
			}
		}

		internal void NavPointerLeft()
		{
			this._navPointerInside = false;
			this._navSuppressHover = false;
			if (!this._navFocusOpen)
			{
				this.SetNavExpanded(false);
			}
		}

		// The keyboard
		internal void NavFocusEntered()
		{
			// The mouse rules decide while it is on the strip (a click gives the list focus and just picks the page)
			if (!this._navKeyboardNavigation || this._navPointerInside)
			{
				return;
			}

			this._navFocusOpen = true;
			this.SetNavExpanded(true);
		}

		internal void NavFocusLeft()
		{
			this._navFocusOpen = false;
			if (!this._navPointerInside)
			{
				this.SetNavExpanded(false);
			}
		}

		internal void NavEscapePressed()
		{
			this.CloseNavStrip();
		}

		// A page was picked by a click or by Enter: the strip goes away, and stays away until the mouse has left and come back
		internal void NavPagePicked()
		{
			this.CloseNavStrip();
		}

		private void CloseNavStrip()
		{
			this._navFocusOpen = false;
			if (this._navPointerInside)
			{
				this._navSuppressHover = true;
			}
			this.SetNavExpanded(false);

			// The list does not keep the keyboard: the page's first control gets it, so the arrow keys do not change pages unseen
			// and a restored window does not give the focus back to the list
			this.FocusCurrentPage();
		}

		private void FocusCurrentPage()
		{
			UserControl page = this.CurrentPage;
			if (page == null)
			{
				return;
			}

			// The page's first control that takes the focus (a window not shown yet has no visible controls, so Visible counts only once it is shown)
			// A hotkey recorder is skipped: it swallows Tab and Escape and records the next key, a keyboard trap right after a page pick
			Control first = null;
			do
			{
				first = page.GetNextControl(first, true);
			}
			while (first != null && (!(first.TabStop && first.Enabled && (first.Visible || !this.Visible)) || first is HotkeyInputControl));

			if (first != null)
			{
				this.ActiveControl = first;
			}
		}

		private void NavList_MouseUp(object sender, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left && this._navList.IndexFromPoint(e.Location) >= 0)
			{
				this.NavPagePicked();
			}
		}

		private void NavList_KeyDown(object sender, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Escape && this._navExpanded)
			{
				e.Handled = true;
				e.SuppressKeyPress = true;
				this.NavEscapePressed();
			}
			else if (e.KeyCode == Keys.Enter)
			{
				e.Handled = true;
				e.SuppressKeyPress = true;
				this.NavPagePicked();
			}
		}
	}
}
