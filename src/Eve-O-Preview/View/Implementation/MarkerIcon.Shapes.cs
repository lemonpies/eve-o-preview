using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The glyph of each icon, in a 16 by 16 design square, all in the one colour of the box (MarkerIcon.GlyphColour). The ink stays
	// inside 2.5 to 13.5, so the box's border and a little room are round it, as in the GUI's buttons
	public static partial class MarkerIcon
	{
		private const float DesignSize = 16f;

		// The line widths of the GUI's glyphs: its pens are 1.2 to 1.5 px (the push pin, the padlock)
		private const float Stroke = 1.4f;
		private const float Fine = 1.2f;

		private static List<Shape> ShapesOf(GameLogMarkerKind kind, double ring)
		{
			switch (kind)
			{
				case GameLogMarkerKind.Disconnected:
					return MarkerIcon.UnpluggedCable();
				case GameLogMarkerKind.Decloak:
					return MarkerIcon.Eye();
				case GameLogMarkerKind.AutopilotArrived:
					return MarkerIcon.FinishFlag();
				case GameLogMarkerKind.OutOfAmmo:
					return MarkerIcon.EmptyMagazine();
				case GameLogMarkerKind.InviteFleet:
				case GameLogMarkerKind.InviteConversation:
					return MarkerIcon.EnvelopeWithPlus();
				case GameLogMarkerKind.Aggression:
					return MarkerIcon.CrossedSwords(ring);
				case GameLogMarkerKind.UnderFire:
					return MarkerIcon.Crosshair();
				case GameLogMarkerKind.BountyTicks:
					return MarkerIcon.Coin();
				case GameLogMarkerKind.DidntWarp:
					return MarkerIcon.BarredChevrons();
				case GameLogMarkerKind.NeutralizerOnYou:
				case GameLogMarkerKind.NeutralizerByYou:
				case GameLogMarkerKind.NosferatuOnYou:
				case GameLogMarkerKind.NosferatuByYou:
					return MarkerIcon.DropIntoBolt();
				default:
					return MarkerIcon.Hourglass();
			}
		}

		private static Shape Line(float x1, float y1, float x2, float y2, float width)
		{
			GraphicsPath path = new GraphicsPath();
			path.AddLine(x1, y1, x2, y2);
			return new Shape(path, false, width);
		}

		private static Shape Lines(float width, params float[] points)
		{
			GraphicsPath path = new GraphicsPath();
			PointF[] list = new PointF[points.Length / 2];
			for (int i = 0; i < list.Length; i++)
			{
				list[i] = new PointF(points[2 * i], points[(2 * i) + 1]);
			}

			path.AddLines(list);
			return new Shape(path, false, width);
		}

		private static Shape Box(float x, float y, float w, float h, bool fill, float width)
		{
			GraphicsPath path = new GraphicsPath();
			path.AddRectangle(new RectangleF(x, y, w, h));
			return new Shape(path, fill, width);
		}

		private static Shape Ellipse(float x, float y, float w, float h, bool fill, float width)
		{
			GraphicsPath path = new GraphicsPath();
			path.AddEllipse(x, y, w, h);
			return new Shape(path, fill, width);
		}

		private static Shape Polygon(bool fill, float width, params float[] points)
		{
			GraphicsPath path = new GraphicsPath();
			PointF[] list = new PointF[points.Length / 2];
			for (int i = 0; i < list.Length; i++)
			{
				list[i] = new PointF(points[2 * i], points[(2 * i) + 1]);
			}

			path.AddPolygon(list);
			return new Shape(path, fill, width);
		}

		// Disconnected: a plug and a socket with a gap between them
		private static List<Shape> UnpluggedCable()
		{
			return new List<Shape>
			{
				MarkerIcon.Line(2.5f, 8f, 4.5f, 8f, Stroke),
				MarkerIcon.Box(4.5f, 5.5f, 2.5f, 5f, true, 0f),
				MarkerIcon.Line(7f, 6.8f, 8.8f, 6.8f, Fine),
				MarkerIcon.Line(7f, 9.2f, 8.8f, 9.2f, Fine),
				MarkerIcon.Box(10.5f, 5f, 3f, 6f, true, 0f)
			};
		}

		// Decloak: an eye
		private static List<Shape> Eye()
		{
			GraphicsPath lid = new GraphicsPath();
			lid.AddBezier(2.5f, 8f, 5.5f, 3.4f, 10.5f, 3.4f, 13.5f, 8f);
			lid.AddBezier(13.5f, 8f, 10.5f, 12.6f, 5.5f, 12.6f, 2.5f, 8f);
			lid.CloseFigure();
			return new List<Shape>
			{
				new Shape(lid, false, Stroke),
				MarkerIcon.Ellipse(6.1f, 6.1f, 3.8f, 3.8f, true, 0f)
			};
		}

		// Autopilot arrived: a chequered finish flag on a pole
		private static List<Shape> FinishFlag()
		{
			const float left = 4f;
			const float top = 3.5f;
			const float squareWidth = 8.5f / 3f;
			const float squareHeight = 2.75f;
			List<Shape> shapes = new List<Shape>
			{
				MarkerIcon.Line(left, 2.5f, left, 13.5f, Stroke),
				MarkerIcon.Box(left, top, 3 * squareWidth, 2 * squareHeight, false, Fine)
			};

			for (int row = 0; row < 2; row++)
			{
				for (int column = 0; column < 3; column++)
				{
					if (((row + column) % 2) == 0)
					{
						shapes.Add(MarkerIcon.Box(left + (column * squareWidth), top + (row * squareHeight), squareWidth, squareHeight, true, 0f));
					}
				}
			}

			return shapes;
		}

		// Out of ammo: a magazine with nothing in it, only its lips and spring left
		private static List<Shape> EmptyMagazine()
		{
			return new List<Shape>
			{
				MarkerIcon.Polygon(false, Stroke, 5f, 2.5f, 11f, 2.5f, 12f, 13.5f, 4f, 13.5f),
				MarkerIcon.Line(4.7f, 5.5f, 11.3f, 5.5f, Fine),
				MarkerIcon.Lines(Fine, 5.8f, 12f, 8f, 10f, 10.2f, 12f)
			};
		}

		// Invite: an envelope with a plus
		private static List<Shape> EnvelopeWithPlus()
		{
			return new List<Shape>
			{
				MarkerIcon.Box(2.5f, 6.5f, 9f, 7f, false, Stroke),
				MarkerIcon.Lines(Fine, 2.5f, 6.5f, 7f, 10f, 11.5f, 6.5f),
				MarkerIcon.Line(12f, 2.6f, 12f, 5.8f, Stroke),
				MarkerIcon.Line(10.4f, 4.2f, 13.6f, 4.2f, Stroke)
			};
		}

		// Aggression: crossed swords inside a ring that shrinks with the time the marker has left (ring 1 to 0)
		private static List<Shape> CrossedSwords(double ring)
		{
			float radius = 3.4f + (float)(2.1 * ring);
			return new List<Shape>
			{
				MarkerIcon.Ellipse(8f - radius, 8f - radius, 2f * radius, 2f * radius, false, Fine),
				MarkerIcon.Line(4.5f, 11.5f, 11.5f, 4.5f, Stroke),
				MarkerIcon.Line(11.5f, 11.5f, 4.5f, 4.5f, Stroke),
				MarkerIcon.Line(3.3f, 10.3f, 5.7f, 12.7f, Stroke),
				MarkerIcon.Line(12.7f, 10.3f, 10.3f, 12.7f, Stroke)
			};
		}

		// Under fire: a crosshair
		private static List<Shape> Crosshair()
		{
			return new List<Shape>
			{
				MarkerIcon.Ellipse(4f, 4f, 8f, 8f, false, Stroke),
				MarkerIcon.Line(8f, 2.5f, 8f, 5.8f, Stroke),
				MarkerIcon.Line(8f, 10.2f, 8f, 13.5f, Stroke),
				MarkerIcon.Line(2.5f, 8f, 5.8f, 8f, Stroke),
				MarkerIcon.Line(10.2f, 8f, 13.5f, 8f, Stroke),
				MarkerIcon.Ellipse(7.2f, 7.2f, 1.6f, 1.6f, true, 0f)
			};
		}

		// Bounty ticks: a coin, a ring inside a ring
		private static List<Shape> Coin()
		{
			return new List<Shape>
			{
				MarkerIcon.Ellipse(2.5f, 2.5f, 11f, 11f, false, Stroke),
				MarkerIcon.Ellipse(5.2f, 5.2f, 5.6f, 5.6f, false, Fine)
			};
		}

		// Nosferatu: a drop running into a bolt. It takes energy for you, so it reads as the opposite of the neutralizer's symbol. The
		// neutralizer kinds draw it only when their picture is missing
		private static List<Shape> DropIntoBolt()
		{
			GraphicsPath drop = new GraphicsPath();
			drop.AddLine(5.5f, 2.5f, 3.2f, 6.8f);
			drop.AddBezier(3.2f, 6.8f, 2.2f, 9.2f, 3.4f, 11.2f, 5.5f, 11.2f);
			drop.AddBezier(5.5f, 11.2f, 7.6f, 11.2f, 8.8f, 9.2f, 7.8f, 6.8f);
			drop.CloseFigure();
			return new List<Shape>
			{
				new Shape(drop, false, Stroke),
				MarkerIcon.Polygon(true, 0f, 11.5f, 2.5f, 8.5f, 8.2f, 10.8f, 8.2f, 9.5f, 13.5f, 13.5f, 6.8f, 11f, 6.8f)
			};
		}

		// Didn't warp: the two chevrons of a warp run (>>) with a bar across them
		private static List<Shape> BarredChevrons()
		{
			return new List<Shape>
			{
				MarkerIcon.Lines(Stroke, 3f, 4.5f, 6.5f, 8f, 3f, 11.5f),
				MarkerIcon.Lines(Stroke, 8f, 4.5f, 11.5f, 8f, 8f, 11.5f),
				MarkerIcon.Line(2.5f, 13.5f, 13.5f, 2.5f, Stroke)
			};
		}

		// Ratting idle: an hourglass
		private static List<Shape> Hourglass()
		{
			return new List<Shape>
			{
				MarkerIcon.Line(4f, 2.5f, 12f, 2.5f, Stroke),
				MarkerIcon.Line(4f, 13.5f, 12f, 13.5f, Stroke),
				MarkerIcon.Polygon(false, Fine, 5f, 3.2f, 11f, 3.2f, 8f, 8f, 11f, 12.8f, 5f, 12.8f, 8f, 8f),
				MarkerIcon.Polygon(true, 0f, 6.6f, 12.2f, 9.4f, 12.2f, 8f, 10f)
			};
		}
	}
}
