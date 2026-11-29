using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The wizard's window geometry: the width the screens' texts wrap to, the growth of the window to the screen shown, the clamp to the
	// work area when it is shown, and the layout hook that applies the widths. They are one concern (where the window and its text sit),
	// moved out of WizardForm.cs unchanged to leave that file room for the wizard's own screens and flow
	public sealed partial class WizardForm
	{
		// the wizard opens as large as the settings window's page area (its page host), so it covers the page it sits over. Never smaller
		// than LogicalClientSize, and never larger than the work area of the screen the window is on (the frame counted). The page area and
		// the work area are in device pixels, at the window's DPI (pageDpi); the client size is set as the constructor sets it, in the
		// logical units the form's own autoscale turns into pixels when it is shown
		internal void FitToPageArea(Size pageArea, int pageDpi, Rectangle workArea)
		{
			double perDevice = 96.0 / Math.Max(1, pageDpi);
			int width = Math.Max(WizardForm.LogicalClientSize.Width, (int)Math.Ceiling(pageArea.Width * perDevice));
			int height = Math.Max(WizardForm.LogicalClientSize.Height, (int)Math.Ceiling(pageArea.Height * perDevice));
			if ((workArea.Width > 0) && (workArea.Height > 0))
			{
				width = Math.Min(width, (int)((workArea.Width - (this.Width - this.ClientSize.Width)) * perDevice));
				height = Math.Min(height, (int)((workArea.Height - (this.Height - this.ClientSize.Height)) * perDevice));
			}

			this.ClientSize = new Size(width, height);
		}

		// The labels and choices wrap to the screen's width
		private void ApplyWidths()
		{
			if ((this._host == null) || (this._wrapping.Count == 0))
			{
				return;
			}

			int width = Math.Max(this.LogicalToDeviceUnits(240), this.ClientSize.Width - this._host.Padding.Horizontal - this.LogicalToDeviceUnits(10));
			foreach (Control control in this._wrapping)
			{
				control.MaximumSize = new Size(width, 0);
			}

			foreach (Control hint in this._hints)
			{
				hint.MaximumSize = new Size(width - hint.Margin.Left, 0);
			}

			this.GrowToScreen();
		}

		// The window grows taller by what the screen shown lacks when its texts wrap to more lines than the 520 logical pixels hold (the
		// notes of a brought-in profile, a language with longer words): the rows that take the height they need would otherwise run past the
		// bottom of the window. The height the screen has is worked out from the window's own size (not from the screen, whose size is only
		// right after a layout), so the window is not grown on a stale measure; once it is shown only. It never grows past the work area, and
		// a screen that fits leaves the window as it is
		private void GrowToScreen()
		{
			// Not while the window takes back the size it had before the Overlay page (WizardForm.OverlayPage.cs): its rows are docked first
			if (this._takingBackSize || !this.IsHandleCreated || !(this._screens[(int)this.CurrentScreen] is TableLayoutPanel screen))
			{
				return;
			}

			int available = this.ClientSize.Height - this._host.Padding.Vertical;
			foreach (Control docked in this.Controls)
			{
				if ((docked.Dock == DockStyle.Top) || (docked.Dock == DockStyle.Bottom))
				{
					available -= docked.Height;
				}
			}

			screen.PerformLayout();
			int[] heights = screen.GetRowHeights();
			int needed = 0;
			for (int row = 0; (row < heights.Length) && (row < screen.RowStyles.Count); row++)
			{
				if (screen.RowStyles[row].SizeType == SizeType.AutoSize)
				{
					needed += heights[row];
				}
			}

			int missing = needed - available;
			Rectangle workArea = System.Windows.Forms.Screen.FromControl(this).WorkingArea;
			if (workArea.Height > 0)
			{
				missing = Math.Min(missing, workArea.Height - this.Height);
			}

			if (missing > 0)
			{
				this.ClientSize = new Size(this.ClientSize.Width, this.ClientSize.Height + missing);
				if ((workArea.Height > 0) && (this.Bottom > workArea.Bottom))
				{
					this.Top = Math.Max(workArea.Top, workArea.Bottom - this.Height);
				}
			}
		}

		// The window may have grown (GrowToScreen) on the monitor it sat on before it was placed; placed on the parent's monitor, which
		// can have a shorter work area, its footer could lie past the bottom. So once, when it is shown (still unseen: the first-show gate
		// reveals it after), the grown height is cut to the work area it is on, and the window is moved up if it reaches past the bottom
		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			this.ClampToWorkArea(System.Windows.Forms.Screen.FromControl(this).WorkingArea);
		}

		// Only a height the window grew is taken back (never below the logical height it starts with), and the top moves only when the
		// bottom is past the work area, so a window the player dragged is not pulled back
		internal void ClampToWorkArea(Rectangle workArea)
		{
			if (workArea.Height <= 0)
			{
				return;
			}

			int floor = this.LogicalToDeviceUnits(WizardForm.LogicalClientSize.Height);
			int over = this.Height - workArea.Height;
			if (over > 0)
			{
				int height = Math.Max(floor, this.ClientSize.Height - over);
				this.ClientSize = new Size(this.ClientSize.Width, height);
			}

			if (this.Bottom > workArea.Bottom)
			{
				this.Top = Math.Max(workArea.Top, workArea.Bottom - this.Height);
			}
		}

		// the Characters page screen holds the settings window's Characters page, whose three columns need more than the 720 logical pixels in
		// a language with longer words (the middle card's title was cut short in the pseudo-locale). The window grows wider by what the page
		// lacks, measured after the window's own layout placed the host; once it is shown only, never past the work area, and it keeps the
		// width on the screens after. true: it grew
		private bool GrowToGroupsPage()
		{
			if (!this.IsHandleCreated || !this._groupsPageLent || (this.CurrentScreen != WizardScreenId.CharactersPage))
			{
				return false;
			}

			int missing = this.GroupsPageMissingWidthRequested?.Invoke() ?? 0;
			Rectangle workArea = System.Windows.Forms.Screen.FromControl(this).WorkingArea;
			if (workArea.Width > 0)
			{
				missing = Math.Min(missing, workArea.Width - this.Width);
			}

			if (missing <= 0)
			{
				return false;
			}

			this.ClientSize = new Size(this.ClientSize.Width + missing, this.ClientSize.Height);
			if ((workArea.Width > 0) && (this.Right > workArea.Right))
			{
				this.Left = Math.Max(workArea.Left, workArea.Right - this.Width);
			}

			return true;
		}

		// A size set while the window lays out does not lay it out again (the layout asked for then is dropped), so the window that grew for
		// the groups page or the Overlay page (WizardForm.OverlayPage.cs) lays out once more at its new size: the texts' wrap widths and the
		// docked rows. The pages take some of the new room (the Characters page's outer columns, the Overlay page's wraps), so they are
		// measured again, a bounded number of times
		protected override void OnLayout(LayoutEventArgs levent)
		{
			this.ApplyWidths();
			base.OnLayout(levent);
			for (int pass = 0; (pass < 3) && (this.GrowToGroupsPage() || this.GrowToOverlayPage()); pass++)
			{
				this.ApplyWidths();
				base.OnLayout(levent);
			}
		}
	}
}
