using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;
using EveOPreview.Services.Diagnostics;

namespace EveOPreview.View
{
	// The settings window times its own page switches and DPI changes, so a page that is slow to come up can be measured: one row per switch
	// (ActivatePage), one per DPI change and one per theme change in EVE-O-Preview-page-timing.csv, whose columns PageTimingLog documents.
	// Only in debug mode (PageTimingLog.IsOn): with it off no Stopwatch runs, no handler is hooked and nothing is written. What is timed is
	// EVE-O's own work on its own window and the moment its own Paint events and its message loop's idle follow: no screen is read.
	public partial class MainForm
	{
		private enum PageStep
		{
			Build,
			Style,
			Swap,
			Layout,
			After,
			Recreate
		}

		// The clock of one row: the start, and laps that add the time since the last lap to the part that just ended
		private sealed class PageSwitchTiming
		{
			private readonly long _start = Stopwatch.GetTimestamp();
			private long _lap;

			public PageSwitchTiming(PageTimingRow row)
			{
				this.Row = row;
				this._lap = this._start;
			}

			public PageTimingRow Row { get; }

			public double ElapsedMs()
			{
				return PageSwitchTiming.ToMs(Stopwatch.GetTimestamp() - this._start);
			}

			// A part that did not run (ran false: a page already built) leaves its column empty and its few ticks out
			public void Lap(PageStep step, bool ran = true)
			{
				long now = Stopwatch.GetTimestamp();
				double ms = PageSwitchTiming.ToMs(now - this._lap);
				this._lap = now;
				if (!ran)
				{
					return;
				}

				switch (step)
				{
					case PageStep.Build:
						this.Row.BuildMs = (this.Row.BuildMs ?? 0) + ms;
						break;
					case PageStep.Style:
						this.Row.StyleMs = (this.Row.StyleMs ?? 0) + ms;
						break;
					case PageStep.Swap:
						this.Row.SwapMs = (this.Row.SwapMs ?? 0) + ms;
						break;
					case PageStep.Layout:
						this.Row.LayoutMs = (this.Row.LayoutMs ?? 0) + ms;
						break;
					case PageStep.Recreate:
						this.Row.RecreateMs = (this.Row.RecreateMs ?? 0) + ms;
						break;
					default:
						this.Row.AfterMs = (this.Row.AfterMs ?? 0) + ms;
						break;
				}
			}

			// The time since the last lap goes to no part (a theme row's wait for the window that defers the recreation)
			public void SkipLap()
			{
				this._lap = Stopwatch.GetTimestamp();
			}

			private static double ToMs(long ticks)
			{
				return ticks * 1000.0 / Stopwatch.Frequency;
			}
		}

		// The pages ActivatePage has put in front since the window was made: a page not in it is on its first visit
		private readonly HashSet<string> _pageTimingVisited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		// The row that waits for its first paint and its idle: at most one, written when the idle comes, or when another switch or DPI change
		// starts first
		private PageSwitchTiming _pageTimingPending;
		private readonly List<Control> _pageTimingHooked = new List<Control>();
		private PaintEventHandler _pageTimingPaintHandler;
		private EventHandler _pageTimingIdleHandler;

		// The test seam: a window that is not shown paints nothing, so its row is written at once; a test that stands in for the paint sets this and
		// raises the paint and the idle itself
		internal bool PageTimingAssumeShown { get; set; }

		private PageSwitchTiming BeginPageSwitchTiming(int index)
		{
			if (!PageTimingLog.IsOn)
			{
				return null;
			}

			string key = this._pageLocaleKeys[index];
			return new PageSwitchTiming(new PageTimingRow
			{
				Time = DateTime.Now.ToString("HH:mm:ss.fff"),
				Event = "switch",
				Page = key,
				FirstVisit = !this._pageTimingVisited.Contains(key)
			});
		}

		private void EndPageSwitchTiming(PageSwitchTiming timing, UserControl page)
		{
			if (timing == null)
			{
				return;
			}

			this.FlushPageTiming();
			timing.Row.TotalMs = timing.ElapsedMs();
			this._pageTimingVisited.Add(timing.Row.Page);
			this.AwaitFirstPaint(timing, page);
		}

		// The window's own handling of a DPI change (the move to a monitor of another scale) is the base class's, which rescales the window and
		// its controls; the row says how long that took and how long until the window painted again
		protected override void OnDpiChanged(DpiChangedEventArgs e)
		{
			if (!PageTimingLog.IsOn)
			{
				base.OnDpiChanged(e);
				return;
			}

			this.FlushPageTiming();
			int front = (this._pageHost == null) ? -1 : this.HostedPageIndex();
			PageSwitchTiming timing = new PageSwitchTiming(new PageTimingRow
			{
				Time = DateTime.Now.ToString("HH:mm:ss.fff"),
				Event = "dpi",
				Page = (front >= 0) ? this._pageLocaleKeys[front] : string.Empty,
				OldDpi = e.DeviceDpiOld,
				NewDpi = e.DeviceDpiNew
			});
			base.OnDpiChanged(e);
			timing.Row.DpiHandlerMs = timing.ElapsedMs();
			this.AwaitFirstPaint(timing, (front >= 0) ? this._pages[front] : null);
		}

		// The theme row's clock: started at the theme's choice (Theme) and taken by the recreation that follows it (RecreateWindow), which an open
		// Preferences and look window, files and logs window or setup wizard makes wait until it has closed. Null unless debug mode is on; a later
		// choice before the recreation starts it again
		private PageSwitchTiming _themeTimingPending;

		private PageSwitchTiming BeginThemeTiming()
		{
			if (!PageTimingLog.IsOn)
			{
				this._themeTimingPending = null;
				return null;
			}

			this._themeTimingPending = this.NewThemeTiming();
			return this._themeTimingPending;
		}

		private PageSwitchTiming NewThemeTiming()
		{
			int front = (this._pageHost == null) ? -1 : this.HostedPageIndex();
			return new PageSwitchTiming(new PageTimingRow
			{
				Time = DateTime.Now.ToString("HH:mm:ss.fff"),
				Event = "theme",
				Page = (front >= 0) ? this._pageLocaleKeys[front] : string.Empty
			});
		}

		// The recreation starts: the choice's clock, or one of its own when no choice was timed (debug mode was turned on in between). The wait
		// since the choice goes to no part, only to the total
		private PageSwitchTiming TakeThemeTiming()
		{
			PageSwitchTiming timing = PageTimingLog.IsOn ? (this._themeTimingPending ?? this.NewThemeTiming()) : null;
			this._themeTimingPending = null;
			timing?.SkipLap();
			return timing;
		}

		// The recreation has ended: the row waits for the window's first paint and its idle after it, as a switch's does
		private void EndThemeTiming(PageSwitchTiming timing, int handles, int laterPages)
		{
			if (timing == null)
			{
				return;
			}

			timing.Lap(PageStep.Recreate);
			timing.Row.Handles = handles;
			timing.Row.LaterPages = laterPages;
			this.FlushPageTiming();
			timing.Row.TotalMs = timing.ElapsedMs();
			int front = this.HostedPageIndex();
			this.AwaitFirstPaint(timing, (front >= 0) ? this._pages[front] : null);
		}

		private bool PageTimingPaintExpected()
		{
			return this.PageTimingAssumeShown || (this.IsHandleCreated && this.Visible && (this.WindowState != FormWindowState.Minimized));
		}

		// A shown window paints the page after the switch: the row waits for the first Paint of the window, the page or one of the page's own
		// controls, and for the idle after it. A window that is not shown writes its row now, with those two empty
		private void AwaitFirstPaint(PageSwitchTiming timing, UserControl page)
		{
			if (!this.PageTimingPaintExpected())
			{
				PageTimingLog.Write(timing.Row);
				return;
			}

			this._pageTimingPending = timing;
			this._pageTimingPaintHandler = this._pageTimingPaintHandler ?? this.PageTimingPainted;
			this._pageTimingIdleHandler = this._pageTimingIdleHandler ?? this.PageTimingIdle;
			this.HookPageTimingPaint(this);
			if (page != null)
			{
				this.HookPageTimingPaint(page);
				foreach (Control child in page.Controls)
				{
					this.HookPageTimingPaint(child);
				}
			}

			Application.Idle += this._pageTimingIdleHandler;
		}

		private void HookPageTimingPaint(Control control)
		{
			control.Paint += this._pageTimingPaintHandler;
			this._pageTimingHooked.Add(control);
		}

		private void UnhookPageTimingPaint()
		{
			foreach (Control control in this._pageTimingHooked)
			{
				control.Paint -= this._pageTimingPaintHandler;
			}

			this._pageTimingHooked.Clear();
		}

		internal void PageTimingPainted(object sender, PaintEventArgs e)
		{
			PageSwitchTiming pending = this._pageTimingPending;
			if ((pending == null) || pending.Row.PaintMs.HasValue)
			{
				return;
			}

			pending.Row.PaintMs = pending.ElapsedMs();
			this.UnhookPageTimingPaint();
		}

		internal void PageTimingIdle(object sender, EventArgs e)
		{
			PageSwitchTiming pending = this._pageTimingPending;
			if (pending != null)
			{
				pending.Row.IdleMs = pending.ElapsedMs();
			}

			this.FlushPageTiming();
		}

		// Writes the row that waits, as it is (a part that did not come is empty), and lets go of the handlers
		private void FlushPageTiming()
		{
			Application.Idle -= this._pageTimingIdleHandler;
			PageSwitchTiming pending = this._pageTimingPending;
			if (pending == null)
			{
				return;
			}

			this._pageTimingPending = null;
			this.UnhookPageTimingPaint();
			PageTimingLog.Write(pending.Row);
		}
	}
}
