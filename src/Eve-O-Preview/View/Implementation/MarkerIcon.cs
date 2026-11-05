using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The game log markers' icons (game-log design, section 4), drawn with GDI+: no image files and no CCP art. Each icon is a few
	// shapes in a 16 by 16 design square (MarkerIcon.Shapes.cs), drawn first with a dark outline and then in the marker's colour, so
	// it reads on any client picture, scaled to the cell it is given
	public static partial class MarkerIcon
	{
		// The colours the markers have of their own (design 4: Decloak has the existing alert colour of type 2, Under fire and
		// Aggression the aggression colour). Ratting idle has none proposed yet: a soft violet that may change
		public static readonly Color DisconnectedColour = Color.FromArgb(255, 90, 40);
		public static readonly Color AutopilotColour = Color.FromArgb(60, 200, 90);
		public static readonly Color OutOfAmmoColour = Color.FromArgb(255, 150, 30);
		public static readonly Color InviteColour = Color.FromArgb(70, 150, 255);
		public static readonly Color BountyColour = Color.FromArgb(255, 200, 40);
		public static readonly Color RattingIdleColour = Color.FromArgb(170, 150, 220);

		private static readonly Color Outline = Color.FromArgb(230, 16, 16, 16);

		// The extra width of the dark outline round a stroke, in design units
		private const float OutlineExtra = 2.2f;

		public static Color ColourOf(GameLogMarkerKind kind, Color decloak, Color aggression)
		{
			switch (kind)
			{
				case GameLogMarkerKind.Disconnected:
					return DisconnectedColour;
				case GameLogMarkerKind.Decloak:
					return decloak;
				case GameLogMarkerKind.UnderFire:
				case GameLogMarkerKind.Aggression:
					return aggression;
				case GameLogMarkerKind.OutOfAmmo:
					return OutOfAmmoColour;
				case GameLogMarkerKind.InviteFleet:
				case GameLogMarkerKind.InviteConversation:
					return InviteColour;
				case GameLogMarkerKind.AutopilotArrived:
					return AutopilotColour;
				case GameLogMarkerKind.BountyTicks:
					return BountyColour;
				default:
					return RattingIdleColour;
			}
		}

		// ring: for Aggression the ring's size from 1 (the whole marker has time left) to 0 (none); other icons ignore it
		public static void Draw(Graphics g, GameLogMarkerKind kind, Rectangle cell, Color colour, double ring)
		{
			GraphicsState saved = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				g.TranslateTransform(cell.X, cell.Y);
				g.ScaleTransform(cell.Width / DesignSize, cell.Height / DesignSize);
				List<Shape> shapes = MarkerIcon.ShapesOf(kind, Math.Max(0.0, Math.Min(1.0, ring)));
				try
				{
					foreach (Shape shape in shapes)
					{
						shape.DrawOutline(g);
					}

					foreach (Shape shape in shapes)
					{
						shape.DrawBody(g, colour);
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

		// Below the minimum size: the colour only
		public static void DrawDot(Graphics g, Rectangle cell, Color colour)
		{
			GraphicsState saved = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (Brush brush = new SolidBrush(colour))
				using (Pen pen = new Pen(Outline, 1f))
				{
					g.FillEllipse(brush, cell);
					g.DrawEllipse(pen, cell);
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		// The "+N" for the markers that had no room, as outlined text in the cell
		public static void DrawMore(Graphics g, Rectangle cell, int hidden)
		{
			GraphicsState saved = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (FontFamily family = new FontFamily(System.Drawing.Text.GenericFontFamilies.SansSerif))
				using (GraphicsPath text = new GraphicsPath())
				using (StringFormat format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
				using (Pen pen = new Pen(Outline, 2f) { LineJoin = LineJoin.Round })
				using (Brush brush = new SolidBrush(Color.White))
				{
					text.AddString("+" + hidden, family, (int)FontStyle.Bold, cell.Height * 0.62f, cell, format);
					g.DrawPath(pen, text);
					g.FillPath(brush, text);
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		// One part of an icon: a stroked line or outline, or a filled shape. Fixed is a colour that does not follow the marker's
		private sealed class Shape : IDisposable
		{
			private readonly GraphicsPath _path;
			private readonly bool _fill;
			private readonly float _width;
			private readonly Color? _fixed;

			public Shape(GraphicsPath path, bool fill, float width, Color? fixedColour)
			{
				this._path = path;
				this._fill = fill;
				this._width = width;
				this._fixed = fixedColour;
			}

			public void DrawOutline(Graphics g)
			{
				if (this._fixed.HasValue && this._fill)
				{
					return;
				}

				using (Pen pen = new Pen(Outline, this._width + OutlineExtra) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
				{
					g.DrawPath(pen, this._path);
				}
			}

			public void DrawBody(Graphics g, Color colour)
			{
				Color shown = this._fixed ?? colour;
				if (this._fill)
				{
					using (Brush brush = new SolidBrush(shown))
					{
						g.FillPath(brush, this._path);
					}

					return;
				}

				using (Pen pen = new Pen(shown, this._width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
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
