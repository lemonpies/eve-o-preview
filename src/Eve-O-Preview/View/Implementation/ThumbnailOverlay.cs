using EveOPreview.Configuration;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;
using EveOPreview.View.Implementation;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class ThumbnailOverlay : Form
	{
		#region Private fields
		// The share of an alert's lifetime its frame is held whole before its edges melt back to the corners
		private const double AlertHoldFraction = 0.20;

		private readonly Action<object, EventArgs> _areaMouseEnterAction;
		private readonly Action<object, EventArgs> _areaMouseLeaveAction;
		private readonly Action<object, MouseEventArgs> _areaMouseDownAction;
		private readonly Action<object, MouseEventArgs> _areaMouseUpAction;
		private readonly Action<object, MouseEventArgs> _areaMouseMoveAction;
		private bool _showOverlayText = true;
		private bool _showBorder = false;
		private bool _showAggression = false;
		private int _showAggressionSize = 10;
		private bool _showAlert = false;
		private int _showAlertSeconds = 10;
		private int _showAggressionSeconds = 60;
		private ZoomAnchor _showAggressionAnchor = ZoomAnchor.NW;
		private int _showAggressionBorderWidth = 1;
		private bool _showCycleGroupIndicator = false;
		private ZoomAnchor _showCycleGroupAnchor = ZoomAnchor.NE;
		private int _showCycleGroupBorderWidth = 1;
		private Color _showBorderColour = Color.White;
		private Color _showAlertColour = Color.White;
		private Color _showAggressionColour = Color.White;
		private int _showBorderWidth = 1;
		private int _showAlertWidth = 6;
		private Color _fakeBackground = Color.Red;
		private bool _showFakeBackground = false;
		private DateTime _alertTime;
		private DateTime _aggressionTime;
		private DashStyle _showBorderDashStyle = DashStyle.Solid;
		#endregion

		// Topmost for the window's creation; set by ThumbnailView.SetTopMost, which doesn't use Form.TopMost
		public bool IsTopMost { get; set; }

		// Counts the changes of anything the overlay paints (texts, marks, label settings, a mark that ran out), so the
		// view paints it again only when this moved since its last paint, not on every forced refresh. A paint itself can
		// bump it (a mark that ran out), which the next refresh then paints
		public int PaintVersion { get; private set; }

		// A mark that fades with time (an alert, the aggression dot, a marker's border, the ring of the Aggression icon) is painted
		// again as it fades
		public bool IsAnimated => this._showAlert || this._showAggression || (!this._labelOnly && (this._markerBorderOn || this.HasMarkerRing));

		// Test seams: the width of the border painted now (ActiveBorder's), and what the pipe's last calls set its alert border and its
		// aggression dot to, so a test can tell the game log's styling from the pipe's
		internal int ActiveBorderWidth => (this.ActiveBorder == BorderOwner.Marker) ? this._markerBorderWidth : this._showAlertWidth;

		internal (Color Colour, int Width, int Seconds) PipeAlertStyle => (this._showAlertColour, this._showAlertWidth, this._showAlertSeconds);

		internal (Color Colour, int Size, int Seconds) PipeAggressionStyle => (this._showAggressionColour, this._showAggressionSize, this._showAggressionSeconds);

		// What each label was last set up with, so the same settings aren't applied again (and aren't a change)
		private (Font Font, Color Fore, Color Outline, int OutlineSize, ZoomAnchor Anchor, System.Drawing.Size Overlay)? _overlayLabelSetup;
		private (Font Font, Color Fore, Color Outline, int OutlineSize, ZoomAnchor Anchor, System.Drawing.Size Overlay)? _systemNameLabelSetup;
		private (Font Font, Color Fore, Color Outline, int OutlineSize, ZoomAnchor Anchor, System.Drawing.Size Overlay)? _clientLabelSetup;

		public ThumbnailOverlay(Form owner,
			Action<object, EventArgs> areaMouseEnterAction,
			Action<object, EventArgs> areaMouseLeaveAction,
			Action<object, MouseEventArgs> areaMouseDownAction,
			Action<object, MouseEventArgs> areaMouseUpAction,
			Action<object, MouseEventArgs> areaMouseMoveAction
			)
		{
			this.Owner = owner;
			this._areaMouseEnterAction = areaMouseEnterAction;
			this._areaMouseLeaveAction = areaMouseLeaveAction;
			this._areaMouseDownAction = areaMouseDownAction;
			this._areaMouseUpAction = areaMouseUpAction;
			this._areaMouseMoveAction = areaMouseMoveAction;

			this.DoubleBuffered = true;

			InitializeComponent();
		}

		// As the preview's (ThumbnailView.OnDpiChanged): the overlay covers the preview's client area in physical pixels, and
		// a move onto a monitor of another scaling must not resize it (review bin 3, p06, finding 2)
		protected override void OnDpiChanged(DpiChangedEventArgs e)
		{
			e.Cancel = true;
			base.OnDpiChanged(e);
		}

		private void OverlayArea_MouseEnter(object sender, EventArgs e)
		{
			this._areaMouseEnterAction(this, e);
		}
		private void OverlayArea_MouseLeave(object sender, EventArgs e)
		{
			this._areaMouseLeaveAction(this, e);
		}
		// The part that got the press (the picture box or a label), not the overlay: e.Location is in that part's client
		// coordinates, which the preview turns into the click's point on the screen (ThumbnailView.MouseDown_Handler)
		private void OverlayArea_MouseDown(object sender, MouseEventArgs e)
		{
			this._areaMouseDownAction(sender, e);
		}
		private void OverlayArea_MouseUp(object sender, MouseEventArgs e)
		{
			this._areaMouseUpAction(this, e);
		}
		private void OverlayArea_MouseMove(object sender, MouseEventArgs e)
		{
			this._areaMouseMoveAction(this, e);
		}

		// The parts the pointer can be over: the picture box that fills the overlay and the labels on it
		internal Control[] PointerParts => new Control[] { this.OverlayAreaPictureBox, this.OverlayLabel, this.SystemNameLabel, this.ClientLabel };

		// The pointer's shape while the preview is dragged (ThumbnailView.ShowDragCursor); null gives each part its own
		// again: the picture box's Hand (its designer value), the labels none of their own (the overlay's arrow)
		internal void SetDragCursor(Cursor cursor)
		{
			foreach (Control part in this.PointerParts)
			{
				part.Cursor = cursor ?? ((part == this.OverlayAreaPictureBox) ? Cursors.Hand : null);
			}
		}

		public void SetOverlayLabel(string label)
		{
			if (this.OverlayLabel.Text == label)
			{
				return;
			}

			this.OverlayLabel.Text = label;
			// The label's place follows its width
			this._overlayLabelSetup = null;
			this.PaintVersion++;
		}
		public void SetSystemNameLabel(string label)
		{
			if (this.SystemNameLabel.Text == label)
			{
				return;
			}

			this.SystemNameLabel.Text = label;
			this._systemNameLabelSetup = null;
			this.PaintVersion++;
		}

		// What the system name label shows, empty when nothing (the Dotlan button's system)
		public string SystemNameText => this.SystemNameLabel.Text ?? string.Empty;
		// The character's own label (Label column), drawn at its own anchor; empty draws nothing
		public void SetClientLabel(string label)
		{
			if (this.ClientLabel.Text == label)
			{
				return;
			}

			this.ClientLabel.Text = label;
			this._clientLabelSetup = null;
			this.PaintVersion++;
		}
		public void SetAggression(bool aggression, Color alertColor, int alertSeconds, int size, ZoomAnchor anchor)
		{
			if (alertSeconds <= 0)
			{
				// No time to show it (and ShowAggression divides by the seconds), as SetAlertClient
				if (this._showAggression)
				{
					this._showAggression = false;
					this.PaintVersion++;
				}

				return;
			}

			this._showAggression = aggression;
			this._aggressionTime = this.Clock();
			this._showAggressionColour = alertColor;
			this._showAggressionSeconds = alertSeconds;
			this._showAggressionSize = size;
			// Where the dot goes is worked out as it is painted (ShowAggression), from the overlay's size then; the border
			// width is the one of now, as it always was
			this._showAggressionAnchor = anchor;
			this._showAggressionBorderWidth = this._showBorderWidth;
			this.PaintVersion++;
		}

		// rank: the alert's place in the border order (GameLogRanking.OfPipeAlert), for a marker's border to be weighed against
		public void SetAlertClient(Color alertColor, int alertBorderWidth, int alertSeconds, int rank = GameLogRanking.Unranked)
		{
			if (alertSeconds <= 0)
			{
				// No time to show it (and ShowAlert divides by the seconds)
				if (this._showAlert)
				{
					this._showAlert = false;
					this.PaintVersion++;
				}

				return;
			}

			this._alertTime = this.Clock();
			this._showAlert = true;

			this._showAlertColour = alertColor;
			this._showAlertWidth = alertBorderWidth;
			this._showAlertSeconds = alertSeconds;
			this._alertRank = rank;
			this.PaintVersion++;
		}
		public void SetBorder(bool showBorder, Color borderColor, int borderWidth, OutlineStyle ds)
		{
			this._showBorder = showBorder;
			this._showBorderColour = borderColor;
			this._showBorderWidth = borderWidth;
			this._showBorderDashStyle = (DashStyle)ds;
			this.PaintVersion++;
		}

		public void SetCycleGroupIndicator(bool displayCycleGroup, ZoomAnchor anchor)
		{
			_showCycleGroupIndicator = displayCycleGroup;
			// Where the X goes is worked out as it is painted (ShowCycleGroupIndicator), from the overlay's size then; the
			// border width is the one of now, as it always was
			this._showCycleGroupAnchor = anchor;
			this._showCycleGroupBorderWidth = this._showBorderWidth;
			this.PaintVersion++;

			Invalidate();
		}
		public void SetPropertiesOverlayLabel(Font font, System.Drawing.Color foregroundColour, System.Drawing.Color outlineColour, int outlineSize, ZoomAnchor anchor)
		{
			var setup = (font, foregroundColour, outlineColour, outlineSize, anchor, this.Size);
			if (this._overlayLabelSetup == setup)
			{
				return;
			}

			SetPropertiesLabel(this.OverlayLabel, font, foregroundColour, outlineColour, outlineSize, anchor);
			this._overlayLabelSetup = setup;
			this.PaintVersion++;
		}
		public void SetPropertiesSystemNameLabel(Font font, System.Drawing.Color foregroundColour, System.Drawing.Color outlineColour, int outlineSize, ZoomAnchor anchor)
		{
			var setup = (font, foregroundColour, outlineColour, outlineSize, anchor, this.Size);
			if (this._systemNameLabelSetup == setup)
			{
				return;
			}

			SetPropertiesLabel(this.SystemNameLabel, font, foregroundColour, outlineColour, outlineSize, anchor);
			this._systemNameLabelSetup = setup;
			this.PaintVersion++;
		}

		public void SetPropertiesClientLabel(Font font, System.Drawing.Color foregroundColour, System.Drawing.Color outlineColour, int outlineSize, ZoomAnchor anchor)
		{
			var setup = (font, foregroundColour, outlineColour, outlineSize, anchor, this.Size);
			if (this._clientLabelSetup == setup)
			{
				return;
			}

			SetPropertiesLabel(this.ClientLabel, font, foregroundColour, outlineColour, outlineSize, anchor);
			this._clientLabelSetup = setup;
			this.PaintVersion++;
		}

		private void SetPropertiesLabel(BorderLabel label, Font font, System.Drawing.Color foregroundColour, System.Drawing.Color outlineColour, int outlineSize, ZoomAnchor anchor)
		{
			if (
				label.Font.Size != font.Size ||
				label.Font.FontFamily != font.FontFamily ||
				label.Font.Italic != font.Italic ||
				label.Font.Bold != font.Bold
				)
			{
				label.Font = font;
			}
			label.ForeColor = foregroundColour;

			label.BorderColor = outlineColour;
			label.BorderSize = outlineSize;

			OverlayLayout.LabelSpot? spot = OverlayLayout.LabelPlace(anchor, this.Width, this.Height, label.Width, label.Height, OverlayLayout.LabelMargin);
			if (spot.HasValue)
			{
				label.Left = spot.Value.Origin.X;
				label.Top = spot.Value.Origin.Y;
				label.TextAlign = ThumbnailOverlay.TextAlignOf(spot.Value);
			}
			if (label.Top < 0) label.Top = 0;
			if (label.Left < 0) label.Left = 0;
		}

		private static System.Drawing.ContentAlignment TextAlignOf(OverlayLayout.LabelSpot spot)
		{
			switch (spot.Vertical)
			{
				case OverlayLayout.LabelSide.Start:
					return (spot.Horizontal == OverlayLayout.LabelSide.Start) ? System.Drawing.ContentAlignment.TopLeft
						: (spot.Horizontal == OverlayLayout.LabelSide.Middle) ? System.Drawing.ContentAlignment.TopCenter : System.Drawing.ContentAlignment.TopRight;
				case OverlayLayout.LabelSide.Middle:
					return (spot.Horizontal == OverlayLayout.LabelSide.Start) ? System.Drawing.ContentAlignment.MiddleLeft
						: (spot.Horizontal == OverlayLayout.LabelSide.Middle) ? System.Drawing.ContentAlignment.MiddleCenter : System.Drawing.ContentAlignment.MiddleRight;
				default:
					return (spot.Horizontal == OverlayLayout.LabelSide.Start) ? System.Drawing.ContentAlignment.BottomLeft
						: (spot.Horizontal == OverlayLayout.LabelSide.Middle) ? System.Drawing.ContentAlignment.BottomCenter : System.Drawing.ContentAlignment.BottomRight;
			}
		}

		public void EnableOverlayLabel(bool enable)
		{
			if (this._showOverlayText != enable)
			{
				this._showOverlayText = enable;
				this.PaintVersion++;
			}
		}
		public void EnableFakePreview(bool enable, Color bgColor)
		{
			if (!enable)
			{
				if (_showFakeBackground)
				{
					this.PaintVersion++;
				}
				_showFakeBackground = false;
				this.OverlayAreaPictureBox.BackColor = Color.Transparent;
			}
			else
			{
				if (!_showFakeBackground || (_fakeBackground != bgColor))
				{
					this.PaintVersion++;
				}
				_fakeBackground = bgColor;
				this.OverlayAreaPictureBox.BackColor = bgColor;
				_showFakeBackground = true;
			}
		}

		// How a label's text is laid out in its rectangle: the side its alignment names (a centred label is centred, the rest
		// that is not on the left is on the right). cut: one line ending in "...", not wrapped: a wrapped line was cut off below
		// the label. NoPrefix: an "&" is drawn as typed, as the label's UseMnemonic = false measured it
		internal static TextFormatFlags LabelTextFlags(ContentAlignment alignment, bool cut)
		{
			TextFormatFlags flags;
			switch (alignment)
			{
				case ContentAlignment.TopLeft:
				case ContentAlignment.MiddleLeft:
				case ContentAlignment.BottomLeft:
					flags = TextFormatFlags.Left;
					break;
				case ContentAlignment.TopCenter:
				case ContentAlignment.MiddleCenter:
				case ContentAlignment.BottomCenter:
					flags = TextFormatFlags.HorizontalCenter;
					break;
				default:
					flags = TextFormatFlags.Right;
					break;
			}

			return flags | TextFormatFlags.NoPrefix | (cut ? (TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis) : TextFormatFlags.WordBreak);
		}

		// The outline is stamped only when it can show: a border of the colour of the text (by value: a colour from the colour
		// dialog is not Color.Black to Color's own equality, but draws the same) or of size 0 adds nothing
		internal static bool NeedsOutline(BorderLabel label)
		{
			return label.BorderSize != 0 && label.ForeColor.ToArgb() != label.BorderColor.ToArgb();
		}

		// overlayWidth: the overlay's, where a label too long for it is cut with an ellipsis (OverlayLayout.LabelTextBounds)
		private static void PaintDrawText(PaintEventArgs e, BorderLabel l, int overlayWidth)
		{
			Rectangle bounds = OverlayLayout.LabelTextBounds(new Rectangle(l.Left, l.Top, l.Width, l.Height), overlayWidth, l.BorderSize);
			TextFormatFlags flags = ThumbnailOverlay.LabelTextFlags(l.TextAlign, bounds.Width < l.Width);

			e.Graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
			e.Graphics.CompositingQuality = CompositingQuality.HighQuality;


			if (!ThumbnailOverlay.NeedsOutline(l))
			{
				TextRenderer.DrawText(e.Graphics, l.Text, l.Font, bounds, l.ForeColor, flags);
				return;
			}

			// The text is stamped around the base position in a filled square pattern,
			// which produces a solid outline of the requested thickness
			for (int dx = -l.BorderSize; dx <= l.BorderSize; dx++)
			{
				for (int dy = -l.BorderSize; dy <= l.BorderSize; dy++)
				{
					if ((dx == 0) && (dy == 0))
					{
						continue;
					}

					Rectangle outlineBounds = bounds;
					outlineBounds.Offset(dx, dy);
					TextRenderer.DrawText(e.Graphics, l.Text, l.Font, outlineBounds, l.BorderColor, flags);
				}
			}

			TextRenderer.DrawText(e.Graphics, l.Text, l.Font, bounds, l.ForeColor, flags);

		}

		private void ShowFakeBackground(PaintEventArgs e)
		{
			Rectangle rect = ClientRectangle;

			Color top = ControlPaint.Light(_fakeBackground, 0.2f);
			Color bottom = ControlPaint.Dark(_fakeBackground, 0.2f);

			using (var brush = new LinearGradientBrush(rect, top, bottom, LinearGradientMode.Vertical))
				e.Graphics.FillRectangle(brush, rect);

			using (Pen p = new Pen(Color.FromArgb(40, Color.White)))
				e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
		}

		private void ShowBorder(PaintEventArgs e)
		{
			int halfSize = (int)Math.Round((double)(_showBorderWidth / 2), 0);

			// glow
			for (int i = 4; i >= 1; i--)
			{
				using (Pen glowPen = new Pen(Color.FromArgb(15 / i, _showBorderColour), _showBorderWidth + (i * 2)))
					e.Graphics.DrawRectangle(glowPen, halfSize, halfSize, ClientSize.Width - _showBorderWidth, ClientSize.Height - _showBorderWidth);
			}

			// main border
			using (Pen pp = new Pen(_showBorderColour, _showBorderWidth))
			{
				pp.DashStyle = _showBorderDashStyle;
				e.Graphics.DrawRectangle(pp, halfSize, halfSize, ClientSize.Width - _showBorderWidth, ClientSize.Height - _showBorderWidth);
			}
		}

		// The border of the more urgent source (ActiveBorder), then the end of what has run out. A source that lost to the other one
		// runs on unseen and shows when the other ends, if it has time left
		private void ShowAlert(PaintEventArgs e)
		{
			DateTime now = this.Clock();
			BorderOwner owner = this.ActiveBorder;
			if (owner == BorderOwner.Marker)
			{
				this.PaintAlert(e, this._markerBorderColour, this._markerBorderWidth, this._markerBorderStart, (this._markerBorderEnd - this._markerBorderStart).TotalSeconds, now);
			}
			else if (owner == BorderOwner.Pipe)
			{
				this.PaintAlert(e, this._showAlertColour, this._showAlertWidth, this._alertTime, this._showAlertSeconds, now);
			}

			if (this._showAlert && ((now - _alertTime).TotalSeconds > _showAlertSeconds))
			{
				this._showAlert = false;
				// The view paints once more without it
				this.PaintVersion++;
			}

			if (this._markerBorderOn && (now > this._markerBorderEnd))
			{
				this._markerBorderOn = false;
				this.PaintVersion++;
			}
		}

		private void PaintAlert(PaintEventArgs e, Color colour, int width, DateTime start, double seconds, DateTime now)
		{
			if (seconds <= 0)
			{
				return;
			}

			double elapsed = (now - start).TotalSeconds;
			// Kept in [0,1]: a clock that steps back (a DST change, a time sync) gives a negative elapsed, and an alpha past 255
			// would throw in Color.FromArgb, in the paint
			double t = Math.Max(0.0, Math.Min(elapsed / seconds, 1.0));
			int insetMore = _showBorderWidth + 1;

			// Fade 50% -> 10%
			int alertAlpha = (int)(255 * (0.5 - (0.4 * t)));

			int left = width + insetMore;
			int top = width + insetMore;

			int right = ClientSize.Width - width - insetMore;
			int bottom = ClientSize.Height - width - insetMore;

			int rectWidth = right - left;
			int rectHeight = bottom - top;

			// Hold full rectangle for first 20% of lifetime
			double meltT;
			if (t <= ThumbnailOverlay.AlertHoldFraction)
			{
				meltT = 0.0;
			}
			else
			{
				meltT = (t - ThumbnailOverlay.AlertHoldFraction) / (1.0 - ThumbnailOverlay.AlertHoldFraction);

				// Ease-out so it starts slowly then collapses quicker
				meltT = 1.0 - Math.Pow(1.0 - meltT, 2);
			}

			// Edge lengths retract toward corners
			int hLen = (int)(rectWidth * (1.0 - meltT));
			int vLen = (int)(rectHeight * (1.0 - meltT));

			// Leave visible corner brackets
			hLen = Math.Max(hLen, 30);
			vLen = Math.Max(vLen, 30);

			// Glow
			for (int i = 5; i >= 1; i--)
			{
				using (Pen glowPen = new Pen(
					Color.FromArgb(alertAlpha / (i * 3), colour),
					width + (i * 2)))
				{
					DrawCornerLines(e.Graphics, glowPen, left, top, right, bottom, hLen, vLen);
				}
			}

			// Main border
			using (Pen pp = new Pen(
				Color.FromArgb(alertAlpha, colour), width))
			{
				DrawCornerLines(e.Graphics, pp, left, top, right, bottom, hLen, vLen);
			}
		}

		private static void DrawCornerLines(Graphics g, Pen pen, int left, int top, int right, int bottom, int hLen, int vLen)
		{
			// TOP
			g.DrawLine(pen, left, top, left + (hLen / 2), top);
			g.DrawLine(pen, right - (hLen / 2), top, right, top);

			// BOTTOM
			g.DrawLine(pen, left, bottom, left + (hLen / 2), bottom);
			g.DrawLine(pen, right - (hLen / 2), bottom, right, bottom);

			// LEFT
			g.DrawLine(pen, left, top, left, top + (vLen / 2));
			g.DrawLine(pen, left, bottom - (vLen / 2), left, bottom);

			// RIGHT
			g.DrawLine(pen, right, top, right, top + (vLen / 2));
			g.DrawLine(pen, right, bottom - (vLen / 2), right, bottom);
		}

		private void ShowAggression(PaintEventArgs e)
		{

			// alpha based on time left - SUPER nice idea - thank you LemonCreamPie

			int halfFullSize = (int)Math.Round((double)(_showAggressionSize / 2), 0);
			System.Drawing.Point dot = OverlayLayout.AggressionDot(this._showAggressionAnchor, this._showAggressionSize, this._showAggressionBorderWidth, this.ClientSize.Width, this.ClientSize.Height);

			double elapsed = (this.Clock() - _aggressionTime).TotalSeconds;
			// Kept in [0,1], as in PaintAlert: a clock that steps back must not take the alpha past 255
			double t = Math.Max(0.0, Math.Min(elapsed / _showAggressionSeconds, 1.0));
			double sizePercent = 1.0 - (0.7 * t);
			int aggressionSize = (int)(_showAggressionSize * sizePercent);
			int halfSize = (int)Math.Round((double)(aggressionSize / 2), 0);

			double alphaPercent = 0.10 + (0.40 * Math.Pow(1.0 - t, 3));
			int aggressionAlpha = (int)(255 * (alphaPercent));

			for (int i = 5; i >= 1; i--)
			{
				int glowSize = aggressionSize + (i * 4);
				int glowAlpha = aggressionAlpha / (i * 4);

				using (Brush glowBrush = new SolidBrush(
					Color.FromArgb(glowAlpha, _showAggressionColour)))
				{
					e.Graphics.FillEllipse(
						glowBrush,
						dot.X - (glowSize / 2),
						dot.Y - (glowSize / 2) + halfFullSize,
						glowSize,
						glowSize);
				}
			}

			using (Brush bb = new SolidBrush(Color.FromArgb(aggressionAlpha, _showAggressionColour)))
				e.Graphics.FillEllipse(bb, dot.X - halfSize, dot.Y - halfSize + halfFullSize, aggressionSize, aggressionSize);

			if ((this.Clock() - _aggressionTime).TotalSeconds > _showAggressionSeconds)
			{
				this._showAggression = false;
				this.PaintVersion++;
			}
		}

		private void ShowCycleGroupIndicator(PaintEventArgs e)
		{
			Graphics g = e.Graphics;

			g.SmoothingMode = SmoothingMode.AntiAlias;

			const int size = ThumbnailOverlay.CycleGroupIndicatorSize;

			System.Drawing.Point location = OverlayLayout.CycleGroupIndicator(this._showCycleGroupAnchor, this._showCycleGroupBorderWidth, this.ClientSize.Width, this.ClientSize.Height);
			Rectangle rect = new Rectangle(
				location.X,
				location.Y,
				size,
				size);

			// Circle glow
			for (int i = 3; i >= 1; i--)
			{
				using (var glowPen = new Pen(
					Color.FromArgb(i * 15, Color.Red),
					3 + i))
				{
					g.DrawEllipse(glowPen, rect);
				}
			}

			// Circle
			using (var circlePen = new Pen(Color.FromArgb(220, Color.Red), 3))
			{
				g.DrawEllipse(circlePen, rect);
			}

			int pad = size / 4;

			System.Drawing.Point p1 = new System.Drawing.Point(
				rect.Left + pad,
				rect.Top + pad);

			System.Drawing.Point p2 = new System.Drawing.Point(
				rect.Right - pad,
				rect.Bottom - pad);

			System.Drawing.Point p3 = new System.Drawing.Point(
				rect.Left + pad,
				rect.Bottom - pad);

			System.Drawing.Point p4 = new System.Drawing.Point(
				rect.Right - pad,
				rect.Top + pad);

			// X glow
			for (int i = 3; i >= 1; i--)
			{
				using (var glowPen = new Pen(Color.FromArgb(i * 15, Color.Red), 3 + i))
				{
					g.DrawLine(glowPen, p1, p2);
					g.DrawLine(glowPen, p3, p4);
				}
			}

			// X
			using (var xPen = new Pen(Color.FromArgb(220, Color.Red), 3))
			{
				g.DrawLine(xPen, p1, p2);
				g.DrawLine(xPen, p3, p4);
			}
		}

		private void OverlayAreaPictureBox_Paint(object sender, PaintEventArgs e)
		{

			e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

			PaintedParts parts = this.GetPaintedParts();
			if (parts.HasFlag(PaintedParts.FakeBackground)) ShowFakeBackground(e);
			// The colour bleed goes first: the labels, the border, the icons and the ISK counter are all painted over it
			if (parts.HasFlag(PaintedParts.Bleed)) ShowBleed(e);
			if (parts.HasFlag(PaintedParts.SystemName)) ThumbnailOverlay.PaintDrawText(e, SystemNameLabel, this.ClientSize.Width);
			if (parts.HasFlag(PaintedParts.ClientLabel)) ThumbnailOverlay.PaintDrawText(e, ClientLabel, this.ClientSize.Width);
			if (parts.HasFlag(PaintedParts.Border)) ShowBorder(e);
			if (parts.HasFlag(PaintedParts.Alert)) ShowAlert(e);
			if (parts.HasFlag(PaintedParts.CycleGroup)) ShowCycleGroupIndicator(e);
			if (parts.HasFlag(PaintedParts.Aggression)) ShowAggression(e);
			if (parts.HasFlag(PaintedParts.Markers)) ShowMarkers(e);
			if (parts.HasFlag(PaintedParts.IskCounter)) ShowIskCounter(e);
			if (parts.HasFlag(PaintedParts.OverlayLabel)) ThumbnailOverlay.PaintDrawText(e, OverlayLabel, this.ClientSize.Width);
		}

		// Shown without taking the foreground: a preview or its overlay that appears (at EVE-O's start, a login, the end of a
		// hover over the login screens' pile) never takes the keys from the client in front. A click still activates it
		// (the suite's login-storm, r035: the overlay of the last login held the foreground until the next hotkey)
		protected override bool ShowWithoutActivation => true;

		protected override CreateParams CreateParams
		{
			get
			{
				var Params = base.CreateParams;
				// NOACTIVATE: see ThumbnailView.CreateParams
				Params.ExStyle |= (int)(InteropConstants.WS_EX_TOOLWINDOW | InteropConstants.WS_EX_NOACTIVATE);
				if (this.IsTopMost)
				{
					Params.ExStyle |= (int)InteropConstants.WS_EX_TOPMOST;
				}
				return Params;
			}
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == InteropConstants.WM_MOUSEACTIVATE)
			{
				m.Result = (IntPtr)InteropConstants.MA_NOACTIVATE;
				return;
			}
			base.WndProc(ref m);
		}
	}
}
