using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// "Keep menu open": a toggle at the bottom of the page list. On, the list is always as wide as when it is open, the spacer holds
	// that width so the page starts to the right of it, and the window is wider by the extra width (NavPinExtra) so the page keeps its
	// size; off again, the window is narrower by the same amount. It is an app-wide setting (AppSettings.KeepMenuOpen).
	//
	// The view's setter (the presenter pushes the saved setting when the window loads) only lays the window out: the window size that
	// was saved already holds the extra width. A change by the player (the toggle, or Reset to default) also resizes the window.
	public partial class MainForm
	{
		private const string NavPinKey = "MainForm.ContentTabControl.GeneralTabPage.NavKeepOpenToggle";

		private NavPinToggle _navPinToggle;
		private bool _navPinned;
		private bool _suppressNavPinEvents;

		/// <summary>Raised when the player turns "Keep menu open" on or off (the toggle, or Reset to default).</summary>
		public Action<bool> KeepMenuOpenChanged { get; set; }

		/// <summary>The "Keep menu open" setting as the window shows it.</summary>
		public bool KeepMenuOpen
		{
			get => this._navPinned;
			set => this.SetKeepMenuOpen(value, false);
		}

		/// <summary>The toggle at the bottom of the page list.</summary>
		public NavPinToggle NavPin => this._navPinToggle;

		/// <summary>How much wider the window is with the menu kept open (0 when it is not): the strip's open width less its closed width.</summary>
		internal int NavPinExtra => this._navPinned ? this.NavExpandedWidth - this.NavCollapsedWidth : 0;

		/// <summary>The width the layout holds for the strip: the closed width, or the open width with the menu kept open.</summary>
		internal int NavSpacerWidth => this._navPinned ? this.NavExpandedWidth : this.NavCollapsedWidth;

		private void InitNavPinToggle()
		{
			this._navPinToggle = new NavPinToggle
			{
				Name = "NavKeepOpenToggle",
				Text = LocalizationExtensions.GetString(NavPinKey, "Keep menu open"),
				Height = this.LogicalToDeviceUnits(Ui.NavItemHeight),
				Width = this.NavCollapsedWidth
			};
			this._navPinToggle.Paint += (s, e) => this.DrawV6NavPin(e.Graphics, this._navPinToggle);
			this._navPinToggle.CheckedChanged += (s, e) =>
			{
				if (!this._suppressNavPinEvents)
				{
					this.SetKeepMenuOpen(this._navPinToggle.Checked, true);
				}
			};

			// The pointer moving from the list onto the toggle is still on the strip: the same rules as for the list
			this._navPinToggle.MouseEnter += (s, e) => this.NavPointerEntered(Environment.TickCount64);
			this._navPinToggle.MouseMove += (s, e) => this.NavPointerMoved(Environment.TickCount64);
			this._navPinToggle.MouseLeave += (s, e) => this.NavPointerLeft();
			this._navPinToggle.Enter += (s, e) => this.NavFocusEntered();
			this._navPinToggle.Leave += (s, e) => this.NavFocusLeft();
			this.RefreshNavPinText();
		}

		// The toggle's text and tooltip, in the window's language
		private void RefreshNavPinText()
		{
			if (this._navPinToggle == null)
			{
				return;
			}

			this._navPinToggle.Text = LocalizationExtensions.GetString(NavPinKey, "Keep menu open");
			this._navPinToggle.AccessibleName = this._navPinToggle.Text;
			FormToolTips.For(this).SetToolTip(this._navPinToggle, LocalizationExtensions.GetString(
				NavPinKey + ".ToolTip", "Keep the page list open all the time instead of sliding out when the mouse is over it. Default: Off"));
			this._navPinToggle.Invalidate();
		}

		// byPlayer: the player changed it (the window is resized and the change is reported); false: the saved setting is shown
		private void SetKeepMenuOpen(bool keep, bool byPlayer)
		{
			if (this._navPinToggle != null && this._navPinToggle.Checked != keep)
			{
				bool before = this._suppressNavPinEvents;
				this._suppressNavPinEvents = true;
				try
				{
					this._navPinToggle.Checked = keep;
				}
				finally
				{
					this._suppressNavPinEvents = before;
				}
			}

			if (this._navPinned == keep)
			{
				return;
			}

			int extra = this.NavExpandedWidth - this.NavCollapsedWidth;
			this._navPinned = keep;
			this.StopNavSlide();
			if (keep)
			{
				this._navExpanded = true;
			}
			else
			{
				// The pointer is on the toggle that was just clicked: the strip stays open over the page until the pointer leaves
				this._navExpanded = this._navPointerInside || this._navFocusOpen;
			}

			// The order keeps the change exactly the extra at any width: a raised minimum makes WinForms grow a window that is at its
			// minimum by itself, so turning on widens the window first and raises the minimum after; turning off lowers the minimum first
			if (keep)
			{
				this.ApplyNavMetrics();
				if (byPlayer)
				{
					this.ResizeWindowForMenu(extra);
				}

				this.ShiftNavPinMinimumWidth(extra);
			}
			else
			{
				this.ShiftNavPinMinimumWidth(-extra);
				this.ApplyNavMetrics();
				if (byPlayer)
				{
					this.ResizeWindowForMenu(-extra);
				}
			}

			this.PerformLayout();

			if (byPlayer)
			{
				this.KeepMenuOpenChanged?.Invoke(keep);
			}
		}

		// The window cannot be made narrower than its minimum plus the strip's extra width (the page would scroll). The change is
		// applied to the current minimum (not a stored number), so a minimum the DPI change scaled stays right
		private void ShiftNavPinMinimumWidth(int delta)
		{
			Size minimum = this.MinimumSize;
			if (!minimum.IsEmpty)
			{
				this.MinimumSize = new Size(Math.Max(0, minimum.Width + delta), minimum.Height);
			}
		}

		// Makes the window wider (or narrower) by the strip's extra width, so the page keeps its size. A window that would reach past
		// its screen's work area is moved left to stay on it. A maximized or minimized window keeps its place
		private void ResizeWindowForMenu(int deltaWidth)
		{
			if (this.WindowState != FormWindowState.Normal || deltaWidth == 0)
			{
				return;
			}

			Rectangle area = Screen.FromRectangle(this.Bounds).WorkingArea;
			int width = this.Width + deltaWidth;
			int left = this.Left;
			if (deltaWidth > 0 && left + width > area.Right)
			{
				left = Math.Max(area.Left, area.Right - width);
			}

			bool before = this._updatingAutomaticWindowSize;
			this._updatingAutomaticWindowSize = true;
			try
			{
				this.SetBounds(left, this.Top, width, this.Height);
			}
			finally
			{
				this._updatingAutomaticWindowSize = before;
			}
		}

		// The toggle lies on the bottom of the list and is as wide as the list; the list's edge goes on over it
		private void LayoutNavPinToggle()
		{
			if (this._navPinToggle == null || this._navList == null)
			{
				return;
			}

			int height = this._navPinToggle.Height;
			this._navPinToggle.SetBounds(this._navList.Left, this._navList.Bottom - height, this._navList.Width, height);
			this._navPinToggle.EdgeVisible = this.NavStrip.EdgeVisible;
			this._navPinToggle.EdgeColor = this.NavStrip.EdgeColor;
			this._navPinToggle.Invalidate();
		}

		// The list over the page, the toggle over the list
		private void RaiseNavStrip()
		{
			this._navList.BringToFront();
			this._navPinToggle?.BringToFront();
		}

		private void DrawV6NavPin(Graphics g, NavPinToggle toggle)
		{
			UiPalette pal = Ui.CurrentPalette;
			Rectangle bounds = toggle.ClientRectangle;
			g.FillRectangle(pal.NavBackBrush, bounds);
			if (toggle.Hovered)
			{
				g.FillRectangle(pal.NavHoverBackBrush, bounds);
			}

			if (toggle.EdgeVisible)
			{
				using (Pen edge = new Pen(toggle.EdgeColor))
				{
					g.DrawLine(edge, bounds.Width - 1, 0, bounds.Width - 1, bounds.Height);
				}
			}

			int iconSize = this.LogicalToDeviceUnits(12);
			Rectangle icon = new Rectangle(bounds.X + this.LogicalToDeviceUnits(7), bounds.Y + (bounds.Height - iconSize) / 2, iconSize, iconSize);
			DrawV6PinGlyph(g, icon, toggle.Checked ? pal.Accent : pal.MutedText, toggle.Checked);

			if (toggle.Focused)
			{
				ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(bounds, -1, -1), pal.NavText, pal.NavBack);
			}

			// Only the icon shows while the list is the strip
			if (toggle.Width <= this.NavCollapsedWidth)
			{
				return;
			}

			int textLeft = icon.Right + this.LogicalToDeviceUnits(4);
			int availableWidth = Math.Max(1, this.NavExpandedWidth - textLeft - this.LogicalToDeviceUnits(2));
			Rectangle textRect = new Rectangle(textLeft, bounds.Y, availableWidth, bounds.Height);
			using Font font = GetNavItemFont(toggle.Text, false, availableWidth, bounds.Height);
			TextRenderer.DrawText(g, toggle.Text, font, textRect, toggle.Checked ? pal.NavSelectedText : pal.NavText,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
		}

		// A push pin: a head, a bar and a needle; filled when the menu is kept open
		private static void DrawV6PinGlyph(Graphics g, Rectangle r, Color color, bool filled)
		{
			SmoothingMode previous = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			int mx = r.X + r.Width / 2;
			Rectangle head = new Rectangle(mx - r.Width / 4, r.Y, r.Width / 2, r.Height / 2);
			using (Pen pen = new Pen(color, 1.2f))
			using (SolidBrush brush = new SolidBrush(color))
			{
				if (filled)
				{
					g.FillRectangle(brush, head);
				}
				else
				{
					g.DrawRectangle(pen, head);
				}

				g.DrawLine(pen, r.X + r.Width / 6, head.Bottom, r.Right - r.Width / 6, head.Bottom);
				g.DrawLine(pen, mx, head.Bottom, mx, r.Bottom);
			}

			g.SmoothingMode = previous;
		}
	}
}
