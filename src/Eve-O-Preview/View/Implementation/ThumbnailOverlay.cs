using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;
using EveOPreview.View.Implementation;
using EveOPreview.View.Windowless;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class ThumbnailOverlay : Form
	{
		#region Private fields
		private readonly Action<object, EventArgs> _areaMouseEnterAction;
		private readonly Action<object, EventArgs> _areaMouseLeaveAction;
		private readonly Action<object, MouseEventArgs> _areaMouseDownAction;
		private readonly Action<object, MouseEventArgs> _areaMouseUpAction;
		private readonly Action<object, MouseEventArgs> _areaMouseMoveAction;
		private bool _showOverlayText = true;
		private bool _showBorder = false;
		private bool _showCycleGroupIndicator = false;
		private Color _showBorderColour = Color.White;
		private int _showBorderWidth = 1;
		private Color _fakeBackground = Color.Red;
		private bool _showFakeBackground = false;
		// The overwrite's image (SetFakePreviewImage), drawn in place of the colour's fill while the fill is on; null: the colour.
		// The view owns it (decoded once, shared by the previews of the same file); an animated one runs only while it is shown
		private Image _fakeImage;
		private bool _fakeImageAnimating;
		private readonly EventHandler _fakeImageFrameChanged;
		private OutlineStyle _showBorderStyle = OutlineStyle.Solid;
		#endregion

		// Topmost for the window's creation; set by ThumbnailView.SetTopMost, which doesn't use Form.TopMost
		public bool IsTopMost { get; set; }

		// Counts the changes of anything the overlay paints (texts, marks, label settings, a mark that ran out), so the
		// view paints it again only when this moved since its last paint, not on every forced refresh. A paint itself can
		// bump it (a mark that ran out), which the next refresh then paints
		public int PaintVersion { get; private set; }

		// What each label was last set up with, so the same settings aren't applied again (and aren't a change)
		private (Font Font, Color Fore, Color Outline, int OutlineSize, PartPlace Place, System.Drawing.Size Overlay)? _overlayLabelSetup;
		private (Font Font, Color Fore, Color Outline, int OutlineSize, PartPlace Place, System.Drawing.Size Overlay)? _systemNameLabelSetup;
		private (Font Font, Color Fore, Color Outline, int OutlineSize, PartPlace Place, System.Drawing.Size Overlay)? _clientLabelSetup;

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
			this._fakeImageFrameChanged = this.FakeImageFrameChanged;

			this.DoubleBuffered = true;

			InitializeComponent();
			// Stop any marker fade timer and clear slots immediately when the overlay is disposed (client closing)
			this.Disposed += (s, e) => this.ClearMarkers();
			// The labels' pixel fonts are the overlay's own (ThumbnailOverlay.LabelFonts.cs)
			this.Disposed += (s, e) => this.DisposeLabelFonts();
			this.Disposed += (s, e) => this._cometBrush.Dispose();
		}

		// Set by EVE-O's own Close, which WinForms reports as UserClosing, as it does the title bar's
		private bool _isClosingByApp;

		public new void Close()
		{
			this._isClosingByApp = true;
			base.Close();
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			if (!this._isClosingByApp && ThumbnailOverlay.IsOutsideClose(e.CloseReason))
			{
				e.Cancel = true;
			}

			base.OnFormClosing(e);
		}

		// UserClosing: the title bar, Alt+F4 or a window manager's close (SC_CLOSE). TaskManagerClosing: what WinForms calls a bare
		// WM_CLOSE another program sent
		internal static bool IsOutsideClose(CloseReason reason)
		{
			return (reason == CloseReason.UserClosing) || (reason == CloseReason.TaskManagerClosing);
		}

		// Clear markers and leave the fade timer at once when the overlay closes with its preview
		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			this.ClearMarkers();
			base.OnFormClosed(e);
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
		internal Control[] PointerParts => new Control[] { this.OverlayAreaPictureBox, this.OverlayLabel, this.SystemNameLabel, this.ClientLabel, this.WormholeClassLabel };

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
		public void SetBorder(bool showBorder, Color borderColor, int borderWidth, OutlineStyle ds)
		{
			bool showedComets = this.ShowsComets;
			this._showBorder = showBorder;
			this._showBorderColour = borderColor;
			this._showBorderWidth = borderWidth;
			this._showBorderStyle = ds;
			// Comets that are shown already keep the place they are painted at, which the next step cleans up behind
			if ((ds == OutlineStyle.DualComet) && !showedComets)
			{
				this.StartComets();
			}

			this.UpdateMarkerFadeSubscription();
			this.PaintVersion++;
		}

		// The cycle group mark is one symbol of the status markers' row, ranked by its place in the Status markers list: the row is made
		// again with it, or without it, in the style given (the preview may have handed the overlay none yet: no marker came)
		public void SetCycleGroupIndicator(bool displayCycleGroup, MarkerStyle style)
		{
			if ((this._showCycleGroupIndicator == displayCycleGroup) && style.Equals(this._markerStyle))
			{
				return;
			}

			this._showCycleGroupIndicator = displayCycleGroup;
			this.SetMarkersAgain(style);
			this.PaintVersion++;

			this.RepaintAll();
		}

		// Everything is painted by the picture box over the form, and a form's Invalidate reaches it only while its back colour is see-through:
		// with a plain fill (previews not displayed) the box has to be asked itself
		internal void RepaintAll()
		{
			this.Invalidate();
			this.OverlayAreaPictureBox.Invalidate();
		}

		// WinForms paints the picture box through one shared buffer, reused only up to its MaximumBuffer (225 x 96): a larger paint makes and
		// frees a buffer of its own each time, every 30 ms (about 33 times a second) for a pulsing preview. Raised to the preview's size,
		// never past the largest preview's (a zoomed one is not kept)
		protected override void OnSizeChanged(EventArgs e)
		{
			base.OnSizeChanged(e);
			BufferedGraphicsContext buffers = BufferedGraphicsManager.Current;
			System.Drawing.Size covering = OverlayLayout.BufferCovering(buffers.MaximumBuffer, this.ClientSize, ThumbnailLimits.ThumbnailMaximumSizeDefault);
			if (covering != buffers.MaximumBuffer)
			{
				buffers.MaximumBuffer = covering;
			}
		}

		public void SetPropertiesOverlayLabel(Font font, System.Drawing.Color foregroundColour, System.Drawing.Color outlineColour, int outlineSize, PartPlace place)
		{
			var setup = (font, foregroundColour, outlineColour, outlineSize, place, this.Size);
			if (this._overlayLabelSetup == setup)
			{
				return;
			}

			SetPropertiesLabel(this.OverlayLabel, font, foregroundColour, outlineColour, outlineSize, place);
			this._overlayLabelSetup = setup;
			this.PaintVersion++;
		}
		public void SetPropertiesSystemNameLabel(Font font, System.Drawing.Color foregroundColour, System.Drawing.Color outlineColour, int outlineSize, PartPlace place)
		{
			var setup = (font, foregroundColour, outlineColour, outlineSize, place, this.Size);
			if (this._systemNameLabelSetup == setup)
			{
				return;
			}

			SetPropertiesLabel(this.SystemNameLabel, font, foregroundColour, outlineColour, outlineSize, place);
			this._systemNameLabelSetup = setup;
			this.PaintVersion++;
		}

		public void SetPropertiesClientLabel(Font font, System.Drawing.Color foregroundColour, System.Drawing.Color outlineColour, int outlineSize, PartPlace place)
		{
			var setup = (font, foregroundColour, outlineColour, outlineSize, place, this.Size);
			if (this._clientLabelSetup == setup)
			{
				return;
			}

			SetPropertiesLabel(this.ClientLabel, font, foregroundColour, outlineColour, outlineSize, place);
			this._clientLabelSetup = setup;
			this.PaintVersion++;
		}

		private void SetPropertiesLabel(BorderLabel label, Font font, System.Drawing.Color foregroundColour, System.Drawing.Color outlineColour, int outlineSize, PartPlace place)
		{
			this.SetLabelFont(label, font);
			label.ForeColor = foregroundColour;

			label.BorderColor = outlineColour;
			label.BorderSize = outlineSize;

			OverlayLayout.LabelSpot? spot = OverlayLayout.LabelPlaceFree(place, this.Width, this.Height, label.Width, label.Height, OverlayLayout.LabelMargin);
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

			this.UpdateFakeImageAnimation();
		}

		// The overwrite's image in place of the colour (null: the colour again). The caller keeps it alive while it is set here
		public void SetFakePreviewImage(Image image)
		{
			if (ReferenceEquals(this._fakeImage, image))
			{
				return;
			}

			this.StopFakeImageAnimation();
			this._fakeImage = image;
			this.PaintVersion++;
			this.UpdateFakeImageAnimation();
		}

		// Test seam: the image the fill shows now, or null
		internal Image FakePreviewImage => this._fakeImage;

		// Test seam: an animated image is running (its frames are painted as they change)
		internal bool IsFakeImageAnimating => this._fakeImageAnimating;

		// Where the image goes: stretched over the whole overlay (the preview's client area), from the whole image, so all of it
		// is shown, just not at its own ratio ("if image user uploads is made to fit that is fine too")
		internal (Rectangle Destination, Rectangle Source) FakePreviewImageRectangles()
		{
			return (new Rectangle(Point.Empty, this.ClientSize), new Rectangle(Point.Empty, this._fakeImage.Size));
		}

		// An animated image runs while the fill shows it, and stops while the live picture is shown or another image is set
		private void UpdateFakeImageAnimation()
		{
			bool animate = this._showFakeBackground && (this._fakeImage != null) && ImageAnimator.CanAnimate(this._fakeImage);
			if (animate == this._fakeImageAnimating)
			{
				return;
			}

			if (animate)
			{
				SharedImageAnimation.Start(this._fakeImage, this._fakeImageFrameChanged);
				this._fakeImageAnimating = true;
			}
			else
			{
				this.StopFakeImageAnimation();
			}
		}

		private void StopFakeImageAnimation()
		{
			if (this._fakeImageAnimating)
			{
				SharedImageAnimation.Stop(this._fakeImage, this._fakeImageFrameChanged);
				this._fakeImageAnimating = false;
			}
		}

		// The animator's own thread says the image has a new frame: the overlay is painted again on its own thread, as PictureBox does
		// for its animated image. Only the frame's paint: nothing else the overlay paints changed (PaintVersion stays)
		private void FakeImageFrameChanged(object sender, EventArgs e)
		{
			if (this.IsDisposed || this.Disposing || !this.IsHandleCreated)
			{
				return;
			}

			try
			{
				this.BeginInvoke(new Action(() => this.OverlayAreaPictureBox.Invalidate()));
			}
			// The handle went between the check above and the post (the overlay closes on the UI thread while the animator's thread
			// runs): Control.BeginInvoke throws InvalidOperationException without a handle, and a closed overlay has no frame to paint
			catch (InvalidOperationException)
			{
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

			// The text is clipped to its rectangle, the outline's stamps to theirs: a repaint's area that meets none of them leaves the label
			// out. The two settings above are made all the same, as the parts painted after the label are drawn with them
			Rectangle stamped = Rectangle.Inflate(bounds, l.BorderSize + 1, l.BorderSize + 1);
			if (!stamped.IntersectsWith(e.ClipRectangle))
			{
				return;
			}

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
			if (this._fakeImage != null)
			{
				this.ShowFakeImage(e);
				return;
			}

			Rectangle rect = ClientRectangle;

			Color top = ControlPaint.Light(_fakeBackground, 0.2f);
			Color bottom = ControlPaint.Dark(_fakeBackground, 0.2f);

			using (var brush = new LinearGradientBrush(rect, top, bottom, LinearGradientMode.Vertical))
				e.Graphics.FillRectangle(brush, rect);

			using (Pen p = new Pen(Color.FromArgb(40, Color.White)))
				e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
		}

		// The image, its frame of now for an animated one, over the whole overlay; no frame line on top, which would hide its edge
		private void ShowFakeImage(PaintEventArgs e)
		{
			if (this._fakeImageAnimating)
			{
				ImageAnimator.UpdateFrames(this._fakeImage);
			}

			(Rectangle destination, Rectangle source) = this.FakePreviewImageRectangles();
			ThumbnailOverlay.PaintFakeImage(e.Graphics, this._fakeImage, destination, source);
		}

		// The stretched image reaches the destination's outermost pixels at full strength: GDI+'s default puts a pixel's centre on the whole
		// coordinate and blends the edge samples with the nothing outside the image, which let a 1 px line of the overwrite colour behind it
		// through. The graphics gets its own offset mode back for the labels and the border painted after it.
		// Internal so the tests can paint it into a bitmap
		internal static void PaintFakeImage(Graphics g, Image image, Rectangle destination, Rectangle source)
		{
			PixelOffsetMode previousOffsetMode = g.PixelOffsetMode;
			using (ImageAttributes edges = new ImageAttributes())
			{
				edges.SetWrapMode(WrapMode.TileFlipXY);
				try
				{
					g.PixelOffsetMode = PixelOffsetMode.Half;
					g.DrawImage(image, destination, source.X, source.Y, source.Width, source.Height, GraphicsUnit.Pixel, edges);
				}
				finally
				{
					g.PixelOffsetMode = previousOffsetMode;
				}
			}
		}

		private void ShowBorder(PaintEventArgs e)
		{
			if (this._showBorderStyle == OutlineStyle.DualComet)
			{
				this.ShowComets(e);
				return;
			}

			ThumbnailOverlay.PaintBorder(e.Graphics, ClientSize, _showBorderColour, _showBorderWidth, _showBorderStyle);
		}

		// The highlight: a line of thickness t covering exactly the outer t pixels on all four sides. The pens are centred on the
		// rectangle (t - 1) / 2 in from the edge: GDI+ puts a pixel's centre on the whole coordinate, so an odd t is centred on a
		// pixel and an even t on the line between two, which is the half-pixel the old t / 2 (whole) missed. The glow is centred on
		// the same rectangle. The Dummy preview's canvas paints its border with it too (NineCellElement), so it draws through PaintTarget.
		// Internal for that, and so the tests can paint it into a bitmap
		internal static void PaintBorder(Graphics g, Size size, Color colour, int thickness, OutlineStyle style)
		{
			float half = (thickness - 1) / 2F;

			// glow
			for (int i = 4; i >= 1; i--)
			{
				using (Pen glowPen = new Pen(Color.FromArgb(15 / i, colour), thickness + (i * 2)))
					PaintTarget.DrawRectangle(g, glowPen, half, half, size.Width - thickness, size.Height - thickness);
			}

			// main border
			using (Pen pp = ThumbnailOverlay.BorderPen(colour, thickness, style))
			{
				PaintTarget.DrawRectangle(g, pp, half, half, size.Width - thickness, size.Height - thickness);
			}
		}

		// The highlight's line in its colour and thickness t: Solid, or Dash as dash 3t, gap 2t (the Dummy canvas's 1 px dashed lines are
		// 3 on, 2 off). GDI+ scales a dash pattern by the pen's width, so the pattern is { 3, 2 } at every thickness
		internal static Pen BorderPen(Color colour, int width, OutlineStyle style)
		{
			Pen pen = new Pen(colour, width);
			if (style == OutlineStyle.Dash)
			{
				pen.DashPattern = ThumbnailOverlay.DashPattern;
			}

			return pen;
		}

		private static readonly float[] DashPattern = { 3F, 2F };

		private void OverlayAreaPictureBox_Paint(object sender, PaintEventArgs e)
		{

			e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

			// A part wholly outside the area painted again (a fade step paints the icon row alone, ThumbnailOverlay.Fade.cs) is left out:
			// drawn, it would be clipped away, so the pixels are the same
			Rectangle clip = e.ClipRectangle;
			PaintedParts parts = this.GetPaintedParts();
			if (parts.HasFlag(PaintedParts.FakeBackground)) ShowFakeBackground(e);
			// The colour bleed is not painted here: the preview's glow window under this one shows it, so the labels, the border, the icons
			// and the ISK counter stay over it
			if (parts.HasFlag(PaintedParts.SystemName)) ThumbnailOverlay.PaintDrawText(e, SystemNameLabel, this.ClientSize.Width);
			if (parts.HasFlag(PaintedParts.WormholeClass)) ThumbnailOverlay.PaintDrawText(e, WormholeClassLabel, this.ClientSize.Width);
			if (parts.HasFlag(PaintedParts.ClientLabel)) ThumbnailOverlay.PaintDrawText(e, ClientLabel, this.ClientSize.Width);
			if (parts.HasFlag(PaintedParts.Border) && this.BorderMeets(clip)) ShowBorder(e);
			if (parts.HasFlag(PaintedParts.Markers)) ShowMarkers(e);
			if (parts.HasFlag(PaintedParts.IskCounter)) ShowIskCounter(e);
			if (parts.HasFlag(PaintedParts.DamageMeter)) ShowDamageMeter(e);
			if (parts.HasFlag(PaintedParts.OverlayLabel)) ThumbnailOverlay.PaintDrawText(e, OverlayLabel, this.ClientSize.Width);
		}

		// The border and its glow reach this far in from the overlay's edge: the widest glow pen (the width and 8) centred (width - 1) / 2 in,
		// and a pixel of smoothing. A clip wholly inside that leaves the border out
		private bool BorderMeets(Rectangle clip)
		{
			int reach = this._showBorderWidth + 5;
			Rectangle inner = Rectangle.Inflate(new Rectangle(Point.Empty, this.ClientSize), -reach, -reach);
			return (inner.Width <= 0) || (inner.Height <= 0) || !inner.Contains(clip);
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
