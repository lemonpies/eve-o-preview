using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Services;
using EveOPreview.View.Controls;

// The drawn preview: the one picture of a preview with its parts, which the Dummy preview window of the Overlay page shows (the Overlay page
// hosted it in a card) and the "Where things sit on a preview…" window shows with its grid of cells. The style and the painter keep the
// window's namespace, EveOPreview.View, where the window's tests reach them; the control is a control of the settings window, in
// EveOPreview.View.Controls with the others
namespace EveOPreview.View
{
	// How the dummy preview draws the parts the player has set up: the fonts, colours and sizes of the label and the system label as the
	// Overlay page holds them, and the icon size of the game log
	internal sealed class DummyStyle
	{
		public Font Font { get; set; } = SystemFonts.DefaultFont;
		public Color Fore { get; set; } = Color.Orange;
		public Color Outline { get; set; } = Color.Black;
		public int OutlineSize { get; set; } = 1;
		// The Custom Label's own look; the dummy always shows the label's place, so the window can place it while it is off
		public Font LabelFont { get; set; } = SystemFonts.DefaultFont;
		public Color LabelFore { get; set; } = Color.Orange;
		public Color LabelOutline { get; set; } = Color.Black;
		public int LabelOutlineSize { get; set; } = 1;
		public Font SystemFont { get; set; } = SystemFonts.DefaultFont;
		public Color SystemFore { get; set; } = Color.Orange;
		public Color SystemOutline { get; set; } = Color.Black;
		public int SystemOutlineSize { get; set; } = 1;
		public int IconPercent { get; set; } = OverlayLayout.DefaultSizePercent;
		// The parts drawn: null for every one (the "Where things sit on a preview…" window). The Dummy preview window draws only the
		// components the Overlay page has on
		public IReadOnlyCollection<LayoutPart> Shown { get; set; }
		// Labels that share a cell are drawn one under the other (over the other in the bottom row) where the preview has room, not on
		// top of each other: the Dummy preview window's look. Off, each part is drawn where the overlay draws it
		public bool Spread { get; set; }
		// One status effect's bleed under the parts, or none: the Dummy preview window's effect toggles
		public BleedLook? Bleed { get; set; }
		// Its glow pulses as a preview's does (the page's Pulse the glow box); off, it is the still shape
		public bool BleedPulse { get; set; }

		public bool IsShown(LayoutPart part)
		{
			return (this.Shown == null) || this.Shown.Contains(part);
		}
	}

	// The picture of a preview the view shows: a made-up background in code (never a client's picture, never a capture of anything) and
	// the parts drawn with EVE-O's own placement (OverlayLayout), at the places the settings hold. The overlay's own painter lives in the
	// preview's overlay window and cannot be called without one, so the drawing is written here from the same layout functions: the label
	// places, the cycle group X's place, and the icon row's plan
	internal static class PreviewDummyPainter
	{
		// The sample texts of the three labels: a made-up character, label and system, not words of the window
		public const string NameSample = "Pilot Name";
		public const string LabelSample = "Alt 2";
		public const string SystemSample = "Jita";

		// As the overlay: the cycle group X is 40 px across, and every mark is placed for a border of this width
		public const int CycleSize = 40;
		public const int BorderWidth = 1;
		private static int IconCount => IconKinds.Count;

		// The parts in the order they are drawn, the last on top
		private static readonly LayoutPart[] DrawOrder =
		{
			LayoutPart.SystemName, LayoutPart.Label, LayoutPart.Name, LayoutPart.CycleGroup, LayoutPart.IconRow
		};

		// The three markers of the sample row, a sample and not a claim about which markers a player has on: Disconnected is urgent (the
		// accent colours), the warp scramble is a status effect on the client (also accent, with the newest symbol), and Autopilot arrived
		// is a plain marker (the plain button box). Under fire and Neutralizer by you were two of them previously (no icon, and gone)
		public static readonly IReadOnlyList<GameLogMarkerKind> IconKinds = new[]
		{
			GameLogMarkerKind.Disconnected, GameLogMarkerKind.WarpScramble, GameLogMarkerKind.AutopilotArrived
		};

		// The parts in the order a click picks one: the one drawn last first
		public static IEnumerable<LayoutPart> PickOrder()
		{
			for (int i = PreviewDummyPainter.DrawOrder.Length - 1; i >= 0; i--)
			{
				yield return PreviewDummyPainter.DrawOrder[i];
			}
		}

		// Paints into g, which is size big. only: that one part and nothing else (no background), which is how a test measures where a
		// part's pixels are. hits receives the rectangle each drawn part took
		public static void Paint(Graphics g, Size size, DummyStyle style, IReadOnlyDictionary<LayoutPart, ZoomAnchor> places, LayoutPart? only, Dictionary<LayoutPart, Rectangle> hits)
		{
			if (only == null)
			{
				PreviewDummyPainter.PaintBackdrop(g, size);
				if (style.Bleed.HasValue)
				{
					using (Bitmap glow = PreviewDummyPainter.GlowPicture(size, style.Bleed.Value, style.BleedPulse))
					{
						PreviewDummyPainter.DrawGlow(g, glow, 1.0);
					}
				}
			}

			PreviewDummyPainter.PaintParts(g, size, style, places, only, hits);
		}

		// The made-up background alone, as Paint draws it under everything
		public static void PaintBackdrop(Graphics g, Size size)
		{
			PreviewDummyPainter.Prepare(g);
			PreviewDummyPainter.PaintBackground(g, size);
		}

		private static void Prepare(Graphics g)
		{
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
		}

		// The parts alone, over what g already holds (nothing, for the control's own layer of them): only one of them, or every one shown
		public static void PaintParts(Graphics g, Size size, DummyStyle style, IReadOnlyDictionary<LayoutPart, ZoomAnchor> places, LayoutPart? only, Dictionary<LayoutPart, Rectangle> hits)
		{
			PreviewDummyPainter.Prepare(g);
			hits?.Clear();
			Dictionary<LayoutPart, Rectangle> taken = new Dictionary<LayoutPart, Rectangle>();
			foreach (LayoutPart part in PreviewDummyPainter.DrawOrder)
			{
				if (((only != null) && (only != part)) || !style.IsShown(part))
				{
					continue;
				}

				Rectangle? rect = PreviewDummyPainter.PaintPart(g, size, style, part, places[part], only == null ? PreviewDummyPainter.Obstacles(taken) : new List<Rectangle>());
				if (rect.HasValue)
				{
					taken[part] = rect.Value;
				}
			}

			if (hits != null)
			{
				foreach (KeyValuePair<LayoutPart, Rectangle> pair in taken)
				{
					hits[pair.Key] = pair.Value;
				}
			}
		}

		// What the icon row keeps off: the labels and the cycle group X
		private static List<Rectangle> Obstacles(Dictionary<LayoutPart, Rectangle> taken)
		{
			List<Rectangle> obstacles = new List<Rectangle>();
			foreach (KeyValuePair<LayoutPart, Rectangle> pair in taken)
			{
				if (pair.Key != LayoutPart.IconRow)
				{
					obstacles.Add(pair.Value);
				}
			}

			return obstacles;
		}

		private static Rectangle? PaintPart(Graphics g, Size size, DummyStyle style, LayoutPart part, ZoomAnchor anchor, List<Rectangle> obstacles)
		{
			// A label keeps off the labels drawn before it only in the spread look
			List<Rectangle> labelsBefore = style.Spread ? obstacles : null;
			switch (part)
			{
				case LayoutPart.Name:
					return PreviewDummyPainter.PaintLabel(g, size, PreviewDummyPainter.NameSample, style.Font, style.Fore, style.Outline, style.OutlineSize, anchor, labelsBefore);
				case LayoutPart.Label:
					return PreviewDummyPainter.PaintLabel(g, size, PreviewDummyPainter.LabelSample, style.LabelFont, style.LabelFore, style.LabelOutline, style.LabelOutlineSize, anchor, labelsBefore);
				case LayoutPart.SystemName:
					return PreviewDummyPainter.PaintLabel(g, size, PreviewDummyPainter.SystemSample, style.SystemFont, style.SystemFore, style.SystemOutline, style.SystemOutlineSize, anchor, labelsBefore);
				case LayoutPart.CycleGroup:
					return PreviewDummyPainter.PaintCycleGroup(g, size, anchor);
				case LayoutPart.IconRow:
					return PreviewDummyPainter.PaintIconRow(g, size, style, anchor, obstacles);
				default:
					return null;
			}
		}

		// A neutral picture standing in for a client's: a dark gradient with a few stars, and the frame of the preview
		private static void PaintBackground(Graphics g, Size size)
		{
			Rectangle all = new Rectangle(Point.Empty, size);
			using (LinearGradientBrush sky = new LinearGradientBrush(all, Color.FromArgb(18, 24, 38), Color.FromArgb(52, 62, 84), LinearGradientMode.ForwardDiagonal))
			{
				g.FillRectangle(sky, all);
			}

			using (Brush star = new SolidBrush(Color.FromArgb(150, 220, 225, 240)))
			{
				for (int i = 0; i < 40; i++)
				{
					int x = ((i * 97) + 13) % Math.Max(size.Width - 2, 1);
					int y = ((i * 57) + 29) % Math.Max(size.Height - 2, 1);
					g.FillRectangle(star, x, y, (i % 5 == 0) ? 2 : 1, (i % 5 == 0) ? 2 : 1);
				}
			}

			using (Pen edge = new Pen(Color.FromArgb(150, 90, 100, 120)))
			{
				g.DrawRectangle(edge, 0, 0, size.Width - 1, size.Height - 1);
			}
		}

		// A label as the overlay places it (OverlayLayout.LabelPlace), its text with the outline stamped round it. The style's font belongs to a
		// picker and the profile, which may have disposed it while the picker still shows it (the hosted preview draws on every change of a
		// picker, when the window drew only while it was open): the drawing uses a font of its own made from the name, size and style, which a
		// disposed font still gives, so a dead handle never reaches GDI+ (MeasureString failed with "Parameter is not valid")
		private static Rectangle? PaintLabel(Graphics g, Size size, string text, Font styleFont, Color fore, Color outline, int outlineSize, ZoomAnchor anchor, List<Rectangle> labelsBefore)
		{
			using (Font font = new Font(styleFont.Name, styleFont.SizeInPoints, styleFont.Style))
			{
				return PreviewDummyPainter.PaintLabel(g, size, text, font, fore, outline, outlineSize, anchor, font.FontFamily, labelsBefore);
			}
		}

		private static Rectangle? PaintLabel(Graphics g, Size size, string text, Font font, Color fore, Color outline, int outlineSize, ZoomAnchor anchor, FontFamily family, List<Rectangle> labelsBefore)
		{
			SizeF measured = g.MeasureString(text, font, PointF.Empty, StringFormat.GenericTypographic);
			int width = (int)Math.Ceiling(measured.Width) + 1;
			int height = (int)Math.Ceiling(measured.Height);
			OverlayLayout.LabelSpot? spot = OverlayLayout.LabelPlace(anchor, size.Width, size.Height, width, height, OverlayLayout.LabelMargin);
			if (!spot.HasValue)
			{
				return null;
			}

			Point origin = (labelsBefore == null) ? spot.Value.Origin : PreviewDummyPainter.SpreadFrom(spot.Value.Origin, new Size(width, height), outlineSize, anchor, size, labelsBefore);
			float em = font.SizeInPoints * g.DpiY / 72f;
			using (GraphicsPath path = new GraphicsPath())
			{
				path.AddString(text, family, (int)font.Style, em, new PointF(origin.X, origin.Y), StringFormat.GenericTypographic);
				if (outlineSize > 0)
				{
					using (Pen pen = new Pen(outline, outlineSize * 2) { LineJoin = LineJoin.Round })
					{
						g.DrawPath(pen, path);
					}
				}

				using (Brush brush = new SolidBrush(fore))
				{
					g.FillPath(brush, path);
				}
			}

			return Rectangle.Inflate(new Rectangle(origin, new Size(width, height)), outlineSize, outlineSize);
		}

		// The spread look: a label whose place overlaps a label drawn before it moves a line down (up in the bottom row) until it is clear,
		// as long as it stays inside the preview; where it cannot, it stays at its place
		internal static Point SpreadFrom(Point origin, Size label, int outlineSize, ZoomAnchor anchor, Size size, List<Rectangle> labelsBefore)
		{
			int step = ((int)anchor / 3 == 2) ? -1 : 1;
			Point place = origin;
			while (labelsBefore.Any(before => before.IntersectsWith(Rectangle.Inflate(new Rectangle(place, label), outlineSize, outlineSize))))
			{
				place = new Point(place.X, place.Y + (step * (label.Height + (2 * outlineSize) + 1)));
				if ((place.Y < 0) || (place.Y + label.Height > size.Height))
				{
					return origin;
				}
			}

			return place;
		}

		// One status effect's glow with a preview's own alpha of it (OverlayLayout.GlowPixels, straight: an ordinary window draws it with
		// plain alpha), at the top of its pulse for the pulsing shape. The caller disposes it
		public static Bitmap GlowPicture(Size size, BleedLook look, bool pulse)
		{
			int[] pixels = OverlayLayout.GlowPixels(size.Width, size.Height, look, pulse, premultiplied: false);
			Bitmap glow = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			System.Drawing.Imaging.BitmapData data = glow.LockBits(new Rectangle(Point.Empty, size), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			try
			{
				for (int y = 0; y < size.Height; y++)
				{
					System.Runtime.InteropServices.Marshal.Copy(pixels, y * size.Width, data.Scan0 + (y * data.Stride), size.Width);
				}
			}
			finally
			{
				glow.UnlockBits(data);
			}

			return glow;
		}

		// The glow over the picture, its alpha times the pulse's level (1: all of it), one pixel of it to one pixel
		public static void DrawGlow(Graphics g, Bitmap glow, double level)
		{
			Rectangle all = new Rectangle(Point.Empty, glow.Size);
			GraphicsState saved = g.Save();
			try
			{
				g.InterpolationMode = InterpolationMode.NearestNeighbor;
				g.PixelOffsetMode = PixelOffsetMode.Half;
				if (level >= 1.0)
				{
					g.DrawImage(glow, all, 0, 0, glow.Width, glow.Height, GraphicsUnit.Pixel);
					return;
				}

				using (System.Drawing.Imaging.ImageAttributes faded = new System.Drawing.Imaging.ImageAttributes())
				{
					faded.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = (float)Math.Max(0.0, level) });
					g.DrawImage(glow, all, 0, 0, glow.Width, glow.Height, GraphicsUnit.Pixel, faded);
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		// The cycle group's X: a circle with a cross, red, at the place OverlayLayout.CycleGroupIndicator gives
		private static Rectangle? PaintCycleGroup(Graphics g, Size size, ZoomAnchor anchor)
		{
			Point location = OverlayLayout.CycleGroupIndicator(anchor, PreviewDummyPainter.BorderWidth, size.Width, size.Height);
			Rectangle rect = new Rectangle(location.X, location.Y, PreviewDummyPainter.CycleSize, PreviewDummyPainter.CycleSize);
			using (Pen circle = new Pen(Color.FromArgb(220, Color.Red), 3))
			{
				g.DrawEllipse(circle, rect);
				int pad = PreviewDummyPainter.CycleSize / 4;
				g.DrawLine(circle, rect.Left + pad, rect.Top + pad, rect.Right - pad, rect.Bottom - pad);
				g.DrawLine(circle, rect.Left + pad, rect.Bottom - pad, rect.Right - pad, rect.Top + pad);
			}

			return Rectangle.Inflate(rect, 3, 3);
		}

		// The game log's row of marker icons, as OverlayLayout.IconRow plans it (three icons, kept off the obstacles), drawn by MarkerIcon with
		// the settings window's palette as the overlay does: boxes with a glyph, or dots when the icons are small. The ring is 0: a still
		// picture shows no attention animation (Draw reads it only for Aggression, which is not in the sample)
		private static Rectangle? PaintIconRow(Graphics g, Size size, DummyStyle style, ZoomAnchor anchor, List<Rectangle> obstacles)
		{
			OverlayLayout.IconRowPlan plan = OverlayLayout.IconRow(anchor, PreviewDummyPainter.IconCount, size.Width, size.Height, PreviewDummyPainter.BorderWidth, style.IconPercent, obstacles);
			Rectangle? union = null;
			for (int i = 0; i < plan.Icons.Count; i++)
			{
				Rectangle cell = plan.Icons[i];
				GameLogMarkerKind kind = PreviewDummyPainter.IconKinds[i % PreviewDummyPainter.IconKinds.Count];
				if (plan.AsDots)
				{
					MarkerIcon.DrawDot(g, cell, kind, Ui.CurrentPalette);
				}
				else
				{
					MarkerIcon.Draw(g, kind, cell, Ui.CurrentPalette, 0.0);
				}

				union = union.HasValue ? Rectangle.Union(union.Value, cell) : cell;
			}

			if (plan.HasMore)
			{
				MarkerIcon.DrawMore(g, plan.More, plan.Hidden, Ui.CurrentPalette);
				union = union.HasValue ? Rectangle.Union(union.Value, plan.More) : plan.More;
			}

			return union;
		}
	}
}

namespace EveOPreview.View.Controls
{
	// The control that shows the picture, read only: the dummy preview with every part at the place the settings hold, drawn as the
	// settings draw it (ShowPlaces gives it both; it holds no setting of its own). The Dummy preview window's DummyPreviewView is one with
	// the drag of a part between the cells on top; the "Where things sit" window's PreviewDummy one with the grid and its clicks
	internal class PreviewPartsView : Control, IBleedPulsed
	{
		private readonly Dictionary<LayoutPart, ZoomAnchor> _places = new Dictionary<LayoutPart, ZoomAnchor>();
		private readonly Dictionary<LayoutPart, Rectangle> _hits = new Dictionary<LayoutPart, Rectangle>();
		private DummyStyle _style = new DummyStyle();
		// The picture in three layers, so the glow's pulse draws them again without painting anything anew: the background, the bleed's
		// glow (none without a bleed) and the parts on nothing
		private Bitmap _picture;
		private Bitmap _glow;
		private Bitmap _parts;
		// The pulse's level the glow is drawn at: 1 (all of it) unless it pulses
		private double _level = 1.0;
		// The palette the picture was drawn with: the icon row takes the settings window's palette, so a theme change draws the picture again
		private UiPalette _paintedPalette;

		// The one timer of the glow's pulse (BleedGlowPulse.Shared), which a test replaces by its own
		internal BleedGlowPulse PulseSource { get; set; } = BleedGlowPulse.Shared;

		// The glow pulses now: a bleed is shown with the pulse on. It is driven only while the control is on the screen (UpdatePulse)
		internal bool IsPulsing => (this._glow != null) && this._style.BleedPulse;

		internal double GlowLevel => this._level;

		public PreviewPartsView()
		{
			this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
			foreach (LayoutPart part in Enum.GetValues(typeof(LayoutPart)))
			{
				this._places[part] = ZoomAnchor.NW;
			}
		}

		public IReadOnlyDictionary<LayoutPart, ZoomAnchor> Places => this._places;

		public void ShowPlaces(DummyStyle style, IReadOnlyDictionary<LayoutPart, ZoomAnchor> places)
		{
			this._style = style;
			foreach (KeyValuePair<LayoutPart, ZoomAnchor> pair in places)
			{
				this._places[pair.Key] = pair.Value;
			}

			this.RebuildPicture();
		}

		// The dummy as a bitmap of the given size, apart from the control: with every part on a made-up background, or only one part on
		// nothing (transparent), for the measurement of where its pixels are
		public Bitmap Render(Size size, LayoutPart? only)
		{
			Bitmap bitmap = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			using (Graphics g = Graphics.FromImage(bitmap))
			{
				PreviewDummyPainter.Paint(g, size, this._style, this._places, only, null);
			}

			return bitmap;
		}

		// The rectangle the part took in the picture, or null for a part with no pixels there (the zoom anchor, or a place the layout gives none)
		public Rectangle? HitOf(LayoutPart part)
		{
			return this._hits.TryGetValue(part, out Rectangle rect) ? rect : (Rectangle?)null;
		}

		// The part a click at the point would pick, or null: the one on top at that point. The zoom anchor has none
		public LayoutPart? PartAt(Point point)
		{
			foreach (LayoutPart part in PreviewDummyPainter.PickOrder())
			{
				if (this._hits.TryGetValue(part, out Rectangle rect) && rect.Contains(point))
				{
					return part;
				}
			}

			return null;
		}

		protected override void OnSizeChanged(EventArgs e)
		{
			base.OnSizeChanged(e);
			this.RebuildPicture();
		}

		private void RebuildPicture()
		{
			Size size = this.ClientSize;
			if ((size.Width <= 0) || (size.Height <= 0))
			{
				return;
			}

			this.DisposePicture();
			this._picture = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			this._paintedPalette = Ui.CurrentPalette;
			using (Graphics g = Graphics.FromImage(this._picture))
			{
				PreviewDummyPainter.PaintBackdrop(g, size);
			}

			this._glow = this._style.Bleed.HasValue ? PreviewDummyPainter.GlowPicture(size, this._style.Bleed.Value, this._style.BleedPulse) : null;
			this._parts = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			using (Graphics g = Graphics.FromImage(this._parts))
			{
				PreviewDummyPainter.PaintParts(g, size, this._style, this._places, null, this._hits);
			}

			this.UpdatePulse();
			this.Invalidate();
		}

		// The glow joins the pulse while it pulses on a control that is on the screen, and leaves it otherwise, at the top of its pulse
		private void UpdatePulse()
		{
			if (this.IsPulsing && this.Visible && this.IsHandleCreated)
			{
				this.PulseSource.Join(this);
				this._level = this.PulseSource.Level;
			}
			else
			{
				this.PulseSource.Leave(this);
				this._level = 1.0;
			}
		}

		// A step of the pulse: the layers are drawn again at the new level
		void IBleedPulsed.Pulse(double level)
		{
			this._level = level;
			this.Invalidate();
		}

		protected override void OnVisibleChanged(EventArgs e)
		{
			base.OnVisibleChanged(e);
			this.UpdatePulse();
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			this.UpdatePulse();
		}

		protected override void OnHandleDestroyed(EventArgs e)
		{
			this.PulseSource.Leave(this);
			base.OnHandleDestroyed(e);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			if ((this._picture != null) && !ReferenceEquals(this._paintedPalette, Ui.CurrentPalette))
			{
				this.RebuildPicture();
			}

			if (this._picture != null)
			{
				e.Graphics.DrawImageUnscaled(this._picture, 0, 0);
				if (this._glow != null)
				{
					PreviewDummyPainter.DrawGlow(e.Graphics, this._glow, this._level);
				}

				e.Graphics.DrawImageUnscaled(this._parts, 0, 0);
			}
		}

		private void DisposePicture()
		{
			this._picture?.Dispose();
			this._glow?.Dispose();
			this._parts?.Dispose();
			this._picture = null;
			this._glow = null;
			this._parts = null;
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this.PulseSource.Leave(this);
				this.DisposePicture();
			}

			base.Dispose(disposing);
		}
	}
}
