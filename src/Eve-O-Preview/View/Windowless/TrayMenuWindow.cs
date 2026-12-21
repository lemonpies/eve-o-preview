using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using InteropConstants = EveOPreview.Services.InteropConstants;
using MonitorClamping = EveOPreview.Services.MonitorClamping;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The window of the tray icon's menu (TrayMenuElement; step 6): borderless, topmost, its shape the menu's rounded box and its 2 px
	/// shadow (DropDownPopup.Outline). Shown at the cursor with its bottom left there, flipped down or left to stay in the work area
	/// (Windows' own tray-menu rule; my proposal Q4); a submenu opens in a window of its own beside its row, 2 px away
	/// (shell-tray-icon-menu.html 55), its first row level with the row, flipped left at the work area's edge and kept inside it vertically.
	/// The menu takes the keys (it is activated); a submenu never is, the menu passes it the keys. It closes on a choice, Esc, or when it
	/// loses the foreground (a press outside). Its wiring to the tray icon is the page's (MainForm)
	/// </summary>
	public sealed class TrayMenuWindow : Form
	{
		/// <summary>The gap between the menu and its submenu (.dd-popup.sub margin-left 2px, 00:736).</summary>
		public const float SubmenuGap = 2f;

		private readonly Canvas _canvas;
		private readonly bool _isSubmenu;
		private TrayMenuWindow _submenu;
		private int _submenuRow = -1;

		public TrayMenuWindow(IReadOnlyList<TrayMenuItem> items, Palette palette, string language, float scale)
			: this(items, palette, language, scale, false)
		{
		}

		private TrayMenuWindow(IReadOnlyList<TrayMenuItem> items, Palette palette, string language, float scale, bool isSubmenu)
		{
			this._isSubmenu = isSubmenu;
			this.FormBorderStyle = FormBorderStyle.None;
			this.ShowInTaskbar = false;
			this.StartPosition = FormStartPosition.Manual;
			this.AutoScaleMode = AutoScaleMode.None;
			this.TopMost = true;
			this._canvas = new Canvas { Dock = DockStyle.Fill, TabStop = false, Language = language, Palette = palette, Background = Token.PopupShadow };
			if (isSubmenu)
			{
				this._canvas.DisableSelect();
			}
			this._canvas.UseScale(scale);
			this.Controls.Add(this._canvas);
			this.MenuElement = this._canvas.Root.Add(new TrayMenuElement("Menu", items, language));
			this.MenuElement.Chosen += (sender, item) => this.Choose(item);
			this.MenuElement.SubmenuWanted += (sender, wanted) => this.OpenSubmenu(wanted.Index, wanted.Keys);
			this.MenuElement.Closing += (sender, e) => this.Close();
			this.MenuElement.SubmenuLeft += (sender, e) => this.CloseSubmenu();
			RectangleF box = this.MenuElement.Bounds;
			int shadow = PaintContext.ToDevice(DropDownPopup.Shadow, scale);
			this.ClientSize = new Size(PaintContext.ToDevice(box.Width, scale) + shadow, PaintContext.ToDevice(box.Height, scale) + shadow);
			this.Region = DropDownPopup.Outline(PaintContext.ToDevice(box, scale), shadow, PaintContext.ToDevice(TrayMenuElement.Radius, scale));
			this._canvas.FocusElement(this.MenuElement);
		}

		/// <summary>An item was chosen, in the menu or its submenu (the window closes after).</summary>
		public event EventHandler<TrayMenuItem> Chosen;

		/// <summary>The menu (its canvas's element: the test seam reads and drives it, the window never shown).</summary>
		public TrayMenuElement MenuElement { get; }

		/// <summary>The open submenu's window, or null.</summary>
		public TrayMenuWindow Submenu => this._submenu;

		protected override bool ShowWithoutActivation => this._isSubmenu;

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams parameters = base.CreateParams;
				parameters.ExStyle |= (int)(InteropConstants.WS_EX_TOOLWINDOW | InteropConstants.WS_EX_TOPMOST | (this._isSubmenu ? InteropConstants.WS_EX_NOACTIVATE : 0u));
				return parameters;
			}
		}

		protected override void WndProc(ref Message m)
		{
			if (this._isSubmenu && m.Msg == InteropConstants.WM_MOUSEACTIVATE)
			{
				m.Result = (IntPtr)InteropConstants.MA_NOACTIVATE;
				return;
			}

			base.WndProc(ref m);
		}

		/// <summary>Shows the menu at a screen point (the cursor), in the foreground so it takes the keys.</summary>
		public void ShowAt(Point cursor)
		{
			this.Location = TrayMenuWindow.PlaceAtCursor(cursor, this.Size, Screen.FromPoint(cursor).WorkingArea);
			this.Show();
			this.Activate();
		}

		/// <summary>Where the menu opens for a cursor (screen px): its bottom left at the cursor; below it where it would leave the work area at the top, left of it at the right edge, kept inside.</summary>
		public static Point PlaceAtCursor(Point cursor, Size size, Rectangle workArea)
		{
			int x = cursor.X + size.Width > workArea.Right ? cursor.X - size.Width : cursor.X;
			int y = cursor.Y - size.Height < workArea.Top ? cursor.Y : cursor.Y - size.Height;
			return TrayMenuWindow.Inside(new Point(x, y), size, workArea);
		}

		/// <summary>
		/// Where a submenu opens beside its menu (screen px): gap right of the menu, its first row level with the row (rowTop: the row's top);
		/// left of the menu where it would leave the work area at the right; kept inside vertically
		/// </summary>
		public static Point PlaceSubmenu(Rectangle menu, int rowTop, Size size, Rectangle workArea, int gap, int firstRowInset)
		{
			int x = menu.Right + gap + size.Width > workArea.Right ? menu.Left - gap - size.Width : menu.Right + gap;
			return TrayMenuWindow.Inside(new Point(x, rowTop - firstRowInset), size, workArea);
		}

		private static Point Inside(Point at, Size size, Rectangle workArea)
		{
			return MonitorClamping.Within(at, size, workArea);
		}

		// The menu lost the foreground (a press outside, another window): it closes, its submenu with it
		protected override void OnDeactivate(EventArgs e)
		{
			base.OnDeactivate(e);
			if (!this._isSubmenu)
			{
				this.Close();
			}
		}

		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			this.CloseSubmenu();
			base.OnFormClosed(e);
		}

		// A choice is the menu's: a submenu passes it on, the menu closes with its submenu
		private void Choose(TrayMenuItem item)
		{
			this.Chosen?.Invoke(this, item);
			if (!this._isSubmenu)
			{
				this.CloseSubmenu();
				this.Close();
			}
		}

		// A row's submenu opens beside it (another one closes first); with the keys, its first row is highlighted and the keys go to it
		private void OpenSubmenu(int index, bool keys)
		{
			if (this._submenuRow != index)
			{
				this.CloseSubmenu();
				float scale = this._canvas.EngineScale;
				this._submenu = new TrayMenuWindow(this.MenuElement.Items[index].Submenu, this._canvas.Palette, this._canvas.Language, scale, true);
				this._submenuRow = index;
				this._submenu.Chosen += (sender, item) => this.Choose(item);
				this._submenu.MenuElement.Closing += (sender, e) => this.MenuElement.KeysIn = null;
				if (this.Visible)
				{
					Rectangle menu = this.RectangleToScreen(this._canvas.ToDevice(this.MenuElement.Bounds));
					int rowTop = this.RectangleToScreen(this._canvas.ToDevice(this.MenuElement.Rows[index].Bounds)).Top;
					int inset = PaintContext.ToDevice(TrayMenuElement.Border + TrayMenuElement.ListPadding, scale);
					this._submenu.Location = TrayMenuWindow.PlaceSubmenu(menu, rowTop, this._submenu.Size, Screen.FromControl(this).WorkingArea, PaintContext.ToDevice(SubmenuGap, scale), inset);
					this._submenu.Show(this);
				}
			}

			if (keys)
			{
				this.MenuElement.KeysIn = this._submenu.MenuElement;
				this._submenu.MenuElement.Highlighted = this._submenu.MenuElement.Items.Count > 0 && !this._submenu.MenuElement.Items[0].IsSeparator ? 0 : -1;
			}
		}

		private void CloseSubmenu()
		{
			if (this._submenu == null)
			{
				return;
			}

			this.MenuElement.KeysIn = null;
			this._submenu.Close();
			this._submenu.Dispose();
			this._submenu = null;
			this._submenuRow = -1;
		}
	}
}
