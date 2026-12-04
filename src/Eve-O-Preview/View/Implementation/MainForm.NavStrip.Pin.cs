using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The open menu and its "Minimize menu" toggle at the bottom of the page list. By default the list is always as wide as when it
	// is open (AppSettings.KeepMenuOpen, on), the spacer holds that width so the page starts to the right of it, and the window is
	// wider by the extra width (NavPinExtra) so the page keeps its size. The player can minimize the menu with the toggle (checked:
	// minimized): the list is then the icon strip that slides out on hover (MainForm.NavStrip.cs), and the window is narrower by the
	// same amount. It is an app-wide setting. The toggle's control name and locale key keep the old name ("NavKeepOpenToggle"), the
	// setting's name too: they are the registry's key to the toggle (SettingControls).
	//
	// The view's setter (the presenter pushes the saved setting when the window loads) only lays the window out: the window size that
	// was saved already holds the extra width. A change by the player (the toggle, or Reset to default) also resizes the window.
	public partial class MainForm
	{
		private const string NavPinKey = "MainForm.ContentTabControl.GeneralTabPage.NavKeepOpenToggle";
		// The text and tooltip of the toggle while the menu is minimized: what a click does then
		private const string NavKeepOpenKey = NavPinKey + ".KeepOpen";

		private NavPinToggle _navPinToggle;
		private bool _navPinned;
		private bool _suppressNavPinEvents;

		/// <summary>Raised when the player minimizes the menu or opens it again (the toggle, or Reset to default): true is open.</summary>
		public Action<bool> KeepMenuOpenChanged { get; set; }

		/// <summary>The "menu stays open" setting as the window shows it (false: the player minimized the menu).</summary>
		public bool KeepMenuOpen
		{
			get => this._navPinned;
			set => this.SetKeepMenuOpen(value, false);
		}

		/// <summary>The "Minimize menu" toggle at the bottom of the page list (checked: the menu is minimized).</summary>
		public NavPinToggle NavPin => this._navPinToggle;

		/// <summary>How much wider the window is with the menu open (0 when it is minimized): the strip's open width less its closed width.</summary>
		internal int NavPinExtra => this._navPinned ? this.NavExpandedWidth - this.NavCollapsedWidth : 0;

		/// <summary>The width the layout holds for the strip: the open width, or the closed width with the menu minimized.</summary>
		internal int NavSpacerWidth => this._navPinned ? this.NavExpandedWidth : this.NavCollapsedWidth;

		private void InitNavPinToggle()
		{
			this._navPinToggle = new NavPinToggle
			{
				Name = "NavKeepOpenToggle",
				Height = Ui.Px(this, Ui.NavItemHeight),
				Width = this.NavCollapsedWidth,
				// The window starts as a menu that is minimized, until the presenter shows the saved setting (SetKeepMenuOpen)
				Checked = true
			};
			this._navPinToggle.Paint += (s, e) => this.DrawV6NavPin(e.Graphics, this._navPinToggle);
			this._navPinToggle.CheckedChanged += (s, e) =>
			{
				// The text names what a click does now, whoever changed the state (the player, or the saved setting shown)
				this.RefreshNavPinText();
				if (!this._suppressNavPinEvents)
				{
					this.SetKeepMenuOpen(!this._navPinToggle.Checked, true);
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

		// The toggle's text and tooltip, in the window's language: what a click does now. With the menu open it minimizes it ("Minimize
		// menu"); with the menu minimized (the toggle is checked) it opens it again ("Keep menu open"). The control's name, the setting's
		// name and the search words are the ones of the first text (SettingControls, MainForm.Search.cs, MainForm.ResetMenu.cs)
		private void RefreshNavPinText()
		{
			if (this._navPinToggle == null)
			{
				return;
			}

			if (this._navPinToggle.Checked)
			{
				this._navPinToggle.Text = LocalizationExtensions.GetString(NavKeepOpenKey, "Keep menu open");
				FormToolTips.For(this).SetToolTip(this._navPinToggle, LocalizationExtensions.GetString(
					NavKeepOpenKey + ".ToolTip", "Opens the page list again and keeps it open next to the page. The window gets wider by the list's width. Default: Off"));
			}
			else
			{
				this._navPinToggle.Text = LocalizationExtensions.GetString(NavPinKey, "Minimize menu");
				FormToolTips.For(this).SetToolTip(this._navPinToggle, LocalizationExtensions.GetString(
					NavPinKey + ".ToolTip", "Shrinks the page list to icons that slide out when the mouse is over them. The window gets narrower by the list's width. Default: Off"));
			}

			this._navPinToggle.AccessibleName = this._navPinToggle.Text;
			// The other text may need another line
			this.LayoutNavPinToggle();
			this._navPinToggle.Invalidate();
		}

		// keep: the menu stays open (the toggle is checked when it is minimized)
		// byPlayer: the player changed it (the window is resized and the change is reported); false: the saved setting is shown
		private void SetKeepMenuOpen(bool keep, bool byPlayer)
		{
			if (this._navPinToggle != null && this._navPinToggle.Checked == keep)
			{
				bool before = this._suppressNavPinEvents;
				this._suppressNavPinEvents = true;
				try
				{
					this._navPinToggle.Checked = !keep;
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

		// The toggle lies on the bottom of the list and is as wide as the list; the list's edge goes on over it. The list ends on the footer,
		// so the toggle's bottom stays above it
		private void LayoutNavPinToggle()
		{
			if (this._navPinToggle == null || this._navList == null)
			{
				return;
			}

			int height = this.NavPinToggleHeight();
			this._navPinToggle.SetBounds(this._navList.Left, this._navList.Bottom - height, this._navList.Width, height);
			this._navPinToggle.EdgeVisible = this.NavStrip.EdgeVisible;
			this._navPinToggle.EdgeColor = this.NavStrip.EdgeColor;
			this._navPinToggle.Invalidate();
		}

		// (S1, rule R4): the toggle is as high as its text needs at the page list's font, wrapped at the room the open list gives it: one line
		// or two, never more, with room above and below; never less than a page's row. Its text was shrunk to fit a row's height
		private int NavPinToggleHeight()
		{
			int rowHeight = Ui.Px(this, Ui.NavItemHeight);
			if (string.IsNullOrEmpty(this._navPinToggle.Text))
			{
				return rowHeight;
			}

			Font font = this._navList.Font;
			TextFormatFlags flags = TextFormatFlags.NoPrefix;
			int oneLine = TextRenderer.MeasureText(this._navPinToggle.Text, font, new Size(int.MaxValue, int.MaxValue), flags | TextFormatFlags.SingleLine).Height;
			int wrapped = TextRenderer.MeasureText(this._navPinToggle.Text, font, new Size(Math.Max(1, this.NavTextWidth), int.MaxValue), flags | TextFormatFlags.WordBreak).Height;
			return Math.Max(rowHeight, Math.Min(wrapped, 2 * oneLine) + Ui.Px(this, 8));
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

			int iconSize = Ui.Px(this, 12);
			Rectangle icon = new Rectangle(bounds.X + Ui.Px(this, 7), bounds.Y + (bounds.Height - iconSize) / 2, iconSize, iconSize);
			DrawV6MinimizeGlyph(g, icon, toggle.Checked ? pal.Accent : pal.MutedText, toggle.Checked);

			if (toggle.Focused)
			{
				ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(bounds, -1, -1), pal.NavText, pal.NavBack);
			}

			// Only the icon shows while the list is the strip
			if (toggle.Width <= this.NavCollapsedWidth)
			{
				return;
			}

			int textLeft = icon.Right + Ui.Px(this, 4);
			int availableWidth = Math.Max(1, this.NavExpandedWidth - textLeft - Ui.Px(this, 2));
			Rectangle textRect = new Rectangle(textLeft, bounds.Y, availableWidth, bounds.Height);
			using Font font = this.GetNavItemFont(toggle.Text, false, availableWidth, bounds.Height);
			TextRenderer.DrawText(g, toggle.Text, font, textRect, toggle.Checked ? pal.NavSelectedText : pal.NavText,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
		}

		// Two chevrons: pointing left while the menu is open (a click minimizes it), pointing right while it is minimized
		private static void DrawV6MinimizeGlyph(Graphics g, Rectangle r, Color color, bool minimized)
		{
			SmoothingMode previous = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			int my = r.Y + r.Height / 2;
			int half = r.Height / 4;
			int step = r.Width / 2 - 1;
			using (Pen pen = new Pen(color, 1.2f))
			{
				for (int i = 0; i < 2; i++)
				{
					int tip = minimized ? r.X + step * i + step - 1 : r.X + step * i + 1;
					int back = minimized ? tip - half : tip + half;
					g.DrawLines(pen, new[] { new Point(back, my - half), new Point(tip, my), new Point(back, my + half) });
				}
			}

			g.SmoothingMode = previous;
		}
	}
}
