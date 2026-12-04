using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Controls
{
	/// <summary>One profile of the Profiles page's list: its name, its icon's swatch colour, its second line (its hotkey) and whether it is the active one.</summary>
	public sealed class ProfileListRow
	{
		public ProfileListRow(string name, Color swatch, string subText, bool active)
		{
			this.Name = name;
			this.Swatch = swatch;
			this.SubText = subText;
			this.Active = active;
		}

		public string Name { get; }
		public Color Swatch { get; }
		public string SubText { get; }
		public bool Active { get; }
	}

	/// <summary>
	/// the Profiles page's list (05-profiles.md, "The profile list"): two lines a row (the profile's name in bold, its hotkey under it), the swatch
	/// of its icon's colour, the Active pill on the active row, every second row a shade lighter, the selected row in the selection colour with its
	/// 3 px bar. It may have no selection. Up and Down select, Enter and a double click activate (ActivateRequested). The page makes it as high as
	/// its rows need, up to the room it has; past that the rows scroll inside it (the wheel, the keys, or the thin bar it draws over the rows'
	/// right padding). The bounds of each part of a row are public (RowBounds, SwatchBounds...): the painting uses them, and the page's geometry
	/// test reads them
	/// </summary>
	public sealed class ProfileListControl : Control
	{
		private readonly List<ProfileListRow> _rows = new List<ProfileListRow>();
		private int _selected = -1;
		private float _scroll;
		private int _dragStartY = -1;
		private float _dragStartScroll;
		private string _pillText = "Active";
		private Font _nameFont;
		private Font _subFont;
		private Font _pillFont;

		public ProfileListControl()
		{
			this.SetStyle(
				ControlStyles.UserPaint |
				ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer |
				ControlStyles.ResizeRedraw |
				ControlStyles.Selectable,
				true);
			this.TabStop = true;
			this.AccessibleRole = AccessibleRole.List;
		}

		/// <summary>Raised when the selected profile changes (another one, or none).</summary>
		public event EventHandler SelectedIndexChanged;

		/// <summary>Enter or a double click on a row: the profile to activate.</summary>
		public Action<string> ActivateRequested { get; set; }

		/// <summary>The names of the profiles, in the list's order.</summary>
		public IReadOnlyList<string> Items => this._rows.Select(row => row.Name).ToList();

		public IReadOnlyList<ProfileListRow> Rows => this._rows;

		/// <summary>The text of the Active pill, in the window's language.</summary>
		public string PillText
		{
			get => this._pillText;
			set
			{
				this._pillText = value ?? string.Empty;
				this.Invalidate();
			}
		}

		/// <summary>The selected row, or -1 for none.</summary>
		public int SelectedIndex
		{
			get => this._selected;
			set
			{
				int index = (value >= 0 && value < this._rows.Count) ? value : -1;
				if (index == this._selected)
				{
					return;
				}

				this._selected = index;
				this.EnsureVisible(index);
				this.Invalidate();
				if (index >= 0)
				{
					this.AccessibilityNotifyClients(AccessibleEvents.Selection, index);
					this.AccessibilityNotifyClients(AccessibleEvents.Focus, index);
				}

				this.SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		/// <summary>The selected profile's name (null for none); set with a name, or null for none.</summary>
		public object SelectedItem
		{
			get => this._selected >= 0 ? this._rows[this._selected].Name : null;
			set => this.SelectedIndex = this.IndexOf(value?.ToString());
		}

		public int IndexOf(string name)
		{
			return string.IsNullOrEmpty(name) ? -1 : this._rows.FindIndex(row => string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>The profiles again. The selection stays on the same profile when it is still there, and is gone (SelectedIndexChanged) when it isn't.</summary>
		public void SetRows(IEnumerable<ProfileListRow> rows)
		{
			string selected = this.SelectedItem as string;
			this._rows.Clear();
			this._rows.AddRange(rows);
			int index = this.IndexOf(selected);
			bool gone = (selected != null) && (index < 0);
			this._selected = index;
			this._scroll = this.ClampScroll(this._scroll);
			this.Invalidate();
			this.AccessibilityNotifyClients(AccessibleEvents.Reorder, -1);
			if (gone)
			{
				this.SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		// --- Geometry, in the list's own device px ---
		private float S(float logical) => UiTokens.ScaledF(this, logical);

		private float Line => this.S(UiTokens.LayoutHairline);

		private float RowHeight => this.S(UiTokens.ProfileRowHeight);

		/// <summary>The height the list needs for all its rows and its frame (the page gives it at least the list's minimum, and at most its room).</summary>
		public float NaturalHeight => (2 * this.Line) + (this._rows.Count * this.RowHeight);

		private float ViewHeight => Math.Max(0f, this.Height - (2 * this.Line));

		private float MaxScroll => Math.Max(0f, (this._rows.Count * this.RowHeight) - this.ViewHeight);

		private float ClampScroll(float scroll) => Math.Max(0f, Math.Min(this.MaxScroll, scroll));

		private static int Edge(float value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

		private static Rectangle Edges(float left, float top, float right, float bottom)
		{
			return Rectangle.FromLTRB(Edge(left), Edge(top), Edge(right), Edge(bottom));
		}

		private RectangleF RowF(int index)
		{
			float top = this.Line + (index * this.RowHeight) - this._scroll;
			return RectangleF.FromLTRB(this.Line, top, this.Width - this.Line, top + this.RowHeight);
		}

		/// <summary>A row, its line underneath included.</summary>
		public Rectangle RowBounds(int index)
		{
			RectangleF row = this.RowF(index);
			return Edges(row.Left, row.Top, row.Right, row.Bottom);
		}

		public Rectangle SwatchBounds(int index)
		{
			RectangleF row = this.RowF(index);
			float size = this.S(UiTokens.ProfileSwatchSize);
			float x = row.Left + this.S(UiTokens.ProfileRowPaddingLeft);
			float y = row.Top + ((row.Height - this.Line - size) / 2);
			return Edges(x, y, x + size, y + size);
		}

		private float TextLeft(RectangleF row)
		{
			return row.Left + this.S(UiTokens.ProfileRowPaddingLeft) + this.S(UiTokens.ProfileSwatchSize) + this.S(UiTokens.ProfileRowTextGap);
		}

		private float TextRight(int index, RectangleF row)
		{
			float right = row.Right - this.S(UiTokens.ProfileRowPaddingRight);
			return this._rows[index].Active ? right - this.PillWidth() - this.S(UiTokens.ProfileRowTextGap) : right;
		}

		public Rectangle NameBounds(int index)
		{
			RectangleF row = this.RowF(index);
			float top = row.Top + this.S(UiTokens.ProfileRowPaddingTop);
			return Edges(this.TextLeft(row), top, this.TextRight(index, row), top + this.S(UiTokens.BodyLine));
		}

		public Rectangle SubBounds(int index)
		{
			RectangleF row = this.RowF(index);
			float top = row.Top + this.S(UiTokens.ProfileRowPaddingTop) + this.S(UiTokens.BodyLine) + this.S(UiTokens.ProfileRowLineGap);
			return Edges(this.TextLeft(row), top, this.TextRight(index, row), top + this.S(UiTokens.SmallLine));
		}

		/// <summary>The selected row's bar (any row's place for it).</summary>
		public Rectangle BarBounds(int index)
		{
			RectangleF row = this.RowF(index);
			float x = row.Left + this.S(UiTokens.RowBarLeft);
			return Edges(x, row.Top + this.S(UiTokens.RowBarInset), x + this.S(UiTokens.RowBarWidth), row.Bottom - this.Line - this.S(UiTokens.RowBarInset));
		}

		/// <summary>The Active pill of a row (where it stands on the active row).</summary>
		public Rectangle PillBounds(int index)
		{
			RectangleF row = this.RowF(index);
			float right = row.Right - this.S(UiTokens.ProfileRowPaddingRight);
			float height = this.S(UiTokens.PillHeight);
			float top = row.Top + ((row.Height - this.Line - height) / 2);
			return Edges(right - this.PillWidth(), top, right, top + height);
		}

		private float PillWidth()
		{
			return ProfileListControl.PillWidth(this, this.PillFont, this._pillText);
		}

		/// <summary>The width of an Active pill with this text: its padding, its dot and the gap, the text, and its two lines.</summary>
		internal static float PillWidth(Control owner, Font font, string text)
		{
			int textWidth = string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue),
				TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
			return (2 * UiTokens.ScaledF(owner, UiTokens.PillPadding)) + UiTokens.ScaledF(owner, UiTokens.PillDot) + UiTokens.ScaledF(owner, UiTokens.PillGap)
				+ textWidth + (2 * UiTokens.ScaledF(owner, UiTokens.LayoutHairline));
		}

		/// <summary>Draws an Active pill (the list's and the settings card's): its rounded frame, the dot and the text.</summary>
		internal static void DrawPill(Graphics g, Control owner, Rectangle bounds, Font font, string text)
		{
			MockupColors colors = UiTokens.Colors;
			SmoothingMode smoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			Rectangle frame = new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
			int radius = Math.Min(UiTokens.Scaled(owner, UiTokens.PillRadius), frame.Height / 2);
			using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(frame, Math.Max(1, radius)))
			using (SolidBrush fill = new SolidBrush(colors.PillBack))
			using (Pen border = new Pen(colors.PillBorder, UiTokens.Hairline))
			{
				g.FillPath(fill, path);
				g.DrawPath(border, path);
			}

			float dot = UiTokens.ScaledF(owner, UiTokens.PillDot);
			float dotLeft = bounds.X + UiTokens.ScaledF(owner, UiTokens.LayoutHairline) + UiTokens.ScaledF(owner, UiTokens.PillPadding);
			using (SolidBrush dotBrush = new SolidBrush(colors.PillDot))
			{
				g.FillEllipse(dotBrush, dotLeft, bounds.Y + ((bounds.Height - dot) / 2), dot, dot);
			}

			g.SmoothingMode = smoothing;
			int textLeft = Edge(dotLeft + dot + UiTokens.ScaledF(owner, UiTokens.PillGap));
			TextRenderer.DrawText(g, text, font, new Rectangle(textLeft, bounds.Y, Math.Max(1, bounds.Right - textLeft), bounds.Height), colors.PillText,
				TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
		}

		// --- Fonts: the name in bold, the second line and the pill smaller; all made from the list's own font, so they follow its DPI ---
		private Font NameFont => this._nameFont ??= UiTokens.FontLike(this.Font, UiTokens.BodyFontPt, UiTokens.BodyFontPt, FontStyle.Bold);

		private Font SubFont => this._subFont ??= UiTokens.FontLike(this.Font, UiTokens.BodyFontPt, UiTokens.SmallFontPt, FontStyle.Regular);

		private Font PillFont => this._pillFont ??= UiTokens.FontLike(this.Font, UiTokens.BodyFontPt, UiTokens.PillFontPt, FontStyle.Regular);

		private void DropFonts()
		{
			this._nameFont?.Dispose();
			this._subFont?.Dispose();
			this._pillFont?.Dispose();
			this._nameFont = null;
			this._subFont = null;
			this._pillFont = null;
		}

		protected override void OnFontChanged(EventArgs e)
		{
			this.DropFonts();
			base.OnFontChanged(e);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this.DropFonts();
			}

			base.Dispose(disposing);
		}

		// --- Painting ---
		protected override void OnPaintBackground(PaintEventArgs pevent)
		{
			// OnPaint paints the whole list, the corners outside its rounded frame too
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			MockupColors colors = UiTokens.Colors;
			using (SolidBrush outside = new SolidBrush(this.Parent?.BackColor ?? colors.CardBack))
			{
				g.FillRectangle(outside, this.ClientRectangle);
			}

			Rectangle frame = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
			if (frame.Width <= 2 || frame.Height <= 2)
			{
				return;
			}

			SmoothingMode smoothing = g.SmoothingMode;
			using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(frame, UiTokens.Scaled(this, UiTokens.BoxRadius)))
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (SolidBrush back = new SolidBrush(colors.ListBack))
				{
					g.FillPath(back, path);
				}

				GraphicsState state = g.Save();
				using (Region inside = new Region(path))
				{
					g.SetClip(inside, CombineMode.Intersect);
					g.IntersectClip(Rectangle.Inflate(this.ClientRectangle, -UiTokens.Hairline, -UiTokens.Hairline));
					g.SmoothingMode = smoothing;
					for (int i = 0; i < this._rows.Count; i++)
					{
						Rectangle row = this.RowBounds(i);
						if (row.Bottom >= 0 && row.Top <= this.Height)
						{
							this.PaintRow(g, i, row, colors);
						}
					}

					this.PaintScrollBar(g, colors);
				}

				g.Restore(state);
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (Pen border = new Pen(colors.ListBorder, UiTokens.Hairline))
				{
					g.DrawPath(border, path);
				}
			}

			g.SmoothingMode = smoothing;
			if (this.Focused && this.ShowFocusCues && this._rows.Count > 0)
			{
				Rectangle row = this.RowBounds(Math.Max(0, this._selected));
				int inset = UiTokens.Scaled(this, 2);
				ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(new Rectangle(row.X, row.Y, row.Width, row.Height - 1), -inset, -inset));
			}
		}

		private void PaintRow(Graphics g, int index, Rectangle row, MockupColors colors)
		{
			ProfileListRow profile = this._rows[index];
			bool selected = index == this._selected;
			Color back = selected ? colors.RowSelectedBack : ((index % 2) == 1 ? colors.RowAlternate : colors.RowBack);
			using (SolidBrush fill = new SolidBrush(back))
			{
				g.FillRectangle(fill, row.X, row.Y, row.Width, Math.Max(0, row.Height - UiTokens.Hairline));
			}

			using (SolidBrush line = new SolidBrush(colors.RowLine))
			{
				g.FillRectangle(line, row.X, row.Bottom - UiTokens.Hairline, row.Width, UiTokens.Hairline);
			}

			SmoothingMode smoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			if (selected)
			{
				Rectangle bar = this.BarBounds(index);
				using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(bar, Math.Max(1, Math.Min(UiTokens.Scaled(this, UiTokens.BarRadius), bar.Width / 2))))
				using (SolidBrush brush = new SolidBrush(colors.RowSelectedBar))
				{
					g.FillPath(brush, path);
				}
			}

			Rectangle swatch = this.SwatchBounds(index);
			Rectangle swatchFrame = new Rectangle(swatch.X, swatch.Y, swatch.Width - 1, swatch.Height - 1);
			using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(swatchFrame, UiTokens.Scaled(this, UiTokens.CellRadius)))
			using (SolidBrush fill = new SolidBrush(profile.Swatch))
			using (Pen border = new Pen(colors.SwatchBorder, UiTokens.Hairline))
			{
				g.FillPath(fill, path);
				g.DrawPath(border, path);
			}

			g.SmoothingMode = smoothing;
			TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis
				| TextFormatFlags.VerticalCenter | TextFormatFlags.Left;
			TextRenderer.DrawText(g, profile.Name, this.NameFont, this.NameBounds(index), colors.RowName, flags);
			TextRenderer.DrawText(g, profile.SubText, this.SubFont, this.SubBounds(index), selected ? colors.RowSelectedSub : colors.RowSub, flags);
			if (profile.Active)
			{
				ProfileListControl.DrawPill(g, this, this.PillBounds(index), this.PillFont, this._pillText);
			}
		}

		// --- Scrolling: the wheel, the keys, and the thin bar over the rows' right padding (only while the rows don't fit) ---
		private Rectangle TrackBounds()
		{
			float width = this.S(UiTokens.ListScrollBarWidth);
			float inset = this.S(UiTokens.ListScrollBarInset);
			float right = this.Width - this.Line - inset;
			return Edges(right - width, this.Line + inset, right, this.Height - this.Line - inset);
		}

		private Rectangle ThumbBounds()
		{
			Rectangle track = this.TrackBounds();
			float content = this._rows.Count * this.RowHeight;
			if (this.MaxScroll <= 0 || content <= 0)
			{
				return Rectangle.Empty;
			}

			float thumb = Math.Max(this.S(UiTokens.ProfileSwatchSize), track.Height * this.ViewHeight / content);
			float top = track.Top + ((track.Height - thumb) * this._scroll / this.MaxScroll);
			return Edges(track.Left, top, track.Right, top + thumb);
		}

		private void PaintScrollBar(Graphics g, MockupColors colors)
		{
			Rectangle thumb = this.ThumbBounds();
			if (thumb.IsEmpty)
			{
				return;
			}

			SmoothingMode smoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(new Rectangle(thumb.X, thumb.Y, thumb.Width - 1, thumb.Height - 1), Math.Max(1, thumb.Width / 2)))
			using (SolidBrush brush = new SolidBrush(colors.ButtonBorder))
			{
				g.FillPath(brush, path);
			}

			g.SmoothingMode = smoothing;
		}

		private void ScrollTo(float scroll)
		{
			float clamped = this.ClampScroll(scroll);
			if (clamped != this._scroll)
			{
				this._scroll = clamped;
				this.Invalidate();
			}
		}

		private void EnsureVisible(int index)
		{
			if (index < 0)
			{
				return;
			}

			float top = index * this.RowHeight;
			float bottom = top + this.RowHeight;
			if (top < this._scroll)
			{
				this.ScrollTo(top);
			}
			else if (bottom > this._scroll + this.ViewHeight)
			{
				this.ScrollTo(bottom - this.ViewHeight);
			}
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			this._scroll = this.ClampScroll(this._scroll);
			this.EnsureVisible(this._selected);
		}

		private int HitTest(Point point)
		{
			if (point.X < 0 || point.X >= this.Width || point.Y < this.Line || point.Y >= this.Height - this.Line)
			{
				return -1;
			}

			int index = (int)Math.Floor((point.Y - this.Line + this._scroll) / this.RowHeight);
			return (index >= 0 && index < this._rows.Count) ? index : -1;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left)
			{
				return;
			}

			this.Focus();
			Rectangle thumb = this.ThumbBounds();
			if (!thumb.IsEmpty && thumb.Contains(e.Location))
			{
				this._dragStartY = e.Y;
				this._dragStartScroll = this._scroll;
				return;
			}

			if (!thumb.IsEmpty && this.TrackBounds().Contains(e.Location))
			{
				// A click on the track pages towards it
				this.ScrollTo(this._scroll + (e.Y < thumb.Top ? -this.ViewHeight : this.ViewHeight));
				return;
			}

			int hit = this.HitTest(e.Location);
			if (hit >= 0)
			{
				this.SelectedIndex = hit;
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (this._dragStartY < 0)
			{
				return;
			}

			Rectangle track = this.TrackBounds();
			Rectangle thumb = this.ThumbBounds();
			float travel = track.Height - thumb.Height;
			if (travel > 0)
			{
				this.ScrollTo(this._dragStartScroll + ((e.Y - this._dragStartY) * this.MaxScroll / travel));
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			this._dragStartY = -1;
		}

		protected override void OnMouseDoubleClick(MouseEventArgs e)
		{
			base.OnMouseDoubleClick(e);
			int hit = this.HitTest(e.Location);
			if (e.Button == MouseButtons.Left && hit >= 0)
			{
				this.ActivateRequested?.Invoke(this._rows[hit].Name);
			}
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			this.ScrollTo(this._scroll - (e.Delta / 120f * this.RowHeight));
		}

		protected override bool IsInputKey(Keys keyData)
		{
			switch (keyData & Keys.KeyCode)
			{
				case Keys.Up:
				case Keys.Down:
				case Keys.Home:
				case Keys.End:
				case Keys.Enter:
					return (keyData & Keys.Modifiers) == Keys.None || base.IsInputKey(keyData);
				default:
					return base.IsInputKey(keyData);
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.Modifiers != Keys.None || this._rows.Count == 0)
			{
				return;
			}

			switch (e.KeyCode)
			{
				case Keys.Up:
					this.SelectedIndex = this._selected < 0 ? this._rows.Count - 1 : Math.Max(0, this._selected - 1);
					e.Handled = true;
					break;
				case Keys.Down:
					this.SelectedIndex = Math.Min(this._rows.Count - 1, this._selected + 1);
					e.Handled = true;
					break;
				case Keys.Home:
					this.SelectedIndex = 0;
					e.Handled = true;
					break;
				case Keys.End:
					this.SelectedIndex = this._rows.Count - 1;
					e.Handled = true;
					break;
				case Keys.Enter:
					if (this._selected >= 0)
					{
						this.ActivateRequested?.Invoke(this._rows[this._selected].Name);
					}

					e.Handled = true;
					break;
			}
		}

		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			this.Invalidate();
		}

		protected override void OnLostFocus(EventArgs e)
		{
			base.OnLostFocus(e);
			this.Invalidate();
		}

		// --- Accessibility: a list of its profiles, the selected one selected, the active one described by the pill's word ---
		protected override AccessibleObject CreateAccessibilityInstance()
		{
			return new ProfileListAccessibleObject(this);
		}

		private sealed class ProfileListAccessibleObject : ControlAccessibleObject
		{
			private readonly ProfileListControl _owner;

			public ProfileListAccessibleObject(ProfileListControl owner) : base(owner)
			{
				this._owner = owner;
			}

			public override AccessibleRole Role => AccessibleRole.List;

			public override int GetChildCount() => this._owner._rows.Count;

			public override AccessibleObject GetChild(int index)
			{
				return (index >= 0 && index < this._owner._rows.Count) ? new ProfileRowAccessibleObject(this._owner, index) : null;
			}
		}

		private sealed class ProfileRowAccessibleObject : AccessibleObject
		{
			private readonly ProfileListControl _owner;
			private readonly int _index;

			public ProfileRowAccessibleObject(ProfileListControl owner, int index)
			{
				this._owner = owner;
				this._index = index;
			}

			public override string Name => this._owner._rows[this._index].Name;

			public override string Value => this._owner._rows[this._index].SubText;

			public override string Description => this._owner._rows[this._index].Active ? this._owner._pillText : null;

			public override AccessibleRole Role => AccessibleRole.ListItem;

			public override AccessibleStates State
			{
				get
				{
					AccessibleStates state = AccessibleStates.Selectable | AccessibleStates.Focusable;
					if (this._index == this._owner._selected)
					{
						state |= AccessibleStates.Selected;
						if (this._owner.Focused)
						{
							state |= AccessibleStates.Focused;
						}
					}

					return state;
				}
			}

			public override Rectangle Bounds => this._owner.RectangleToScreen(this._owner.RowBounds(this._index));

			public override AccessibleObject Parent => this._owner.AccessibilityObject;

			public override void Select(AccessibleSelection flags)
			{
				if ((flags & (AccessibleSelection.TakeSelection | AccessibleSelection.AddSelection)) != 0)
				{
					this._owner.SelectedIndex = this._index;
				}
			}

			public override void DoDefaultAction()
			{
				this._owner.SelectedIndex = this._index;
			}
		}
	}

	/// <summary>the Active pill as a control of its own (the Profiles page's settings card header), drawn as the list draws its rows' pill.</summary>
	public sealed class StatusPill : Control
	{
		private Font _pillFont;

		public StatusPill()
		{
			this.SetStyle(
				ControlStyles.UserPaint |
				ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer |
				ControlStyles.ResizeRedraw,
				true);
			this.SetStyle(ControlStyles.Selectable, false);
			this.TabStop = false;
			this.AccessibleRole = AccessibleRole.StaticText;
		}

		private Font PillFont => this._pillFont ??= UiTokens.FontLike(this.Font, UiTokens.BodyFontPt, UiTokens.PillFontPt, FontStyle.Regular);

		/// <summary>The width the pill needs for its text (its height is the token's).</summary>
		public int PillWidth => (int)Math.Round(ProfileListControl.PillWidth(this, this.PillFont, this.Text), MidpointRounding.AwayFromZero);

		protected override void OnFontChanged(EventArgs e)
		{
			this._pillFont?.Dispose();
			this._pillFont = null;
			base.OnFontChanged(e);
		}

		protected override void OnTextChanged(EventArgs e)
		{
			base.OnTextChanged(e);
			this.Invalidate();
		}

		protected override void OnPaintBackground(PaintEventArgs pevent)
		{
			// OnPaint paints the whole pill, the corners outside its frame too
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			using (SolidBrush outside = new SolidBrush(this.Parent?.BackColor ?? UiTokens.Colors.CardBack))
			{
				e.Graphics.FillRectangle(outside, this.ClientRectangle);
			}

			ProfileListControl.DrawPill(e.Graphics, this, this.ClientRectangle, this.PillFont, this.Text);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._pillFont?.Dispose();
				this._pillFont = null;
			}

			base.Dispose(disposing);
		}
	}
}
