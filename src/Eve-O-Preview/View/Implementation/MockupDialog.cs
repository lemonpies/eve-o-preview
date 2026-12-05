using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using EveOPreview.Services.Interop;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	/// <summary>The square at the left of a mock-up dialog's title bar: the profile glyph on the primary square, or the warning glyph on the danger square.</summary>
	public enum MockupDialogIcon
	{
		Profile,
		Warning
	}

	/// <summary>
	/// the borderless dialog of the mock-up (rule 6, 05-profiles.md "Dialogs"): 368 wide, the window's radius with DWM's round corners on
	/// Windows 11 and a 1 px border in the dialog border colour, its own 32 px title bar (the icon square, the bold title and a close x; the
	/// bar drags the window), a body with 10 px padding and 8 px gaps, and a 34 px footer with its buttons on the right, 6 apart. A DialogBase,
	/// so ShowModalDialog, RunPopup, the test seams and the window registry treat it as every dialog; Esc and the close x answer as the cancel
	/// button (Cancel or No), Enter as the accept button, Alt+F4 closes. It is opt-in (MainForm.BuildMockupTextInputDialog and
	/// BuildMockupConfirmDialog), and only a page rebuilt from a mock-up asks for it (Profiles). It lays itself out in device px at its own DPI
	/// (Ui.Dpi: the DPI WinForms gives it, or a test's), as the Profiles page does, and again when its DPI changes: each edge is worked out
	/// unrounded and rounded once, a hairline counted as the measured mock-up's 2/3 px
	/// </summary>
	public sealed class MockupDialog : DialogBase
	{
		private const int WM_PAINT = 0x000F;

		private readonly MockupDialogIcon _icon;
		private readonly DialogText _titleLabel;
		private readonly CloseButton _closeButton;
		private readonly Panel _buttonHost;
		private readonly List<Control> _bodyParts = new List<Control>();
		private readonly List<MockupButton> _buttons = new List<MockupButton>();
		// The body font the dialog was made with and the DPI it was made at: a DPI change scales the font from these
		private readonly Font _madeFont;
		private readonly int _madeDpi;
		private Font _scaledFont;
		private Font _titleFont;
		private Rectangle _titleBar;
		private Rectangle _iconBounds;
		private Rectangle _body;
		private Rectangle _footer;
		private DialogResult _dismissResult = DialogResult.Cancel;

		public MockupDialog(string title, MockupDialogIcon icon)
		{
			this.BuildInDeviceUnits();
			this.FormBorderStyle = FormBorderStyle.None;
			this.Name = "MockupDialog";
			this.Text = title ?? string.Empty;
			this._icon = icon;
			this.Font = MainForm.BodyFont;
			this._madeFont = this.Font;
			this._madeDpi = Ui.Dpi(this);
			this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

			MockupColors colors = UiTokens.Colors;
			this.BackColor = colors.WindowBack;
			this.ForeColor = colors.Text;

			this._titleLabel = new DialogText(false, true)
			{
				Name = "MockupDialogTitle",
				Text = this.Text,
				BackColor = colors.TopBarBack,
				ForeColor = colors.Text
			};
			this._closeButton = new CloseButton
			{
				Name = "MockupDialogCloseButton",
				BackColor = colors.TopBarBack,
				ForeColor = colors.Muted,
				AccessibleName = Configuration.Implementation.LocalizationExtensions.GetString("MainForm.WindowMenu.Close", "Close")
			};
			this._buttonHost = new Panel { Name = "MockupDialogButtons", BackColor = colors.DialogFooterBack, Margin = new Padding(0) };
			this.Controls.Add(this._titleLabel);
			this.Controls.Add(this._closeButton);
			this.Controls.Add(this._buttonHost);
		}

		public MockupDialogIcon IconKind => this._icon;

		// The parts the dialog draws itself and the controls it lays out, in its client px (the tests compare them with the mock-up's geometry)
		internal Rectangle TitleBarBounds => this._titleBar;

		internal Rectangle IconBounds => this._iconBounds;

		internal Rectangle BodyBounds => this._body;

		internal Rectangle FooterBounds => this._footer;

		internal Label TitleLabel => this._titleLabel;

		internal Button CloseButton => this._closeButton;

		internal IReadOnlyList<Control> BodyParts => this._bodyParts;

		internal IReadOnlyList<MockupButton> FooterButtons => this._buttons;

		/// <summary>A line of the body: the dialog's message, wrapped to the body's width.</summary>
		internal Label AddBodyText(string text)
		{
			MockupColors colors = UiTokens.Colors;
			DialogText label = new DialogText(true, false)
			{
				Name = "PromptMessageLabel",
				Text = text ?? string.Empty,
				BackColor = colors.WindowBack,
				ForeColor = colors.FormLabel
			};
			this._bodyParts.Add(label);
			this.Controls.Add(label);
			return label;
		}

		/// <summary>The body's text box (22 high, the body's width) holding a value; the placeholder shows while it is empty.</summary>
		internal TextBox AddBodyTextBox(string value, string placeholder)
		{
			TextBoxFrame frame = new TextBoxFrame(value, placeholder) { Name = "PromptTextBoxFrame" };
			this._bodyParts.Add(frame);
			this.Controls.Add(frame);
			return frame.TextBox;
		}

		/// <summary>A footer button, after the ones added before it (the footer's buttons stand on its right, in the order they were added).</summary>
		internal MockupButton AddFooterButton(string name, string text, DialogResult result, MockupButtonKind kind, int minWidth)
		{
			MockupColors colors = UiTokens.Colors;
			MockupButton button = new MockupButton { Name = name, Text = text, DialogResult = result, Kind = kind, MinWidth = minWidth };
			(button.BackColor, button.ForeColor) = kind switch
			{
				MockupButtonKind.Primary => (colors.PrimaryBack, colors.PrimaryText),
				MockupButtonKind.Danger => (colors.DangerBack, colors.DangerText),
				_ => (colors.ButtonBack, colors.ButtonText)
			};
			this._buttons.Add(button);
			this._buttonHost.Controls.Add(button);
			return button;
		}

		/// <summary>Enter presses accept, Esc and the close x answer as cancel; the layout is made at the dialog's DPI.</summary>
		internal void Finish(MockupButton accept, MockupButton cancel)
		{
			this.AcceptButton = accept;
			this.CancelButton = cancel;
			this._dismissResult = cancel?.DialogResult ?? DialogResult.Cancel;
			this._closeButton.DialogResult = this._dismissResult;
			this.ResumeLayout(false);
			this.LayoutMockup();
			this.PerformLayout();
		}

		/// <summary>Places every part at the dialog's DPI (Ui.Dpi) and font, and sizes the window to them.</summary>
		internal void LayoutMockup()
		{
			float S(float logical) => UiTokens.ScaledF(this, logical);
			static Rectangle Edges(float left, float top, float right, float bottom)
			{
				return Rectangle.FromLTRB(Round(left), Round(top), Round(right), Round(bottom));
			}

			float hairline = S(UiTokens.LayoutHairline);
			int width = UiTokens.Scaled(this, UiTokens.DialogWidth);
			float right = width - hairline;

			// The title bar: 32 high, its line at the bottom; the icon, the title and the close x are centred in the room above the line
			float barBottom = hairline + S(UiTokens.DialogTitleBarHeight);
			float barMiddle = (hairline + (barBottom - hairline)) / 2f;
			this._titleBar = Edges(hairline, hairline, right, barBottom);
			float iconLeft = hairline + S(UiTokens.DialogBarPadding);
			float icon = S(UiTokens.DialogIconSize);
			this._iconBounds = Edges(iconLeft, barMiddle - (icon / 2f), iconLeft + icon, barMiddle + (icon / 2f));

			Font titleFont = new Font(this.Font, FontStyle.Bold);
			this._titleLabel.Font = titleFont;
			this._titleFont?.Dispose();
			this._titleFont = titleFont;

			float closeWidth = S(UiTokens.DialogCloseWidth);
			float closeHeight = S(UiTokens.DialogCloseHeight);
			float closeLeft = right - S(UiTokens.DialogBarPadding) - closeWidth;
			this._closeButton.Bounds = Edges(closeLeft, barMiddle - (closeHeight / 2f), closeLeft + closeWidth, barMiddle + (closeHeight / 2f));

			float titleLeft = iconLeft + icon + S(UiTokens.DialogTitleGap);
			float titleHeight = Math.Max(S(UiTokens.BodyLine), DialogText.LineHeight(titleFont));
			float titleRight = Math.Min(titleLeft + DialogText.TextWidth(this._titleLabel.Text, titleFont), closeLeft - S(UiTokens.HeaderGap));
			this._titleLabel.Bounds = Edges(titleLeft, barMiddle - (titleHeight / 2f), titleRight, barMiddle + (titleHeight / 2f));

			// The body: 10 px padding, its parts one under the other, 8 apart
			float bodyLeft = hairline + S(UiTokens.DialogPadding);
			float bodyRight = right - S(UiTokens.DialogPadding);
			float y = barBottom + S(UiTokens.DialogPadding);
			for (int i = 0; i < this._bodyParts.Count; i++)
			{
				Control part = this._bodyParts[i];
				if (i > 0)
				{
					y += S(UiTokens.DialogGap);
				}

				float height = (part is DialogText text) ? text.LinesAt(Round(bodyRight) - Round(bodyLeft)) * S(UiTokens.DialogMessageLine) : S(UiTokens.TextBoxHeight);
				part.Bounds = Edges(bodyLeft, y, bodyRight, y + height);
				y += height;
			}

			float bodyBottom = y + S(UiTokens.DialogPadding);
			this._body = Edges(hairline, barBottom, right, bodyBottom);

			// The footer: 34 high, its line at the top; the buttons are centred in the room below the line, on the right, 6 apart
			float footerBottom = bodyBottom + S(UiTokens.DialogFooterHeight);
			this._footer = Edges(hairline, bodyBottom, right, footerBottom);
			float buttonHeight = S(UiTokens.ButtonHeight);
			float buttonTop = bodyBottom + hairline + ((footerBottom - bodyBottom - hairline - buttonHeight) / 2f);
			float edge = right - S(UiTokens.DialogBarPadding);
			Rectangle[] placed = new Rectangle[this._buttons.Count];
			for (int i = this._buttons.Count - 1; i >= 0; i--)
			{
				MockupButton button = this._buttons[i];
				button.FitSize();
				placed[i] = Edges(edge - button.Width, buttonTop, edge, buttonTop + buttonHeight);
				edge -= button.Width + S(UiTokens.DialogButtonGap);
			}

			Rectangle host = placed.Length == 0 ? Rectangle.Empty : placed[0];
			foreach (Rectangle at in placed)
			{
				host = Rectangle.Union(host, at);
			}

			this._buttonHost.Bounds = host;
			for (int i = 0; i < placed.Length; i++)
			{
				this._buttons[i].Bounds = new Rectangle(placed[i].X - host.X, placed[i].Y - host.Y, placed[i].Width, placed[i].Height);
			}

			this.ClientSize = new Size(width, Round(footerBottom + hairline));
			this.Invalidate();
		}

		private static int Round(float value)
		{
			return (int)Math.Round(value, MidpointRounding.AwayFromZero);
		}

		// The title bar drags the window: a point on it that the window answers as its client area is its caption (the title passes the test on
		// to the window; the close x is a window of its own)
		internal int HitTestAt(Point client, int answer)
		{
			return (answer == MainForm.HTCLIENT) && this._titleBar.Contains(client) ? MainForm.HTCAPTION : answer;
		}

		protected override void WndProc(ref Message m)
		{
			base.WndProc(ref m);
			if (m.Msg == MainForm.WM_NCHITTEST)
			{
				long packed = m.LParam.ToInt64();
				Point screen = new Point(unchecked((short)(packed & 0xFFFF)), unchecked((short)((packed >> 16) & 0xFFFF)));
				m.Result = (IntPtr)this.HitTestAt(this.PointToClient(screen), m.Result.ToInt32());
			}
		}

		// Alt+F4 closes as the close x does: the borderless window has no system menu to do it
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if (keyData == (Keys.Alt | Keys.F4))
			{
				this.DialogResult = this._dismissResult;
				return true;
			}

			return base.ProcessCmdKey(ref msg, keyData);
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);

			// Windows 11's round corners on the borderless window, as the settings window asks for its own (MainForm.Chrome.cs), and no system
			// border: the dialog draws its own. On EVE-O's own window only
			int round = DwmNativeMethods.DWMWCP_ROUND;
			int noBorder = DwmNativeMethods.DWMWA_COLOR_NONE;
			try
			{
				DwmNativeMethods.DwmSetWindowAttribute(this.Handle, DwmNativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
				DwmNativeMethods.DwmSetWindowAttribute(this.Handle, DwmNativeMethods.DWMWA_BORDER_COLOR, ref noBorder, sizeof(int));
			}
			catch
			{
				// As DialogBase.ApplyCaptionTheme: DwmNativeMethods.Sim throws when no simulated desktop is active in unit tests, and dwmapi.dll is
				// missing off Windows (Windows 10 and Wine ignore both attributes)
			}
		}

		// A move to a monitor of another scale: the body font scaled from the one the dialog was made with, and the layout again at the new DPI
		protected override void OnDpiChanged(DpiChangedEventArgs e)
		{
			base.OnDpiChanged(e);
			Font scaled = new Font(this._madeFont.FontFamily, this._madeFont.Size * e.DeviceDpiNew / this._madeDpi, this._madeFont.Style, this._madeFont.Unit);
			this.Font = scaled;
			this._scaledFont?.Dispose();
			this._scaledFont = scaled;
			this.LayoutMockup();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			Graphics g = e.Graphics;
			MockupColors colors = UiTokens.Colors;
			Rectangle frame = new Rectangle(0, 0, this.ClientSize.Width - 1, this.ClientSize.Height - 1);
			if (frame.Width <= 2 || frame.Height <= 2)
			{
				return;
			}

			int line = UiTokens.Hairline;
			SmoothingMode smoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (GraphicsPath outline = CardControl.CreateRoundedRectanglePath(frame, UiTokens.Scaled(this, UiTokens.WindowRadius)))
			{
				// The bands stay inside the rounded frame
				Region clip = g.Clip;
				g.SetClip(outline, CombineMode.Intersect);
				using (SolidBrush bar = new SolidBrush(colors.TopBarBack))
				using (SolidBrush barLine = new SolidBrush(colors.Separator))
				using (SolidBrush footer = new SolidBrush(colors.DialogFooterBack))
				using (SolidBrush footerLine = new SolidBrush(colors.DialogFooterLine))
				{
					g.FillRectangle(bar, Rectangle.FromLTRB(0, 0, this.ClientSize.Width, this._titleBar.Bottom));
					g.FillRectangle(barLine, Rectangle.FromLTRB(0, this._titleBar.Bottom - line, this.ClientSize.Width, this._titleBar.Bottom));
					g.FillRectangle(footer, Rectangle.FromLTRB(0, this._footer.Top, this.ClientSize.Width, this.ClientSize.Height));
					g.FillRectangle(footerLine, Rectangle.FromLTRB(0, this._footer.Top, this.ClientSize.Width, this._footer.Top + line));
				}

				g.Clip = clip;
				clip.Dispose();
				this.PaintIcon(g, colors);

				using (Pen border = new Pen(colors.DialogBorder, line))
				{
					g.DrawPath(border, outline);
				}
			}

			g.SmoothingMode = smoothing;
		}

		// The 16 px square: the profile glyph on the primary square, or the warning glyph on the danger square
		private void PaintIcon(Graphics g, MockupColors colors)
		{
			Rectangle square = new Rectangle(this._iconBounds.X, this._iconBounds.Y, this._iconBounds.Width - 1, this._iconBounds.Height - 1);
			if (square.Width <= 2 || square.Height <= 2)
			{
				return;
			}

			bool warning = this._icon == MockupDialogIcon.Warning;
			using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(square, UiTokens.Scaled(this, UiTokens.CellRadius)))
			using (SolidBrush fill = new SolidBrush(warning ? colors.DangerBack : colors.PrimaryBack))
			using (Pen pen = new Pen(warning ? colors.DangerBorder : colors.PrimaryBorder, UiTokens.Hairline))
			{
				g.FillPath(fill, path);
				g.DrawPath(pen, path);
			}

			float glyph = UiTokens.ScaledF(this, UiTokens.DialogGlyphSize);
			RectangleF area = new RectangleF(this._iconBounds.X + ((this._iconBounds.Width - glyph) / 2f), this._iconBounds.Y + ((this._iconBounds.Height - glyph) / 2f), glyph, glyph);
			if (warning)
			{
				MockupGlyphs.DrawWarning(g, area, colors.WarningGlyph);
			}
			else
			{
				MockupGlyphs.DrawProfile(g, area, colors.CardTitle);
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._titleFont?.Dispose();
				this._titleFont = null;
				this._scaledFont?.Dispose();
				this._scaledFont = null;
			}

			base.Dispose(disposing);
		}

		/// <summary>A text of the dialog in its own colours: the title (one line, passing the mouse on to the title bar) or the message (wrapped).</summary>
		internal sealed class DialogText : Label
		{
			private readonly bool _wraps;
			private readonly bool _passesHitTest;

			public DialogText(bool wraps, bool passesHitTest)
			{
				this._wraps = wraps;
				this._passesHitTest = passesHitTest;
				this.AutoSize = false;
				this.Margin = new Padding(0);
				this.Padding = new Padding(0);
				this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
			}

			/// <summary>The height of one line of a font, as Windows draws it.</summary>
			public static float LineHeight(Font font)
			{
				return TextRenderer.MeasureText("Xg", font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Height;
			}

			/// <summary>The width of a text on one line, as Windows draws it.</summary>
			public static float TextWidth(string text, Font font)
			{
				return string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue),
					TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
			}

			/// <summary>The lines the text takes at a width (1 for the title).</summary>
			public int LinesAt(int width)
			{
				if (!this._wraps || string.IsNullOrEmpty(this.Text))
				{
					return 1;
				}

				Size size = TextRenderer.MeasureText(this.Text, this.Font, new Size(Math.Max(1, width), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
				return Math.Max(1, (int)Math.Round(size.Height / (double)Math.Max(1, this.Font.Height), MidpointRounding.AwayFromZero));
			}

			protected override void OnPaintBackground(PaintEventArgs pevent)
			{
				using (SolidBrush back = new SolidBrush(this.BackColor))
				{
					pevent.Graphics.FillRectangle(back, this.ClientRectangle);
				}
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.Left
					| (this._wraps ? TextFormatFlags.WordBreak | TextFormatFlags.Top : TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
				TextRenderer.DrawText(e.Graphics, this.Text, this.Font, this.ClientRectangle, this.ForeColor, flags);
			}

			// The title is part of the title bar: the window answers the mouse there, so the bar drags the window (MockupDialog.HitTestAt)
			protected override void WndProc(ref Message m)
			{
				if (this._passesHitTest && m.Msg == MainForm.WM_NCHITTEST)
				{
					m.Result = (IntPtr)MainForm.HTTRANSPARENT;
					return;
				}

				base.WndProc(ref m);
			}
		}

		/// <summary>The title bar's close x (24 x 22): it answers as the dialog's cancel button. Out of the Tab order, as the settings window's own.</summary>
		internal sealed class CloseButton : Button
		{
			public CloseButton()
			{
				this.TabStop = false;
				this.Margin = new Padding(0);
				this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
			}

			protected override void OnPaintBackground(PaintEventArgs pevent)
			{
				// OnPaint paints the whole button
			}

			protected override void OnPaint(PaintEventArgs pevent)
			{
				using (SolidBrush back = new SolidBrush(this.BackColor))
				{
					pevent.Graphics.FillRectangle(back, this.ClientRectangle);
				}

				float side = UiTokens.ScaledF(this, UiTokens.DialogCloseGlyph);
				RectangleF glyph = new RectangleF((this.Width - side) / 2f, (this.Height - side) / 2f, side, side);
				MockupGlyphs.DrawClose(pevent.Graphics, glyph, this.ForeColor, Math.Max(1f, UiTokens.ScaledF(this, 1.2f)));
			}
		}

		/// <summary>The body's text box: 22 high and rounded, in the input colours, a borderless system text box inside it 7 px in from the left.</summary>
		internal sealed class TextBoxFrame : Control
		{
			public TextBoxFrame(string value, string placeholder)
			{
				MockupColors colors = UiTokens.Colors;
				this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
				this.TabStop = false;
				this.BackColor = colors.InputBack;
				this.ForeColor = colors.Text;
				this.TextBox = new PlaceholderTextBox
				{
					Name = "PromptTextBox",
					BorderStyle = BorderStyle.None,
					BackColor = colors.InputBack,
					ForeColor = colors.Text,
					Placeholder = placeholder ?? string.Empty,
					PlaceholderColor = colors.Placeholder,
					Text = value ?? string.Empty
				};
				if (!string.IsNullOrEmpty(placeholder))
				{
					// A box with no prompt line above it is named by its placeholder for a screen reader
					this.TextBox.AccessibleName = placeholder;
				}

				this.Controls.Add(this.TextBox);
			}

			public PlaceholderTextBox TextBox { get; }

			protected override void OnLayout(LayoutEventArgs levent)
			{
				base.OnLayout(levent);
				int left = UiTokens.Scaled(this, UiTokens.InputPaddingLeft);
				int height = this.TextBox.Height;
				this.TextBox.Bounds = new Rectangle(left, Math.Max(0, (this.Height - height) / 2), Math.Max(1, this.Width - (2 * left)), height);
			}

			// A click on the box's padding types into it
			protected override void OnMouseDown(MouseEventArgs e)
			{
				base.OnMouseDown(e);
				this.TextBox.Focus();
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				MockupColors colors = UiTokens.Colors;
				Graphics g = e.Graphics;
				using (SolidBrush outside = new SolidBrush(this.Parent?.BackColor ?? colors.WindowBack))
				{
					g.FillRectangle(outside, this.ClientRectangle);
				}

				Rectangle frame = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
				if (frame.Width <= 2 || frame.Height <= 2)
				{
					return;
				}

				SmoothingMode smoothing = g.SmoothingMode;
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(frame, UiTokens.Scaled(this, UiTokens.InputRadius)))
				using (SolidBrush back = new SolidBrush(colors.InputBack))
				using (Pen border = new Pen(colors.InputBorder, UiTokens.Hairline))
				{
					g.FillPath(back, path);
					g.DrawPath(border, path);
				}

				g.SmoothingMode = smoothing;
			}
		}

		/// <summary>A borderless text box that shows its placeholder, in the mock-up's placeholder colour, while it is empty (the system's own placeholder is grey text of the system's).</summary>
		internal sealed class PlaceholderTextBox : TextBox
		{
			public string Placeholder { get; set; } = string.Empty;

			public Color PlaceholderColor { get; set; }

			protected override void OnTextChanged(EventArgs e)
			{
				base.OnTextChanged(e);
				this.Invalidate();
			}

			protected override void WndProc(ref Message m)
			{
				base.WndProc(ref m);
				if (m.Msg == WM_PAINT && this.TextLength == 0 && !string.IsNullOrEmpty(this.Placeholder))
				{
					using (Graphics g = this.CreateGraphics())
					{
						TextRenderer.DrawText(g, this.Placeholder, this.Font, this.ClientRectangle, this.PlaceholderColor, this.BackColor,
							TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
					}
				}
			}
		}
	}
}
