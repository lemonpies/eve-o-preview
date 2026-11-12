using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		public const int ResizeBorderLogicalPx = 6;
		public const int WM_NCCALCSIZE = 0x0083;
		public const int WM_NCHITTEST = 0x0084;
		public const int WM_NCLBUTTONDBLCLK = 0x00A3;
		public const int WM_NCRBUTTONUP = 0x00A5;
		public const int WM_SYSCOMMAND = 0x0112;
		public const int HTTRANSPARENT = -1;
		public const int HTCLIENT = 1;
		public const int HTCAPTION = 2;
		public const int HTLEFT = 10;
		public const int HTRIGHT = 11;
		public const int HTTOP = 12;
		public const int HTTOPLEFT = 13;
		public const int HTTOPRIGHT = 14;
		public const int HTBOTTOM = 15;
		public const int HTBOTTOMLEFT = 16;
		public const int HTBOTTOMRIGHT = 17;
		public const int SC_SIZE = 0xF000;
		public const int SC_MOVE = 0xF010;
		public const int SC_MAXIMIZE = 0xF030;
		public const int SC_KEYMENU = 0xF100;
		public const int GWL_STYLE = -16;
		public const int WS_MAXIMIZEBOX = 0x00010000;
		public const int WS_MINIMIZEBOX = 0x00020000;
		public const int WS_THICKFRAME = 0x00040000;
		public const int WS_SYSMENU = 0x00080000;
		public const int DWMWA_WINDOW_CORNER_PREFERENCE = DwmNativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE;
		public const int DWMWCP_ROUND = DwmNativeMethods.DWMWCP_ROUND;
		public const int DWMWA_BORDER_COLOR = DwmNativeMethods.DWMWA_BORDER_COLOR;
		public const int DWMWA_COLOR_NONE = DwmNativeMethods.DWMWA_COLOR_NONE;

		// Control.Visible returns false whenever the parent Form has not been shown on screen,
		// so IsSelfVisible reads Control.GetState(STATE_VISIBLE) directly to check the control's
		// own visibility flag for FindDeepestVisibleControlAt, Advanced diff checks, and unshown unit tests.
		private static readonly MethodInfo GetStateMethod =
			typeof(Control).GetMethod("GetState", BindingFlags.Instance | BindingFlags.NonPublic);
		private const int STATE_VISIBLE = 0x00000002;

		// WinForms' Control.SetBoundsCore and Form.SetClientSizeCore call AdjustWindowRectEx with
		// CreateParams.Style (which includes WS_THICKFRAME); syncing _clientWidth and _clientHeight
		// keeps ClientSize == Size before and after handle creation matching our WM_NCCALCSIZE handler.
		private static readonly FieldInfo ClientWidthField =
			typeof(Control).GetField("_clientWidth", BindingFlags.Instance | BindingFlags.NonPublic)
			?? typeof(Control).GetField("clientWidth", BindingFlags.Instance | BindingFlags.NonPublic);
		private static readonly FieldInfo ClientHeightField =
			typeof(Control).GetField("_clientHeight", BindingFlags.Instance | BindingFlags.NonPublic)
			?? typeof(Control).GetField("clientHeight", BindingFlags.Instance | BindingFlags.NonPublic);

		private PictureBox _windowIconBox;
		private Label _windowTitleLabel;
		private Button _minimizeButton;
		private Button _closeButton;
		private ContextMenuStrip _windowSystemMenu;
		private ToolTip _chromeToolTip;
		private readonly Dictionary<Control, ChildHitTestWindow> _childHitTestWindows = new Dictionary<Control, ChildHitTestWindow>();
		private readonly List<(IntPtr Handle, int Attribute, int Value)> _dwmWindowAttributeCalls = new List<(IntPtr Handle, int Attribute, int Value)>();

		public PictureBox WindowIconBox => this._windowIconBox;
		public Label WindowTitleLabel => this._windowTitleLabel;
		public Button WindowMinimizeButton => this._minimizeButton;
		public Button WindowCloseButton => this._closeButton;
		public ContextMenuStrip WindowSystemMenu => this._windowSystemMenu;
		public int WindowSystemMenuOpenedCount { get; private set; }
		public int TrackedChildHitTestCount => this._childHitTestWindows.Count;
		public IReadOnlyList<(IntPtr Handle, int Attribute, int Value)> DwmWindowAttributeCalls => this._dwmWindowAttributeCalls;

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams cp = base.CreateParams;
				// With FormBorderStyle.None, WinForms omits WS_THICKFRAME, WS_MINIMIZEBOX, and WS_SYSMENU
				// and leaves WS_MAXIMIZEBOX set. Setting WS_THICKFRAME | WS_MINIMIZEBOX | WS_SYSMENU and
				// clearing WS_MAXIMIZEBOX enables Aero side snap, taskbar click/Win+Down minimize, DWM's
				// native shadow, and Wine edge resize (SC_SIZE), while preventing maximize; WM_NCCALCSIZE
				// suppresses the visible frame.
				cp.Style |= WS_THICKFRAME | WS_MINIMIZEBOX | WS_SYSMENU;
				cp.Style &= ~WS_MAXIMIZEBOX;
				return cp;
			}
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			this.SuppressNativeWindowBorder();
		}

		private void SuppressNativeWindowBorder()
		{
			if (!this.IsHandleCreated)
			{
				return;
			}

			IntPtr handle = this.Handle;
			// Suppress Windows 11's 1-px native border on EVE-O's own borderless settings window;
			// Windows 10 and Wine ignore DWMWA_BORDER_COLOR (HRESULT ignored).
			this.SetOwnWindowDwmAttribute(handle, DWMWA_BORDER_COLOR, DWMWA_COLOR_NONE);
			// Explicitly request Windows 11 rounded corners (DWMWCP_ROUND = 2) on EVE-O's own settings
			// window handle because WM_NCCALCSIZE returning 0 with DWMWA_COLOR_NONE otherwise leaves
			// the corners sharp; Windows 10 and Wine have no corner rounding and ignore this attribute.
			this.SetOwnWindowDwmAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, DWMWCP_ROUND);
		}

		private void SetOwnWindowDwmAttribute(IntPtr handle, int attribute, int value)
		{
			this._dwmWindowAttributeCalls.Add((handle, attribute, value));
			try
			{
				int attrValue = value;
				DwmNativeMethods.DwmSetWindowAttribute(handle, attribute, ref attrValue, sizeof(int));
			}
			catch
			{
				// DwmNativeMethods.Sim throws when SimDesktopBridge.ActiveDesktop is null in unit tests,
				// and dwmapi.dll is unavailable on non-Windows platforms.
			}
		}

		protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
		{
			base.SetBoundsCore(x, y, width, height, specified);
			if (this.WindowState == FormWindowState.Normal && ClientWidthField != null && ClientHeightField != null)
			{
				ClientWidthField.SetValue(this, this.Width);
				ClientHeightField.SetValue(this, this.Height);
			}
		}

		protected override void SetClientSizeCore(int x, int y)
		{
			this.SetBounds(this.Left, this.Top, x, y, BoundsSpecified.Size);
			if (ClientWidthField != null && ClientHeightField != null)
			{
				ClientWidthField.SetValue(this, x);
				ClientHeightField.SetValue(this, y);
			}
			this.OnClientSizeChanged(EventArgs.Empty);
		}

		protected override Rectangle GetScaledBounds(Rectangle bounds, SizeF factor, BoundsSpecified specified)
		{
			Rectangle rect = bounds;
			if (!this.TopLevel)
			{
				if ((specified & BoundsSpecified.X) != 0)
				{
					rect.X = (int)Math.Round(bounds.X * factor.Width);
				}
				if ((specified & BoundsSpecified.Y) != 0)
				{
					rect.Y = (int)Math.Round(bounds.Y * factor.Height);
				}
			}
			if ((specified & BoundsSpecified.Width) != 0)
			{
				rect.Width = (int)Math.Round(bounds.Width * factor.Width);
			}
			if ((specified & BoundsSpecified.Height) != 0)
			{
				rect.Height = (int)Math.Round(bounds.Height * factor.Height);
			}
			return rect;
		}

		protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
		{
			Size minSize = this.MinimumSize;
			Size maxSize = this.MaximumSize;
			base.ScaleControl(factor, specified);
			if (!minSize.IsEmpty)
			{
				this.MinimumSize = new Size(
					(int)Math.Round(minSize.Width * factor.Width),
					(int)Math.Round(minSize.Height * factor.Height));
			}
			if (!maxSize.IsEmpty)
			{
				this.MaximumSize = new Size(
					(int)Math.Round(maxSize.Width * factor.Width),
					(int)Math.Round(maxSize.Height * factor.Height));
			}
		}

		internal int ScaleLogical(int logicalPx)
		{
			int dpiScaled = this.LogicalToDeviceUnits(logicalPx);
			if (this._topBarPanel != null && this._topBarPanel.Height > 0)
			{
				int barScaled = (int)Math.Round(logicalPx * (this._topBarPanel.Height / (double)Ui.TopBarHeight));
				return Math.Max(dpiScaled, barScaled);
			}

			return dpiScaled;
		}

		public void ClickMinimizeButton()
		{
			this.Minimize();
			if (!this.Visible)
			{
				this.FormMinimized?.Invoke();
			}
		}

		public void ClickCloseButton()
		{
			this.Close();
		}

		internal void InitChrome()
		{
			// CreateParams sets WS_THICKFRAME | WS_MINIMIZEBOX | WS_SYSMENU and clears WS_MAXIMIZEBOX
			this.FormBorderStyle = FormBorderStyle.None;

			this._windowIconBox = new PictureBox
			{
				Name = "WindowIconBox",
				SizeMode = PictureBoxSizeMode.StretchImage,
				Size = new Size(this.ScaleLogical(16), this.ScaleLogical(16)),
				TabStop = false
			};
			this._windowIconBox.MouseClick += (s, e) =>
			{
				if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right)
				{
					this.OpenWindowSystemMenu();
				}
			};
			this.SyncWindowChromeIcon();

			this._windowTitleLabel = new Label
			{
				Name = "WindowTitleLabel",
				Text = string.IsNullOrEmpty(this.Text) ? "EVE-O-Preview" : this.Text,
				AutoSize = true,
				TabStop = false
			};

			this._minimizeButton = new Button
			{
				Name = "WindowMinimizeButton",
				AccessibleName = LocalizationExtensions.GetString("MainForm.WindowMenu.Minimize", "Minimize"),
				Text = "\u2212",
				TextAlign = ContentAlignment.MiddleCenter,
				Size = new Size(this.ScaleLogical(28), this.ScaleLogical(24)),
				TabStop = false,
				UseVisualStyleBackColor = true
			};
			this._minimizeButton.Click += (s, e) => this.ClickMinimizeButton();

			this._closeButton = new Button
			{
				Name = "WindowCloseButton",
				AccessibleName = LocalizationExtensions.GetString("MainForm.WindowMenu.Close", "Close"),
				Text = "\u00D7",
				TextAlign = ContentAlignment.MiddleCenter,
				Size = new Size(this.ScaleLogical(28), this.ScaleLogical(24)),
				TabStop = false,
				UseVisualStyleBackColor = true
			};
			this._closeButton.Click += (s, e) => this.ClickCloseButton();

			this._windowSystemMenu = new ContextMenuStrip
			{
				Name = "WindowSystemMenu"
			};
			ToolStripMenuItem moveItem = new ToolStripMenuItem("Move") { Name = "WindowMenuMoveItem" };
			moveItem.Click += (s, e) => this.SendSysCommand(SC_MOVE);
			ToolStripMenuItem sizeItem = new ToolStripMenuItem("Size") { Name = "WindowMenuSizeItem" };
			sizeItem.Click += (s, e) => this.SendSysCommand(SC_SIZE);
			ToolStripMenuItem minimizeItem = new ToolStripMenuItem("Minimize") { Name = "WindowMenuMinimizeItem" };
			minimizeItem.Click += (s, e) => this.ClickMinimizeButton();
			ToolStripMenuItem closeItem = new ToolStripMenuItem("Close")
			{
				Name = "WindowMenuCloseItem",
				ShortcutKeyDisplayString = "Alt+F4"
			};
			closeItem.Click += (s, e) => this.ClickCloseButton();
			this._windowSystemMenu.Items.AddRange(new ToolStripItem[]
			{
				moveItem,
				sizeItem,
				minimizeItem,
				new ToolStripSeparator { Name = "WindowMenuSeparator" },
				closeItem
			});

			if (this._topBarPanel != null)
			{
				this._topBarPanel.Controls.Add(this._windowIconBox);
				this._topBarPanel.Controls.Add(this._windowTitleLabel);
				this._topBarPanel.Controls.Add(this._minimizeButton);
				this._topBarPanel.Controls.Add(this._closeButton);
			}

			this.InitSearch();
			this.RefreshChromeLocalization();
			this.AttachChildHitTestRecursive(this);
		}

		internal void DisposeChrome()
		{
			this.DetachChildHitTestRecursive(this);
			if (this._childHitTestWindows.Count > 0)
			{
				foreach (ChildHitTestWindow hook in new List<ChildHitTestWindow>(this._childHitTestWindows.Values))
				{
					hook.Detach();
				}
				this._childHitTestWindows.Clear();
			}

			if (this._windowIconBox?.Image != null)
			{
				Image img = this._windowIconBox.Image;
				this._windowIconBox.Image = null;
				img.Dispose();
			}

			this.RemoveSearchOutsideClickFilter();

			// The form's one ToolTip (FormToolTips) is disposed with the form there; this only lets go of it
			this._chromeToolTip = null;

			if (this._windowSystemMenu != null)
			{
				this._windowSystemMenu.Dispose();
				this._windowSystemMenu = null;
			}
		}

		internal void AttachPagesHitTest()
		{
			if (this._pages == null)
			{
				return;
			}

			foreach (UserControl page in this._pages)
			{
				this.AttachChildHitTestRecursive(page);
			}
		}

		internal void UpdateChromeTopBarLayout()
		{
			if (this._topBarPanel == null)
			{
				return;
			}

			int gap = this.ScaleLogical(Ui.Gap);
			int edge = this.ScaleLogical(ResizeBorderLogicalPx);
			int topBarW = this._topBarPanel.ClientSize.Width;
			int topBarH = this._topBarPanel.ClientSize.Height;

			if (this._windowIconBox != null)
			{
				int iconSz = this.ScaleLogical(16);
				int iconY = Math.Max(edge, (topBarH - iconSz) / 2);
				this._windowIconBox.Bounds = new Rectangle(gap, iconY, iconSz, iconSz);
			}

			if (this._windowTitleLabel != null)
			{
				int titleX = ((this._windowIconBox != null) ? this._windowIconBox.Right : gap) + this.ScaleLogical(6);
				int titleY = Math.Max(edge, (topBarH - this._windowTitleLabel.PreferredHeight) / 2);
				this._windowTitleLabel.Location = new Point(titleX, titleY);
			}

			int btnW = this.ScaleLogical(28);
			int btnH = this.ScaleLogical(24);
			int btnY = Math.Max(edge, (topBarH - btnH) / 2);
			int btnGap = this.ScaleLogical(2);
			int rightLimit = topBarW - gap;

			if (this._closeButton != null)
			{
				int closeX = Math.Max(0, rightLimit - btnW);
				this._closeButton.Bounds = new Rectangle(closeX, btnY, btnW, btnH);
				rightLimit = this._closeButton.Left - btnGap;
			}

			if (this._minimizeButton != null)
			{
				int minX = Math.Max(0, rightLimit - btnW);
				this._minimizeButton.Bounds = new Rectangle(minX, btnY, btnW, btnH);
				rightLimit = this._minimizeButton.Left - this.ScaleLogical(10);
			}

			if (this._profileIconsRow != null)
			{
				int searchNeed = this.ScaleLogical(28) + gap + (this._searchOpen ? this.ScaleLogical(SearchBoxLogicalWidth) + gap : 0);
				int minLeft = this.ScaleLogical(120) + searchNeed;
				int maxAvailable = Math.Max(this.ScaleLogical(40), rightLimit - minLeft);
				int rowW = this._profileIconsRow.CalculatePreferredWidth(maxAvailable);
				int rowX = Math.Max(0, rightLimit - rowW);
				int rowH = this._profileIconsRow.Height;
				int rowY = Math.Max(edge, (topBarH - rowH) / 2);
				this._profileIconsRow.Bounds = new Rectangle(rowX, rowY, rowW, rowH);

				// The search button and, while open, its box sit left of the profile row (MainForm.Search.cs); the title hides before them
				int leftEdge = this.LayoutSearchControls(rowX, topBarH, edge);
				if (this._windowTitleLabel != null)
				{
					this._windowTitleLabel.Visible = (this._windowTitleLabel.Right + this.ScaleLogical(8) <= leftEdge);
				}
			}
		}

		public void SyncWindowChromeIcon()
		{
			if (this._windowIconBox == null || this.Icon == null)
			{
				return;
			}

			try
			{
				int sz = Math.Max(16, this.LogicalToDeviceUnits(16));
				using (Icon sized = new Icon(this.Icon, new Size(sz, sz)))
				{
					Image previous = this._windowIconBox.Image;
					this._windowIconBox.Image = sized.ToBitmap();
					previous?.Dispose();
				}
			}
			catch
			{
				// Fall back to default Icon.ToBitmap() when creating a size-specific Icon handle fails
				try
				{
					Image previous = this._windowIconBox.Image;
					this._windowIconBox.Image = this.Icon.ToBitmap();
					previous?.Dispose();
				}
				catch
				{
					// Ignore GDI+ bitmap conversion failure on non-standard icon data
				}
			}
		}

		// The close button hides the window to the tray (it does not exit) while "Minimize to system tray" is on: its tooltip says so
		internal void UpdateCloseButtonToolTip()
		{
			if (this._closeButton == null)
			{
				return;
			}

			this._chromeToolTip = this._chromeToolTip ?? FormToolTips.For(this);
			bool toTray = this._minimizeToTray;
			string text = toTray
				? LocalizationExtensions.GetString("MainForm.WindowMenu.CloseToTray", "Close to the system tray")
				: LocalizationExtensions.GetString("MainForm.WindowMenu.Close", "Close");
			this._chromeToolTip.SetToolTip(this._closeButton, text);
		}

		// The accessible names of the main window's own anchor pickers and colour buttons, in the window's language (the controls of
		// the pages are made when their page is first opened, so a control that doesn't exist yet gets its name when it is made)
		private void RefreshAccessibleNames()
		{
			MainForm.SetAccessibleName(this.ClientLabelAnchorPicker, "ClientLabelAnchor", "Character label (label column) position");
			MainForm.SetAccessibleName(this.OverlayLabelAnchorPicker, "OverlayLabelAnchor", "Overlay label position");
			MainForm.SetAccessibleName(this.CycleGroupIndicatorAnchorPicker, "CycleIndicatorAnchor", "Cycle group indicator position");
			MainForm.SetAccessibleName(this.ZoomAnchorPicker, "ZoomAnchor", "Zoom anchor");
			MainForm.SetAccessibleName(this.OverlayLabelColorButton, "LabelColor", "Label color");
			MainForm.SetAccessibleName(this.OverlayLabelOutlineColorButton, "LabelOutlineColor", "Label outline color");
			MainForm.SetAccessibleName(this.SystemNameLabelColorButton, "SystemLabelColor", "System label color");
			MainForm.SetAccessibleName(this.SystemNameLabelOutlineColorButton, "SystemLabelOutlineColor", "System label outline color");
			MainForm.SetAccessibleName(this.ActiveClientHighlightColorButton, "HighlightColor", "Highlight color");
			MainForm.SetAccessibleName(this.AgressionColorButton, "AggressionColor", "Aggression color");
			MainForm.SetAccessibleName(this.PreventPreviewColorButton, "PreviewColor", "Preview color");
			MainForm.SetAccessibleName(this.SystemNameLabelAnchorPicker, "Anchor", "Anchor");
			MainForm.SetAccessibleName(this.btnLabelFont, "Font", "Font");
			MainForm.SetAccessibleName(this.SystemNameLabelFontButton, "Font", "Font");
			if (this.AlertColorSwatches != null)
			{
				for (int i = 0; i < this.AlertColorSwatches.Length; i++)
				{
					if (this.AlertColorSwatches[i] != null)
					{
						this.AlertColorSwatches[i].AccessibleName = LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.Accessible.AlertColor", "Alert color {0}"), "Alert color {0}", i + 1);
					}
				}
			}
		}

		private static void SetAccessibleName(Control control, string id, string fallback)
		{
			if (control != null)
			{
				control.AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible." + id, fallback);
			}
		}

		public void RefreshChromeLocalization()
		{
			this._chromeToolTip = this._chromeToolTip ?? FormToolTips.For(this);
			this.RefreshSearchLocalization();
			this._profileIconsRow?.RefreshLocalization();
			string minText = LocalizationExtensions.GetString("MainForm.WindowMenu.Minimize", "Minimize");
			string closeText = LocalizationExtensions.GetString("MainForm.WindowMenu.Close", "Close");
			string moveText = LocalizationExtensions.GetString("MainForm.WindowMenu.Move", "Move");
			string sizeText = LocalizationExtensions.GetString("MainForm.WindowMenu.Size", "Size");

			if (this._minimizeButton != null)
			{
				this._minimizeButton.Text = "\u2212";
				this._minimizeButton.AccessibleName = minText;
				this._chromeToolTip.SetToolTip(this._minimizeButton, minText);
			}
			if (this._closeButton != null)
			{
				this._closeButton.Text = "\u00D7";
				this._closeButton.AccessibleName = closeText;
				this.UpdateCloseButtonToolTip();
			}
			this.RefreshAccessibleNames();
			if (this._windowSystemMenu != null)
			{
				foreach (ToolStripItem item in this._windowSystemMenu.Items)
				{
					if (item is ToolStripMenuItem menuItem)
					{
						switch (menuItem.Name)
						{
							case "WindowMenuMoveItem":
								menuItem.Text = moveText;
								break;
							case "WindowMenuSizeItem":
								menuItem.Text = sizeText;
								break;
							case "WindowMenuMinimizeItem":
								menuItem.Text = minText;
								break;
							case "WindowMenuCloseItem":
								menuItem.Text = closeText;
								break;
						}
					}
				}
			}
		}

		public void OpenWindowSystemMenu()
		{
			this.WindowSystemMenuOpenedCount++;
			if (this.Visible && this._windowSystemMenu != null)
			{
				int x = this.ScaleLogical(Ui.Gap);
				int y = this._topBarPanel?.Bottom ?? this.ScaleLogical(Ui.TopBarHeight);
				this._windowSystemMenu.Show(this, new Point(x, y));
			}
		}

		private void SendSysCommand(int command)
		{
			if (!this.IsHandleCreated)
			{
				return;
			}

			Message msg = Message.Create(this.Handle, WM_SYSCOMMAND, (IntPtr)command, IntPtr.Zero);
			base.WndProc(ref msg);
		}

		public int HitTestClientPoint(Point formClientPoint)
		{
			int width = this.ClientSize.Width;
			int height = this.ClientSize.Height;
			if (formClientPoint.X < 0 || formClientPoint.Y < 0 || formClientPoint.X >= width || formClientPoint.Y >= height)
			{
				return HTCLIENT;
			}

			if (this.WindowState == FormWindowState.Normal)
			{
				int edge = this.ScaleLogical(ResizeBorderLogicalPx);
				bool left = formClientPoint.X < edge;
				bool right = formClientPoint.X >= width - edge;
				bool top = formClientPoint.Y < edge;
				bool bottom = formClientPoint.Y >= height - edge;

				if (top && left) return HTTOPLEFT;
				if (top && right) return HTTOPRIGHT;
				if (bottom && left) return HTBOTTOMLEFT;
				if (bottom && right) return HTBOTTOMRIGHT;
				if (left) return HTLEFT;
				if (right) return HTRIGHT;
				if (top) return HTTOP;
				if (bottom) return HTBOTTOM;
			}

			Control deepest = this.FindDeepestVisibleControlAt(formClientPoint, out Point leafClientPoint);
			if (this.IsDraggableBackgroundControl(deepest, leafClientPoint))
			{
				return HTCAPTION;
			}

			return HTCLIENT;
		}

		public int SendNcHitTest(Point formClientPoint)
		{
			Point screenPt = this.IsHandleCreated ? this.PointToScreen(formClientPoint) : formClientPoint;
			Message msg = Message.Create(this.Handle, WM_NCHITTEST, IntPtr.Zero, MainForm.PackScreenPoint(screenPt));
			this.WndProc(ref msg);
			return msg.Result.ToInt32();
		}

		public int SendChildNcHitTest(Control child, Point childClientPoint)
		{
			if (child == null)
			{
				return HTCLIENT;
			}

			this.AttachChildHitTestRecursive(child);
			Point screenPt = child.IsHandleCreated ? child.PointToScreen(childClientPoint) : childClientPoint;
			Message msg = Message.Create(child.Handle, WM_NCHITTEST, IntPtr.Zero, MainForm.PackScreenPoint(screenPt));
			if (this._childHitTestWindows.TryGetValue(child, out ChildHitTestWindow hook))
			{
				hook.ProcessMessage(ref msg);
				return msg.Result.ToInt32();
			}

			return HTCLIENT;
		}

		internal bool HandleChromeWndProc(ref Message m)
		{
			if (m.Msg == WM_NCCALCSIZE)
			{
				// Suppress the standard non-client frame and title bar while keeping WS_THICKFRAME in GWL_STYLE
				m.Result = IntPtr.Zero;
				return true;
			}

			if (m.Msg == WM_NCHITTEST)
			{
				Point screenPt = MainForm.DecodeScreenPoint(m.LParam);
				Point clientPt = this.IsHandleCreated ? this.PointToClient(screenPt) : screenPt;
				m.Result = (IntPtr)this.HitTestClientPoint(clientPt);
				return true;
			}

			if (m.Msg == WM_NCLBUTTONDBLCLK && m.WParam.ToInt32() == HTCAPTION)
			{
				// No maximize: double-clicking the background does nothing
				m.Result = IntPtr.Zero;
				return true;
			}

			if (m.Msg == WM_NCRBUTTONUP && m.WParam.ToInt32() == HTCAPTION)
			{
				this.OpenWindowSystemMenu();
				m.Result = IntPtr.Zero;
				return true;
			}

			if (m.Msg == WM_SYSCOMMAND)
			{
				int cmd = (int)(m.WParam.ToInt64() & 0xFFF0);
				if (cmd == SC_MAXIMIZE)
				{
					m.Result = IntPtr.Zero;
					return true;
				}
				if (cmd == SC_KEYMENU && (int)(m.LParam.ToInt64() & 0xFFFF) == ' ')
				{
					this.OpenWindowSystemMenu();
					m.Result = IntPtr.Zero;
					return true;
				}
			}

			return false;
		}

		private Control FindDeepestVisibleControlAt(Point formClientPoint, out Point leafClientPoint)
		{
			Control current = this;
			Point currentPt = formClientPoint;

			while (true)
			{
				if (current is ScrollableControl sc)
				{
					if ((sc.VerticalScroll.Visible && currentPt.X >= sc.ClientSize.Width) ||
						(sc.HorizontalScroll.Visible && currentPt.Y >= sc.ClientSize.Height))
					{
						leafClientPoint = currentPt;
						return current;
					}
				}

				Control matchedChild = null;
				Point nextPt = Point.Empty;

				foreach (Control child in current.Controls)
				{
					if (!MainForm.IsSelfVisible(child))
					{
						continue;
					}

					if (child.Bounds.Contains(currentPt))
					{
						int borderOffset = (child is Panel p && p.BorderStyle != BorderStyle.None)
							? Math.Max(0, (child.Width - child.ClientSize.Width) / 2)
							: 0;
						matchedChild = child;
						nextPt = new Point(currentPt.X - child.Left - borderOffset, currentPt.Y - child.Top - borderOffset);
						break;
					}
				}

				if (matchedChild == null)
				{
					leafClientPoint = currentPt;
					return current;
				}

				current = matchedChild;
				currentPt = nextPt;
			}
		}

		private bool IsDraggableBackgroundControl(Control leaf, Point leafClientPoint)
		{
			if (leaf == null)
			{
				return true;
			}

			if (leaf is ScrollableControl sc)
			{
				if ((sc.VerticalScroll.Visible && leafClientPoint.X >= sc.ClientSize.Width) ||
					(sc.HorizontalScroll.Visible && leafClientPoint.Y >= sc.ClientSize.Height))
				{
					return false;
				}
			}

			if (leaf == this._navList)
			{
				// The open strip is all client: the mouse over its empty part must not hand over to the window (the strip would close)
				if (this._navExpanded || this._navList.Width > this.NavCollapsedWidth)
				{
					return false;
				}

				// Collapsed, the empty part below the icons stays a drag area of the borderless window (drags it by its
				// background): the mouse there neither opens the strip nor is a click
				for (int i = 0; i < this._navList.Items.Count; i++)
				{
					if (this._navList.GetItemRectangle(i).Contains(leafClientPoint))
					{
						return false;
					}
				}
				return true;
			}

			if (leaf == this || leaf is UserControl || leaf is Panel || leaf is GroupBox)
			{
				return true;
			}

			return false;
		}

		internal static bool IsSelfVisible(Control control)
		{
			if (control == null)
			{
				return false;
			}

			if (GetStateMethod != null && GetStateMethod.Invoke(control, new object[] { STATE_VISIBLE }) is bool selfVisible)
			{
				return selfVisible;
			}

			return control.Visible;
		}

		public static IntPtr PackScreenPoint(Point screenPoint)
		{
			int packed = ((screenPoint.Y & 0xFFFF) << 16) | (screenPoint.X & 0xFFFF);
			return (IntPtr)packed;
		}

		public static Point DecodeScreenPoint(IntPtr lParam)
		{
			long raw = lParam.ToInt64();
			int x = (short)(raw & 0xFFFF);
			int y = (short)((raw >> 16) & 0xFFFF);
			return new Point(x, y);
		}

		private void AttachChildHitTestRecursive(Control root)
		{
			if (root == null || root.IsDisposed)
			{
				return;
			}

			if (root != this && !this._childHitTestWindows.ContainsKey(root))
			{
				this._childHitTestWindows[root] = new ChildHitTestWindow(this, root);
				root.Disposed -= this.OnTrackedControlDisposed;
				root.Disposed += this.OnTrackedControlDisposed;
			}

			root.ControlAdded -= this.OnContainerControlAdded;
			root.ControlAdded += this.OnContainerControlAdded;
			root.ControlRemoved -= this.OnContainerControlRemoved;
			root.ControlRemoved += this.OnContainerControlRemoved;

			foreach (Control child in root.Controls)
			{
				this.AttachChildHitTestRecursive(child);
			}
		}

		private void DetachChildHitTestRecursive(Control root)
		{
			if (root == null)
			{
				return;
			}

			root.ControlAdded -= this.OnContainerControlAdded;
			root.ControlRemoved -= this.OnContainerControlRemoved;
			root.Disposed -= this.OnTrackedControlDisposed;

			if (this._childHitTestWindows.TryGetValue(root, out ChildHitTestWindow hook))
			{
				hook.Detach();
				this._childHitTestWindows.Remove(root);
			}

			foreach (Control child in root.Controls)
			{
				this.DetachChildHitTestRecursive(child);
			}
		}

		private void OnContainerControlAdded(object sender, ControlEventArgs e)
		{
			if (e?.Control != null)
			{
				this.AttachChildHitTestRecursive(e.Control);
			}
		}

		private void OnContainerControlRemoved(object sender, ControlEventArgs e)
		{
			if (e?.Control == null)
			{
				return;
			}

			// ActivatePage swaps pages inside _pageHost via _pageHost.Controls.Clear();
			// the 10 permanent pages in _pages live for the lifetime of MainForm.
			if (sender == this._pageHost && e.Control is UserControl page && this._pages != null && this._pages.Contains(page))
			{
				return;
			}

			this.DetachChildHitTestRecursive(e.Control);
		}

		private void OnTrackedControlDisposed(object sender, EventArgs e)
		{
			if (sender is Control control)
			{
				this.DetachChildHitTestRecursive(control);
			}
		}

		private sealed class ChildHitTestWindow : NativeWindow
		{
			private readonly MainForm _form;
			private readonly Control _control;

			public ChildHitTestWindow(MainForm form, Control control)
			{
				this._form = form;
				this._control = control;
				if (control.IsHandleCreated)
				{
					this.AssignHandle(control.Handle);
				}

				control.HandleCreated += this.OnHandleCreated;
				control.HandleDestroyed += this.OnHandleDestroyed;
			}

			public void Detach()
			{
				this._control.HandleCreated -= this.OnHandleCreated;
				this._control.HandleDestroyed -= this.OnHandleDestroyed;
				if (this.Handle != IntPtr.Zero)
				{
					this.ReleaseHandle();
				}
			}

			private void OnHandleCreated(object sender, EventArgs e)
			{
				this.AssignHandle(this._control.Handle);
			}

			private void OnHandleDestroyed(object sender, EventArgs e)
			{
				this.ReleaseHandle();
			}

			public void ProcessMessage(ref Message m)
			{
				this.WndProc(ref m);
			}

			protected override void WndProc(ref Message m)
			{
				if (m.Msg == WM_NCHITTEST && this._form != null)
				{
					Point screenPt = MainForm.DecodeScreenPoint(m.LParam);
					Point formClientPt = this._form.IsHandleCreated
						? this._form.PointToClient(screenPt)
						: screenPt;
					int hit = this._form.HitTestClientPoint(formClientPt);
					if (hit != HTCLIENT)
					{
						m.Result = (IntPtr)HTTRANSPARENT;
						return;
					}
				}

				if (this.Handle != IntPtr.Zero)
				{
					base.WndProc(ref m);
				}
				else if (m.Msg == WM_NCHITTEST)
				{
					m.Result = (IntPtr)HTCLIENT;
				}
			}
		}
	}
}
