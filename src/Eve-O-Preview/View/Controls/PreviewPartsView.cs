using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Services;
using EveOPreview.View.Controls;

// The drawn preview: the one picture of a preview with its parts, which the Overlay page hosts in a card and the "Where things sit on a
// preview…" window shows with its grid of cells (the drawing is the one the window had, moved here unchanged). The style and the
// painter keep the window's namespace, EveOPreview.View, where the window's tests reach them; the control is a control of the settings
// window, in EveOPreview.View.Controls with the others
namespace EveOPreview.View
{
	// How the dummy preview draws the parts the player has set up: the fonts, colours and sizes of the label, the system label and the
	// aggression marker as the Overlay page holds them, the icon size of the game log, and the alert border's colour and width
	internal sealed class DummyStyle
	{
		public Font Font { get; set; } = SystemFonts.DefaultFont;
		public Color Fore { get; set; } = Color.Orange;
		public Color Outline { get; set; } = Color.Black;
		public int OutlineSize { get; set; } = 1;
		public Font SystemFont { get; set; } = SystemFonts.DefaultFont;
		public Color SystemFore { get; set; } = Color.Orange;
		public Color SystemOutline { get; set; } = Color.Black;
		public int SystemOutlineSize { get; set; } = 1;
		public Color AggressionColor { get; set; } = Color.Red;
		public int AggressionSize { get; set; } = 20;
		public int IconPercent { get; set; } = OverlayLayout.DefaultSizePercent;
		public Color AlertColor { get; set; } = EveOPreview.Configuration.Implementation.ThumbnailLimits.AlertColorDecloakDefault;
		// 0 or less: no border
		public int AlertThickness { get; set; } = 2;
	}

	// The picture of a preview the view shows: a made-up background in code (never a client's picture, never a capture of anything) and
	// the parts drawn with EVE-O's own placement (OverlayLayout), at the places the settings hold. The overlay's own painter lives in the
	// preview's overlay window and cannot be called without one, so the drawing is written here from the same layout functions: the label
	// places, the aggression dot's and the cycle group X's places, and the icon row's plan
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
			LayoutPart.SystemName, LayoutPart.Label, LayoutPart.Name, LayoutPart.CycleGroup, LayoutPart.Aggression, LayoutPart.IconRow
		};

		// The three markers of the sample row, a sample and not a claim about which markers a player has on: Under fire is urgent (the accent
		// colours), the warp scramble is a status effect on the client (also accent, with the newest symbol), and Neutralizer by you is a
		// plain by-you marker (the plain button box)
		public static readonly IReadOnlyList<GameLogMarkerKind> IconKinds = new[]
		{
			GameLogMarkerKind.UnderFire, GameLogMarkerKind.WarpScramble, GameLogMarkerKind.NeutralizerByYou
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
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
			hits?.Clear();
			if (only == null)
			{
				PreviewDummyPainter.PaintBackground(g, size);
				PreviewDummyPainter.PaintAlertBorder(g, size, style);
			}

			Dictionary<LayoutPart, Rectangle> taken = new Dictionary<LayoutPart, Rectangle>();
			foreach (LayoutPart part in PreviewDummyPainter.DrawOrder)
			{
				if ((only != null) && (only != part))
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

		// What the icon row keeps off: the labels, the aggression dot and the cycle group X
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
			switch (part)
			{
				case LayoutPart.Name:
					return PreviewDummyPainter.PaintLabel(g, size, PreviewDummyPainter.NameSample, style.Font, style.Fore, style.Outline, style.OutlineSize, anchor);
				case LayoutPart.Label:
					return PreviewDummyPainter.PaintLabel(g, size, PreviewDummyPainter.LabelSample, style.Font, style.Fore, style.Outline, style.OutlineSize, anchor);
				case LayoutPart.SystemName:
					return PreviewDummyPainter.PaintLabel(g, size, PreviewDummyPainter.SystemSample, style.SystemFont, style.SystemFore, style.SystemOutline, style.SystemOutlineSize, anchor);
				case LayoutPart.CycleGroup:
					return PreviewDummyPainter.PaintCycleGroup(g, size, anchor);
				case LayoutPart.Aggression:
					return PreviewDummyPainter.PaintAggression(g, size, style, anchor);
				case LayoutPart.IconRow:
					return PreviewDummyPainter.PaintIconRow(g, size, style, anchor, obstacles);
				default:
					return null;
			}
		}

		// A neutral picture standing in for a client's: a dark gradient with a ship-like shape and a few stars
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

			int hullWidth = size.Width / 3;
			int hullHeight = size.Height / 6;
			Rectangle hull = new Rectangle((size.Width - hullWidth) / 2, (size.Height - hullHeight) / 2, hullWidth, hullHeight);
			using (Brush body = new SolidBrush(Color.FromArgb(120, 150, 160, 178)))
			{
				g.FillEllipse(body, hull);
			}

			using (Pen edge = new Pen(Color.FromArgb(150, 90, 100, 120)))
			{
				g.DrawEllipse(edge, hull);
				g.DrawRectangle(edge, 0, 0, size.Width - 1, size.Height - 1);
			}
		}

		// The alert border as the overlay paints it the moment an alert starts (ThumbnailOverlay.PaintAlert before its fade and its melt: the
		// whole rectangle, half opaque, with its glow), in the style's colour and width, as far in from the edges as the overlay puts it for a
		// border of BorderWidth. A still picture shows no fade and no lifetime. It goes under the parts, which keep their drawing. A width of
		// 0 or less draws no border: the picture is the one without it
		private static void PaintAlertBorder(Graphics g, Size size, DummyStyle style)
		{
			int width = style.AlertThickness;
			int inset = width + PreviewDummyPainter.BorderWidth + 1;
			Rectangle line = Rectangle.FromLTRB(inset, inset, size.Width - inset, size.Height - inset);
			if ((width <= 0) || (line.Width <= 0) || (line.Height <= 0))
			{
				return;
			}

			int alpha = (int)(255 * 0.5);
			for (int i = 5; i >= 1; i--)
			{
				using (Pen glow = new Pen(Color.FromArgb(alpha / (i * 3), style.AlertColor), width + (i * 2)))
				{
					g.DrawRectangle(glow, line);
				}
			}

			using (Pen pen = new Pen(Color.FromArgb(alpha, style.AlertColor), width))
			{
				g.DrawRectangle(pen, line);
			}
		}

		// A label as the overlay places it (OverlayLayout.LabelPlace), its text with the outline stamped round it. The style's font belongs to a
		// picker and the profile, which may have disposed it while the picker still shows it (the hosted preview draws on every change of a
		// picker, when the window drew only while it was open): the drawing uses a font of its own made from the name, size and style, which a
		// disposed font still gives, so a dead handle never reaches GDI+ (MeasureString failed with "Parameter is not valid")
		private static Rectangle? PaintLabel(Graphics g, Size size, string text, Font styleFont, Color fore, Color outline, int outlineSize, ZoomAnchor anchor)
		{
			using (Font font = new Font(styleFont.Name, styleFont.SizeInPoints, styleFont.Style))
			{
				return PreviewDummyPainter.PaintLabel(g, size, text, font, fore, outline, outlineSize, anchor, font.FontFamily);
			}
		}

		private static Rectangle? PaintLabel(Graphics g, Size size, string text, Font font, Color fore, Color outline, int outlineSize, ZoomAnchor anchor, FontFamily family)
		{
			SizeF measured = g.MeasureString(text, font, PointF.Empty, StringFormat.GenericTypographic);
			int width = (int)Math.Ceiling(measured.Width) + 1;
			int height = (int)Math.Ceiling(measured.Height);
			OverlayLayout.LabelSpot? spot = OverlayLayout.LabelPlace(anchor, size.Width, size.Height, width, height, OverlayLayout.LabelMargin);
			if (!spot.HasValue)
			{
				return null;
			}

			Point origin = spot.Value.Origin;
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

		// The aggression dot at its fullest (a new aggression): the glow rings and the dot, at the place OverlayLayout.AggressionDot gives
		private static Rectangle? PaintAggression(Graphics g, Size size, DummyStyle style, ZoomAnchor anchor)
		{
			int diameter = style.AggressionSize;
			int halfFull = diameter / 2;
			Point dot = OverlayLayout.AggressionDot(anchor, diameter, PreviewDummyPainter.BorderWidth, size.Width, size.Height);
			int alpha = (int)(255 * 0.5);
			for (int i = 5; i >= 1; i--)
			{
				int glow = diameter + (i * 4);
				using (Brush brush = new SolidBrush(Color.FromArgb(alpha / (i * 4), style.AggressionColor)))
				{
					g.FillEllipse(brush, dot.X - (glow / 2), dot.Y - (glow / 2) + halfFull, glow, glow);
				}
			}

			using (Brush brush = new SolidBrush(Color.FromArgb(alpha, style.AggressionColor)))
			{
				g.FillEllipse(brush, dot.X - halfFull, dot.Y, diameter, diameter);
			}

			int whole = diameter + 20;
			return new Rectangle(dot.X - (whole / 2), dot.Y - (whole / 2) + halfFull, whole, whole);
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
	// settings draw it (ShowPlaces gives it both; it holds no setting of its own). The Overlay page hosts one in a card; the window's
	// PreviewDummy is one with the grid of cells and the clicks that move a part on top
	internal class PreviewPartsView : Control
	{
		private readonly Dictionary<LayoutPart, ZoomAnchor> _places = new Dictionary<LayoutPart, ZoomAnchor>();
		private readonly Dictionary<LayoutPart, Rectangle> _hits = new Dictionary<LayoutPart, Rectangle>();
		private DummyStyle _style = new DummyStyle();
		private Bitmap _picture;
		// The palette the picture was drawn with: the icon row takes the settings window's palette, so a theme change draws the picture again
		private UiPalette _paintedPalette;

		public PreviewPartsView()
		{
			this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
			foreach (LayoutPart part in Enum.GetValues(typeof(LayoutPart)))
			{
				this._places[part] = ZoomAnchor.NW;
			}
		}

		public IReadOnlyDictionary<LayoutPart, ZoomAnchor> Places => this._places;

		// The size the view asks for where its host lays it out by its preferred size (the Overlay page's card, which the page's balance
		// measures before any layout has run): empty, the control's own size is the answer, as for the window's dummy
		public Size DesignSize { get; set; }

		public override Size GetPreferredSize(Size proposedSize)
		{
			return this.DesignSize.IsEmpty ? base.GetPreferredSize(proposedSize) : this.DesignSize;
		}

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

			this._picture?.Dispose();
			this._picture = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			this._paintedPalette = Ui.CurrentPalette;
			using (Graphics g = Graphics.FromImage(this._picture))
			{
				PreviewDummyPainter.Paint(g, size, this._style, this._places, null, this._hits);
			}

			this.Invalidate();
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
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._picture?.Dispose();
			}

			base.Dispose(disposing);
		}
	}
}
