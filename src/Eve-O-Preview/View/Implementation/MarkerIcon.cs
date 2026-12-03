using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;

namespace EveOPreview.View
{
	// The game log markers' icons (game-log design, section 4, "Icon style"), drawn with GDI+: no image files of ours and no CCP art.
	// An icon is a small button-shaped box, as the settings window's own buttons are (flat fill, a 1 px border, square corners), with
	// a line glyph in a 16 by 16 design square (MarkerIcon.Shapes.cs) or a picture (MarkerIcon.Picture.cs) in it. Every colour comes
	// from the settings window's palette (UiPalette), so the icons follow its dark or light theme and no marker has a colour of its
	// own; the shape tells the markers apart. The box is opaque, so the icon reads on any client picture
	public static partial class MarkerIcon
	{
		// The markers that ask for attention (design 4: the ones with a place at the top of the order, and a border or the old
		// aggression dot) are drawn as the GUI draws a checked control: the accent colours. So are the status effects that are on
		// the client (status-effects design 3.1): the warp effects, the neutralizer and the nosferatu. All others are drawn as a plain
		// button
		public static bool IsUrgent(GameLogMarkerKind kind)
		{
			switch (kind)
			{
				case GameLogMarkerKind.Disconnected:
				case GameLogMarkerKind.Decloak:
				case GameLogMarkerKind.Aggression:
				case GameLogMarkerKind.WarpScramble:
				case GameLogMarkerKind.WarpDisruption:
				case GameLogMarkerKind.DidntWarp:
				case GameLogMarkerKind.NeutralizerOnYou:
				case GameLogMarkerKind.NosferatuOnYou:
					return true;
				default:
					return false;
			}
		}

		public static Color BoxBack(GameLogMarkerKind kind, UiPalette palette)
		{
			return MarkerIcon.IsUrgent(kind) ? palette.AccentSoft : palette.ButtonBack;
		}

		public static Color BoxBorder(GameLogMarkerKind kind, UiPalette palette)
		{
			return MarkerIcon.IsUrgent(kind) ? palette.Accent : palette.ButtonBorder;
		}

		public static Color GlyphColour(GameLogMarkerKind kind, UiPalette palette)
		{
			return MarkerIcon.IsUrgent(kind) ? palette.Accent : palette.BodyText;
		}

		// The default colour of the colour bleed (status-effects design 3.2) of a status effect on the client, from GameLogLayout's constants
		// (BleedLooks.DefaultRgb); null for every other kind. Under fire's is red, which is its alone, and the Decloak effect's the blue of
		// the Decloak marker's border: the colours their borders had. The profile may give each effect another
		public static Color? BleedColour(GameLogMarkerKind kind)
		{
			int? rgb = BleedLooks.DefaultRgb(kind);
			return rgb.HasValue ? MarkerIcon.Opaque(rgb.Value) : (Color?)null;
		}

		// The predefined colours a bleed can be given beside a free picker (the "from a predefined set or a color picker, I'd like to see
		// both versions"): one setting per effect holds either, written by its name for one of these and as "r, g, b" for any other colour.
		// A convenience for the Overlay page's control, not a setting of its own
		public static readonly IReadOnlyList<Color> BleedColourChoices = Array.AsReadOnly(new[]
		{
			Color.Red, Color.OrangeRed, Color.Orange, Color.Gold, Color.Yellow, Color.LimeGreen,
			Color.Cyan, Color.DeepSkyBlue, Color.RoyalBlue, Color.BlueViolet, Color.Magenta, Color.White
		});

		// The width of the border a marker asks for (GameLogMarker.WantsBorder), and its colour per kind: null for a kind that asks for none.
		// Constants and no settings (the design rule, 2026-11-21): the Alerts and markers card's colours and width style only the pipe's
		// alert now. The border is painted over the client's picture, not on the settings window, so it keeps its colours in either theme;
		// the values are the card's defaults, so a player who never changed them sees no difference
		public const int BorderWidth = 2;

		public static Color? BorderColour(GameLogMarkerKind kind)
		{
			return (kind == GameLogMarkerKind.Decloak) ? Color.DeepSkyBlue : (Color?)null;
		}

		private static Color Opaque(int rgb)
		{
			return Color.FromArgb(0xFF, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
		}

		// ring: for Aggression the ring's size from 1 (the whole marker has time left) to 0 (none); other icons ignore it
		public static void Draw(Graphics g, GameLogMarkerKind kind, Rectangle cell, UiPalette palette, double ring)
		{
			MarkerIcon.Draw(g, kind, cell, palette, ring, MarkerIcon.PictureOf(kind), 0.0, Color.Empty);
		}

		// The same with fade in [0, 1] (0 = full look, 1 = gone): shrinks toward the cell's centre and blends colours toward fadeTarget
		public static void Draw(Graphics g, GameLogMarkerKind kind, Rectangle cell, UiPalette palette, double ring, double fade, Color fadeTarget)
		{
			MarkerIcon.Draw(g, kind, cell, palette, ring, MarkerIcon.PictureOf(kind), fade, fadeTarget);
		}

		// The same with the picture the cell holds instead of the drawn glyph (null: the drawn glyph)
		public static void Draw(Graphics g, GameLogMarkerKind kind, Rectangle cell, UiPalette palette, double ring, Image picture)
		{
			MarkerIcon.Draw(g, kind, cell, palette, ring, picture, 0.0, Color.Empty);
		}

		// The same with a picture (null: drawn glyph) and fade in [0, 1]
		public static void Draw(Graphics g, GameLogMarkerKind kind, Rectangle cell, UiPalette palette, double ring, Image picture, double fade, Color fadeTarget)
		{
			double amount = MarkerIcon.ClampFade(fade);
			if (amount >= 1.0)
			{
				return;
			}

			Rectangle drawn = (amount > 0.0) ? MarkerIcon.ScaleCell(cell, 1.0 - amount) : cell;
			if ((drawn.Width <= 0) || (drawn.Height <= 0))
			{
				return;
			}

			Color back = MarkerIcon.BoxBack(kind, palette);
			Color border = MarkerIcon.BoxBorder(kind, palette);
			Color glyph = MarkerIcon.GlyphColour(kind, palette);
			if (amount > 0.0)
			{
				back = MarkerIcon.BlendColour(back, fadeTarget, amount);
				border = MarkerIcon.BlendColour(border, fadeTarget, amount);
				glyph = MarkerIcon.BlendColour(glyph, fadeTarget, amount);
			}

			GraphicsState saved = g.Save();
			try
			{
				MarkerIcon.DrawBox(g, drawn, back, border);
				if (picture != null)
				{
					MarkerIcon.DrawPicture(g, drawn, picture, amount, fadeTarget);
					return;
				}

				g.SmoothingMode = SmoothingMode.AntiAlias;
				g.TranslateTransform(drawn.X, drawn.Y);
				g.ScaleTransform(drawn.Width / DesignSize, drawn.Height / DesignSize);
				List<Shape> shapes = MarkerIcon.ShapesOf(kind, Math.Max(0.0, Math.Min(1.0, ring)));
				try
				{
					foreach (Shape shape in shapes)
					{
						shape.Draw(g, glyph);
					}
				}
				finally
				{
					foreach (Shape shape in shapes)
					{
						shape.Dispose();
					}
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		// Below the minimum size: a dot with the box's fill and a ring in the glyph's colour. It tells that a marker is there, and
		// whether it is urgent
		public static void DrawDot(Graphics g, Rectangle cell, GameLogMarkerKind kind, UiPalette palette)
		{
			MarkerIcon.DrawDot(g, cell, kind, palette, 0.0, Color.Empty);
		}

		public static void DrawDot(Graphics g, Rectangle cell, GameLogMarkerKind kind, UiPalette palette, double fade, Color fadeTarget)
		{
			double amount = MarkerIcon.ClampFade(fade);
			if (amount >= 1.0)
			{
				return;
			}

			Rectangle drawn = (amount > 0.0) ? MarkerIcon.ScaleCell(cell, 1.0 - amount) : cell;
			if ((drawn.Width <= 0) || (drawn.Height <= 0))
			{
				return;
			}

			Color back = MarkerIcon.BoxBack(kind, palette);
			Color glyph = MarkerIcon.GlyphColour(kind, palette);
			if (amount > 0.0)
			{
				back = MarkerIcon.BlendColour(back, fadeTarget, amount);
				glyph = MarkerIcon.BlendColour(glyph, fadeTarget, amount);
			}

			GraphicsState saved = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				float inset = Math.Min(0.75f, Math.Min(drawn.Width, drawn.Height) / 4f);
				RectangleF ring = new RectangleF(drawn.X + inset, drawn.Y + inset, drawn.Width - (2f * inset), drawn.Height - (2f * inset));
				float penWidth = (amount > 0.0) ? Math.Max(0.5f, 1.5f * (float)(1.0 - amount)) : 1.5f;
				using (Brush brush = new SolidBrush(back))
				using (Pen pen = new Pen(glyph, penWidth))
				{
					g.FillEllipse(brush, ring);
					g.DrawEllipse(pen, ring);
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		// The "+N" for the markers that had no room, as text in a plain button box
		public static void DrawMore(Graphics g, Rectangle cell, int hidden, UiPalette palette)
		{
			MarkerIcon.DrawMore(g, cell, hidden, palette, 0.0, Color.Empty);
		}

		public static void DrawMore(Graphics g, Rectangle cell, int hidden, UiPalette palette, double fade, Color fadeTarget)
		{
			double amount = MarkerIcon.ClampFade(fade);
			if (amount >= 1.0)
			{
				return;
			}

			Rectangle drawn = (amount > 0.0) ? MarkerIcon.ScaleCell(cell, 1.0 - amount) : cell;
			if ((drawn.Width <= 0) || (drawn.Height <= 0))
			{
				return;
			}

			Color back = palette.ButtonBack;
			Color border = palette.ButtonBorder;
			Color text = palette.BodyText;
			if (amount > 0.0)
			{
				back = MarkerIcon.BlendColour(back, fadeTarget, amount);
				border = MarkerIcon.BlendColour(border, fadeTarget, amount);
				text = MarkerIcon.BlendColour(text, fadeTarget, amount);
			}

			GraphicsState saved = g.Save();
			try
			{
				MarkerIcon.DrawBox(g, drawn, back, border);
				// DrawFittedText subtracts 2 * MoreTextPad (4 px) from width and scales by height
				if ((drawn.Width > 4) && (drawn.Height > 4))
				{
					MarkerIcon.DrawFittedText(g, "+" + hidden, drawn, text);
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		private static double ClampFade(double fade)
		{
			if (double.IsNaN(fade) || (fade <= 0.0))
			{
				return 0.0;
			}

			return (fade >= 1.0) ? 1.0 : fade;
		}

		private static Rectangle ScaleCell(Rectangle cell, double scale)
		{
			int width = (int)Math.Round(cell.Width * scale);
			int height = (int)Math.Round(cell.Height * scale);
			if ((width <= 0) || (height <= 0))
			{
				return Rectangle.Empty;
			}

			int x = cell.X + ((cell.Width - width) / 2);
			int y = cell.Y + ((cell.Height - height) / 2);
			return new Rectangle(x, y, width, height);
		}

		private static Color BlendColour(Color colour, Color target, double amount)
		{
			int r = (int)Math.Round(colour.R + ((target.R - colour.R) * amount));
			int g = (int)Math.Round(colour.G + ((target.G - colour.G) * amount));
			int b = (int)Math.Round(colour.B + ((target.B - colour.B) * amount));
			return Color.FromArgb(colour.A, MarkerIcon.ClampByte(r), MarkerIcon.ClampByte(g), MarkerIcon.ClampByte(b));
		}

		private static int ClampByte(int value)
		{
			return (value < 0) ? 0 : (value > 255) ? 255 : value;
		}

		// The box as the GUI draws a button (RatioLockToggle): the fill, and a 1 px border on the pixels of the cell's edge
		private static void DrawBox(Graphics g, Rectangle cell, Color back, Color border)
		{
			g.SmoothingMode = SmoothingMode.None;
			using (Brush brush = new SolidBrush(back))
			using (Pen pen = new Pen(border, 1f))
			{
				g.FillRectangle(brush, cell);
				if ((cell.Width >= 2) && (cell.Height >= 2))
				{
					g.DrawRectangle(pen, cell.X, cell.Y, cell.Width - 1, cell.Height - 1);
				}
			}
		}

		// One part of an icon: a stroked line or outline, or a filled shape
		private sealed class Shape : IDisposable
		{
			private readonly GraphicsPath _path;
			private readonly bool _fill;
			private readonly float _width;

			public Shape(GraphicsPath path, bool fill, float width)
			{
				this._path = path;
				this._fill = fill;
				this._width = width;
			}

			public void Draw(Graphics g, Color colour)
			{
				if (this._fill)
				{
					using (Brush brush = new SolidBrush(colour))
					{
						g.FillPath(brush, this._path);
					}

					return;
				}

				// The GUI's pens have flat ends; the joins are round so the corners of a polyline stay closed at 16 px
				using (Pen pen = new Pen(colour, this._width) { LineJoin = LineJoin.Round })
				{
					g.DrawPath(pen, this._path);
				}
			}

			public void Dispose()
			{
				this._path.Dispose();
			}
		}
	}
}
