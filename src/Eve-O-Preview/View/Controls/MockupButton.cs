using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EveOPreview.View.Controls
{
	public enum MockupButtonKind
	{
		Standard,
		Primary,
		Danger
	}

	public enum MockupButtonIcon
	{
		None,
		Trash
	}

	/// <summary>
	/// the mock-up's button (tokens.md): rounded, standard, primary or danger, normal (24 high) or small (22 high), as wide as its text and the
	/// token padding (its leading icon), or MinWidth when that is wider. Drawn as disabled (DrawnDisabled) it keeps its Enabled: it draws the
	/// disabled colours, does nothing on a click or a key, is out of the Tab order, and still gets the mouse, so its tooltip shows; a screen
	/// reader hears it as unavailable, with its AccessibleDescription (the tooltip's reason). A Button still, so the page's styling, the tests and
	/// the import menu (MainForm.HandleImportButtonClick) see the button they know; it paints itself whole, in the tokens' colours
	/// </summary>
	public sealed class MockupButton : Button
	{
		private MockupButtonKind _kind;
		private bool _small;
		private bool _drawnDisabled;
		private MockupButtonIcon _leadingIcon;
		private int _minWidth;

		public MockupButton()
		{
			this.SetStyle(
				ControlStyles.UserPaint |
				ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer |
				ControlStyles.ResizeRedraw,
				true);
			this.Margin = new Padding(0);
		}

		public MockupButtonKind Kind
		{
			get => this._kind;
			set
			{
				this._kind = value;
				this.Invalidate();
			}
		}

		/// <summary>The small button: 22 high, 8 px side padding, the small font (the page sets the font).</summary>
		public bool Small
		{
			get => this._small;
			set
			{
				this._small = value;
				this.FitSize();
			}
		}

		/// <summary>The narrowest the button is, in logical px (0: as wide as its text).</summary>
		public int MinWidth
		{
			get => this._minWidth;
			set
			{
				this._minWidth = value;
				this.FitSize();
			}
		}

		public MockupButtonIcon LeadingIcon
		{
			get => this._leadingIcon;
			set
			{
				this._leadingIcon = value;
				this.FitSize();
			}
		}

		/// <summary>Drawn in the disabled colours, with no action and out of the Tab order, but Enabled: it gets the mouse for its tooltip.</summary>
		public bool DrawnDisabled
		{
			get => this._drawnDisabled;
			set
			{
				if (this._drawnDisabled == value)
				{
					return;
				}

				this._drawnDisabled = value;
				this.TabStop = !value;
				this.SetStyle(ControlStyles.Selectable, !value);
				this.AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
				this.Invalidate();
			}
		}

		/// <summary>The size the button asks for: its text, the token padding and its icon, at the window's DPI and the button's font.</summary>
		public Size MeasureSize()
		{
			int height = UiTokens.Scaled(this, this._small ? UiTokens.SmallButtonHeight : UiTokens.ButtonHeight);
			int width = this.ContentWidth() + (2 * UiTokens.Scaled(this, this._small ? UiTokens.SmallButtonPadding : UiTokens.ButtonPadding));
			return new Size(Math.Max(width, UiTokens.Scaled(this, this._minWidth)), height);
		}

		/// <summary>The button at the size it asks for (MeasureSize): called when its text, font or DPI changes, and by the page's layout.</summary>
		public void FitSize()
		{
			Size size = this.MeasureSize();
			if (this.Size != size)
			{
				this.Size = size;
			}
		}

		private int TextWidth()
		{
			return string.IsNullOrEmpty(this.Text) ? 0 : TextRenderer.MeasureText(this.Text, this.Font, new Size(int.MaxValue, int.MaxValue),
				TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
		}

		private int ContentWidth()
		{
			int text = this.TextWidth();
			return this._leadingIcon == MockupButtonIcon.None ? text : UiTokens.Scaled(this, UiTokens.ButtonIconSize) + UiTokens.Scaled(this, UiTokens.ButtonIconGap) + text;
		}

		protected override void OnTextChanged(EventArgs e)
		{
			base.OnTextChanged(e);
			this.FitSize();
		}

		protected override void OnFontChanged(EventArgs e)
		{
			base.OnFontChanged(e);
			this.FitSize();
		}

		protected override void OnParentChanged(EventArgs e)
		{
			base.OnParentChanged(e);
			// In the window now: the window's DPI (a test's too) sizes it
			this.FitSize();
		}

		// A button drawn as disabled does nothing: no Click for the mouse, Space or Enter (they all come here), and no mnemonic
		protected override void OnClick(EventArgs e)
		{
			if (!this._drawnDisabled)
			{
				base.OnClick(e);
			}
		}

		protected override bool ProcessMnemonic(char charCode)
		{
			return !this._drawnDisabled && base.ProcessMnemonic(charCode);
		}

		protected override void OnPaintBackground(PaintEventArgs pevent)
		{
			// OnPaint paints the whole button, the corners outside its rounded frame too
		}

		protected override void OnPaint(PaintEventArgs pevent)
		{
			Graphics g = pevent.Graphics;
			MockupColors colors = UiTokens.Colors;
			(Color back, Color border, Color text) = this.Look(colors);

			using (SolidBrush outside = new SolidBrush(this.Parent?.BackColor ?? colors.CardBack))
			{
				g.FillRectangle(outside, this.ClientRectangle);
			}

			Rectangle frame = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
			if (frame.Width <= 1 || frame.Height <= 1)
			{
				return;
			}

			SmoothingMode smoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(frame, UiTokens.Scaled(this, UiTokens.ButtonRadius)))
			using (SolidBrush fill = new SolidBrush(back))
			using (Pen pen = new Pen(border, UiTokens.Hairline))
			{
				g.FillPath(fill, path);
				g.DrawPath(pen, path);
			}

			int textWidth = this.TextWidth();
			int x = (this.Width - this.ContentWidth()) / 2;
			if (this._leadingIcon == MockupButtonIcon.Trash)
			{
				int icon = UiTokens.Scaled(this, UiTokens.ButtonIconSize);
				MockupGlyphs.DrawTrash(g, new Rectangle(x, (this.Height - icon) / 2, icon, icon), text);
				x += icon + UiTokens.Scaled(this, UiTokens.ButtonIconGap);
			}

			g.SmoothingMode = smoothing;
			TextRenderer.DrawText(g, this.Text, this.Font, new Rectangle(x, 0, textWidth + 1, this.Height), text,
				TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);

			if (this.Focused && this.ShowFocusCues)
			{
				int inset = UiTokens.Scaled(this, 3);
				ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(this.ClientRectangle, -inset, -inset), text, back);
			}
		}

		private (Color Back, Color Border, Color Text) Look(MockupColors colors)
		{
			if (this._drawnDisabled || !this.Enabled)
			{
				return (colors.DisabledBack, colors.DisabledBorder, colors.DisabledText);
			}

			switch (this._kind)
			{
				case MockupButtonKind.Primary:
					return (colors.PrimaryBack, colors.PrimaryBorder, colors.PrimaryText);
				case MockupButtonKind.Danger:
					return (colors.DangerBack, colors.DangerBorder, colors.DangerText);
				default:
					return (colors.ButtonBack, colors.ButtonBorder, colors.ButtonText);
			}
		}

		protected override AccessibleObject CreateAccessibilityInstance()
		{
			return new MockupButtonAccessibleObject(this);
		}

		// Unavailable while drawn as disabled, and no default action then; the description is the button's AccessibleDescription
		private sealed class MockupButtonAccessibleObject : ButtonBaseAccessibleObject
		{
			private readonly MockupButton _owner;

			public MockupButtonAccessibleObject(MockupButton owner) : base(owner)
			{
				this._owner = owner;
			}

			public override AccessibleStates State
			{
				get
				{
					AccessibleStates state = base.State;
					return this._owner.DrawnDisabled ? (state | AccessibleStates.Unavailable) & ~AccessibleStates.Focusable : state;
				}
			}

			public override void DoDefaultAction()
			{
				if (!this._owner.DrawnDisabled)
				{
					base.DoDefaultAction();
				}
			}
		}
	}

	/// <summary>The mock-up's small line icons (a 12 x 12 grid, drawn into any square): the trash can of Delete, the keycap of an empty key box, a combo box's arrow, and a dialog's profile, warning and close glyphs.</summary>
	internal static class MockupGlyphs
	{
		private static PointF P(RectangleF r, float x, float y)
		{
			return new PointF(r.X + (x * r.Width / 12f), r.Y + (y * r.Height / 12f));
		}

		private static Pen GlyphPen(RectangleF r, Color color, float width)
		{
			return new Pen(color, Math.Max(1f, width * r.Width / 12f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
		}

		public static void DrawTrash(Graphics g, RectangleF r, Color color)
		{
			SmoothingMode smoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (Pen pen = MockupGlyphs.GlyphPen(r, color, 1.1f))
			{
				g.DrawLine(pen, P(r, 1.8f, 3f), P(r, 10.2f, 3f));
				g.DrawLines(pen, new[] { P(r, 4.2f, 3f), P(r, 4.2f, 1.9f), P(r, 4.8f, 1.3f), P(r, 7.2f, 1.3f), P(r, 7.8f, 1.9f), P(r, 7.8f, 3f) });
				g.DrawLines(pen, new[] { P(r, 2.8f, 3f), P(r, 3.3f, 10.2f), P(r, 4.1f, 10.9f), P(r, 7.9f, 10.9f), P(r, 8.7f, 10.2f), P(r, 9.2f, 3f) });
				g.DrawLine(pen, P(r, 4.9f, 5f), P(r, 4.9f, 8.8f));
				g.DrawLine(pen, P(r, 7.1f, 5f), P(r, 7.1f, 8.8f));
			}

			g.SmoothingMode = smoothing;
		}

		public static void DrawKeycap(Graphics g, RectangleF r, Color color)
		{
			SmoothingMode smoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (Pen pen = MockupGlyphs.GlyphPen(r, color, 1.1f))
			{
				PointF topLeft = P(r, 1f, 2f);
				PointF bottomRight = P(r, 11f, 10f);
				Rectangle cap = Rectangle.Round(RectangleF.FromLTRB(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y));
				using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(cap, Math.Max(1, (int)Math.Round(1.4f * r.Width / 12f))))
				{
					g.DrawPath(pen, path);
				}

				g.DrawLine(pen, P(r, 3f, 4.6f), P(r, 4.2f, 4.6f));
				g.DrawLine(pen, P(r, 5.4f, 4.6f), P(r, 6.6f, 4.6f));
				g.DrawLine(pen, P(r, 7.8f, 4.6f), P(r, 9f, 4.6f));
				g.DrawLine(pen, P(r, 3.6f, 7.4f), P(r, 8.4f, 7.4f));
			}

			g.SmoothingMode = smoothing;
		}

		// A mock-up dialog's profile glyph (the mock-up's i-prof): the outline of a folder tab
		public static void DrawProfile(Graphics g, RectangleF r, Color color)
		{
			SmoothingMode smoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (Pen pen = MockupGlyphs.GlyphPen(r, color, 1.2f))
			{
				g.DrawPolygon(pen, new[] { P(r, 0.8f, 2f), P(r, 4.7f, 2f), P(r, 6.1f, 3.6f), P(r, 11.2f, 3.6f), P(r, 11.2f, 8.9f), P(r, 9.6f, 10.5f), P(r, 0.8f, 10.5f) });
			}

			g.SmoothingMode = smoothing;
		}

		// A mock-up dialog's warning glyph (the mock-up's i-warn): a triangle with an exclamation mark
		public static void DrawWarning(Graphics g, RectangleF r, Color color)
		{
			SmoothingMode smoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (Pen pen = MockupGlyphs.GlyphPen(r, color, 1.15f))
			using (SolidBrush dot = new SolidBrush(color))
			{
				g.DrawPolygon(pen, new[] { P(r, 6f, 1.2f), P(r, 11f, 10.4f), P(r, 1f, 10.4f) });
				g.DrawLine(pen, P(r, 6f, 4.5f), P(r, 6f, 7.2f));
				float radius = 0.55f * r.Width / 12f;
				PointF centre = P(r, 6f, 8.8f);
				g.FillEllipse(dot, centre.X - radius, centre.Y - radius, 2 * radius, 2 * radius);
			}

			g.SmoothingMode = smoothing;
		}

		// A mock-up dialog's close "×": two crossing lines corner to corner of the square
		public static void DrawClose(Graphics g, RectangleF r, Color color, float width)
		{
			SmoothingMode smoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (Pen pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
			{
				g.DrawLine(pen, r.Left, r.Top, r.Right, r.Bottom);
				g.DrawLine(pen, r.Right, r.Top, r.Left, r.Bottom);
			}

			g.SmoothingMode = smoothing;
		}

		// The mock-up's "▼": a filled triangle as wide as the square, half as high, in its middle
		public static void DrawArrow(Graphics g, RectangleF r, Color color)
		{
			SmoothingMode smoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (SolidBrush brush = new SolidBrush(color))
			{
				g.FillPolygon(brush, new[] { P(r, 1f, 3.5f), P(r, 11f, 3.5f), P(r, 6f, 8.5f) });
			}

			g.SmoothingMode = smoothing;
		}
	}
}
