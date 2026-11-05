using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The shapes of each icon, in a 16 by 16 design square
	public static partial class MarkerIcon
	{
		private const float DesignSize = 16f;

		// The stroke widths: bold enough to read at 16 px
		private const float Bold = 1.7f;
		private const float Thin = 1.3f;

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
					return MarkerIcon.TickCoin();
				default:
					return MarkerIcon.Hourglass();
			}
		}

		private static Shape Line(float x1, float y1, float x2, float y2, float width)
		{
			GraphicsPath path = new GraphicsPath();
			path.AddLine(x1, y1, x2, y2);
			return new Shape(path, false, width, null);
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
			return new Shape(path, false, width, null);
		}

		private static Shape Box(float x, float y, float w, float h, bool fill, float width, Color? fixedColour = null)
		{
			GraphicsPath path = new GraphicsPath();
			path.AddRectangle(new RectangleF(x, y, w, h));
			return new Shape(path, fill, width, fixedColour);
		}

		private static Shape Ellipse(float x, float y, float w, float h, bool fill, float width, Color? fixedColour = null)
		{
			GraphicsPath path = new GraphicsPath();
			path.AddEllipse(x, y, w, h);
			return new Shape(path, fill, width, fixedColour);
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
			return new Shape(path, fill, width, null);
		}

		// Disconnected: a plug and a socket with a gap between them
		private static List<Shape> UnpluggedCable()
		{
			return new List<Shape>
			{
				MarkerIcon.Line(0.5f, 8f, 3f, 8f, Bold),
				MarkerIcon.Box(3f, 5f, 3.5f, 6f, true, 0f),
				MarkerIcon.Line(6.5f, 6.8f, 8.6f, 6.8f, Bold),
				MarkerIcon.Line(6.5f, 9.2f, 8.6f, 9.2f, Bold),
				MarkerIcon.Box(11f, 4.5f, 3f, 7f, true, 0f),
				MarkerIcon.Line(14f, 8f, 15.5f, 8f, Bold),
				MarkerIcon.Lines(Thin, 9.6f, 2.5f, 10.6f, 4.2f, 9.6f, 5f)
			};
		}

		// Decloak: an eye
		private static List<Shape> Eye()
		{
			GraphicsPath lid = new GraphicsPath();
			lid.AddBezier(1f, 8f, 5f, 2.2f, 11f, 2.2f, 15f, 8f);
			lid.AddBezier(15f, 8f, 11f, 13.8f, 5f, 13.8f, 1f, 8f);
			lid.CloseFigure();
			return new List<Shape>
			{
				new Shape(lid, false, Bold, null),
				MarkerIcon.Ellipse(5.6f, 5.6f, 4.8f, 4.8f, true, 0f)
			};
		}

		// Autopilot arrived: a chequered finish flag on a pole
		private static List<Shape> FinishFlag()
		{
			List<Shape> shapes = new List<Shape>
			{
				MarkerIcon.Line(3f, 1.5f, 3f, 15f, Bold),
				MarkerIcon.Box(3f, 2f, 10.5f, 7f, true, 0f)
			};

			Color dark = Color.FromArgb(24, 24, 24);
			for (int row = 0; row < 2; row++)
			{
				for (int column = 0; column < 3; column++)
				{
					if (((row + column) % 2) == 1)
					{
						shapes.Add(MarkerIcon.Box(3f + (column * 3.5f), 2f + (row * 3.5f), 3.5f, 3.5f, true, 0f, dark));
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
				MarkerIcon.Polygon(false, Bold, 4.5f, 2.5f, 11.5f, 2.5f, 12.5f, 14.5f, 3.5f, 14.5f),
				MarkerIcon.Line(4.2f, 5.5f, 11.8f, 5.5f, Thin),
				MarkerIcon.Lines(Thin, 5.5f, 13f, 8f, 11.2f, 10.5f, 13f)
			};
		}

		// Fleet invite: an envelope with a plus
		private static List<Shape> EnvelopeWithPlus()
		{
			return new List<Shape>
			{
				MarkerIcon.Box(0.8f, 5.5f, 11.4f, 8.5f, false, Bold),
				MarkerIcon.Lines(Thin, 0.8f, 5.5f, 6.5f, 10.2f, 12.2f, 5.5f),
				MarkerIcon.Line(13f, 0.8f, 13f, 5.8f, Bold),
				MarkerIcon.Line(10.5f, 3.3f, 15.5f, 3.3f, Bold)
			};
		}

		// Aggression: crossed swords inside a ring that shrinks with the time the marker has left (ring 1 to 0)
		private static List<Shape> CrossedSwords(double ring)
		{
			float radius = 4.6f + (float)(3.2 * ring);
			return new List<Shape>
			{
				MarkerIcon.Ellipse(8f - radius, 8f - radius, 2f * radius, 2f * radius, false, Thin),
				MarkerIcon.Line(3.5f, 12.5f, 12.5f, 3.5f, Bold),
				MarkerIcon.Line(12.5f, 12.5f, 3.5f, 3.5f, Bold),
				MarkerIcon.Line(2.8f, 9.8f, 6.2f, 13.2f, Bold),
				MarkerIcon.Line(13.2f, 9.8f, 9.8f, 13.2f, Bold)
			};
		}

		// Under fire: a crosshair
		private static List<Shape> Crosshair()
		{
			return new List<Shape>
			{
				MarkerIcon.Ellipse(3.2f, 3.2f, 9.6f, 9.6f, false, Bold),
				MarkerIcon.Line(8f, 0.8f, 8f, 5.2f, Bold),
				MarkerIcon.Line(8f, 10.8f, 8f, 15.2f, Bold),
				MarkerIcon.Line(0.8f, 8f, 5.2f, 8f, Bold),
				MarkerIcon.Line(10.8f, 8f, 15.2f, 8f, Bold),
				MarkerIcon.Ellipse(7f, 7f, 2f, 2f, true, 0f)
			};
		}

		// Bounty tick: a coin with a tick on it
		private static List<Shape> TickCoin()
		{
			Color dark = Color.FromArgb(40, 30, 10);
			GraphicsPath tick = new GraphicsPath();
			tick.AddLines(new[] { new PointF(5f, 8.2f), new PointF(7.2f, 10.5f), new PointF(11f, 5.6f) });
			return new List<Shape>
			{
				MarkerIcon.Ellipse(1.2f, 1.2f, 13.6f, 13.6f, true, 0f),
				MarkerIcon.Ellipse(3.6f, 3.6f, 8.8f, 8.8f, false, 1f, dark),
				new Shape(tick, false, Bold, dark)
			};
		}

		// Ratting idle: an hourglass
		private static List<Shape> Hourglass()
		{
			return new List<Shape>
			{
				MarkerIcon.Line(3f, 1.5f, 13f, 1.5f, Bold),
				MarkerIcon.Line(3f, 14.5f, 13f, 14.5f, Bold),
				MarkerIcon.Polygon(false, Thin, 4.2f, 2.2f, 11.8f, 2.2f, 8f, 8f, 11.8f, 13.8f, 4.2f, 13.8f, 8f, 8f),
				MarkerIcon.Polygon(true, 0f, 6.2f, 13f, 9.8f, 13f, 8f, 10.2f)
			};
		}
	}
}
