using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View
{
	// The side menu's page icons: the redesign, drawn on a 12x12 grid with a 1.2 stroke, round caps and joins. The grid is scaled
	// to the icon's rectangle, so the stroke grows with the icon and it looks the same at every DPI.
	public partial class MainForm
	{
		private static readonly PointF[] OverlayFramePoints =
		{
			new PointF(2.7f, 0.9f),
			new PointF(11.2f, 0.9f),
			new PointF(11.2f, 9.1f),
			new PointF(9.3f, 11.1f),
			new PointF(0.8f, 11.1f),
			new PointF(0.8f, 2.8f)
		};

		private static readonly PointF[] IntelArrowHeadPoints =
		{
			new PointF(7.9f, 1.7f),
			new PointF(10.9f, 1.7f),
			new PointF(10.9f, 4.7f)
		};

		private static readonly PointF[] ProfilesFolderPoints =
		{
			new PointF(0.8f, 2.0f),
			new PointF(4.7f, 2.0f),
			new PointF(6.1f, 3.6f),
			new PointF(11.2f, 3.6f),
			new PointF(11.2f, 8.9f),
			new PointF(9.6f, 10.5f),
			new PointF(0.8f, 10.5f)
		};

		private static readonly PointF[] AboutBadgePoints =
		{
			new PointF(2.8f, 0.8f),
			new PointF(11.2f, 0.8f),
			new PointF(11.2f, 9.2f),
			new PointF(9.2f, 11.2f),
			new PointF(0.8f, 11.2f),
			new PointF(0.8f, 2.8f)
		};

		private static void DrawV6Glyph(Graphics g, string pageName, Rectangle r, Color color)
		{
			GraphicsState state = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				g.PixelOffsetMode = PixelOffsetMode.HighQuality;
				g.SetClip(r);
				g.TranslateTransform(r.X, r.Y);
				float scale = r.Width / 12f;
				g.ScaleTransform(scale, scale);

				// The pen is 1.2 on the grid; the transform makes it 1.2 * r.Width / 12 on the device
				using Pen pen = new Pen(color, 1.2f)
				{
					StartCap = LineCap.Round,
					EndCap = LineCap.Round,
					LineJoin = LineJoin.Round
				};
				using SolidBrush brush = new SolidBrush(color);

				switch (pageName)
				{
					case "ProfileGeneralTabPage": // toggle switches
						DrawRoundRect(g, pen, 0.8f, 1.1f, 10.4f, 4.0f, 2.0f);
						g.FillEllipse(brush, 7.7f, 2.2f, 1.8f, 1.8f);
						DrawRoundRect(g, pen, 0.8f, 6.9f, 10.4f, 4.0f, 2.0f);
						g.FillEllipse(brush, 2.5f, 8.0f, 1.8f, 1.8f);
						break;

					case "CharactersTabPage": // multibox duo
						g.DrawEllipse(pen, 2.65f, 1.75f, 3.7f, 3.7f);
						g.DrawArc(pen, 0.8f, 7.1f, 7.4f, 7.4f, 180.0f, 180.0f);
						g.DrawEllipse(pen, 7.35f, 2.95f, 2.7f, 2.7f);
						g.DrawArc(pen, 5.8f, 7.4f, 5.6f, 6.0f, 285.0f, 75.0f);
						break;

					case "ThumbnailTabPage": // widescreen 2x2 tiles
						DrawRoundRect(g, pen, 0.6f, 1.3f, 4.6f, 3.8f, 0.6f);
						DrawRoundRect(g, pen, 6.8f, 1.3f, 4.6f, 3.8f, 0.6f);
						DrawRoundRect(g, pen, 0.6f, 6.9f, 4.6f, 3.8f, 0.6f);
						DrawRoundRect(g, pen, 6.8f, 6.9f, 4.6f, 3.8f, 0.6f);
						break;

					case "OverlayTabPage": // preview frame with status badges
						g.DrawPolygon(pen, OverlayFramePoints);
						FillRoundRect(g, brush, 5.5f, 2.6f, 1.8f, 1.8f, 0.35f);
						FillRoundRect(g, brush, 7.9f, 2.6f, 1.8f, 1.8f, 0.35f);
						g.DrawLine(pen, 2.5f, 8.7f, 6.3f, 8.7f);
						break;

					case IntelPage: // intel lines and arrow
						g.DrawLine(pen, 0.8f, 3.0f, 4.8f, 3.0f);
						g.DrawLine(pen, 0.8f, 6.2f, 5.8f, 6.2f);
						g.DrawLine(pen, 0.8f, 9.4f, 9.4f, 9.4f);
						g.DrawLine(pen, 7.0f, 5.6f, 10.9f, 1.7f);
						g.DrawLines(pen, IntelArrowHeadPoints);
						break;

					case "ProfilesTabPage": // chamfered folder
						g.DrawPolygon(pen, ProfilesFolderPoints);
						break;

					case "GeneralTabPage": // setup: hex gear
						g.DrawEllipse(pen, 2.5f, 2.5f, 7.0f, 7.0f);
						g.FillEllipse(brush, 4.9f, 4.9f, 2.2f, 2.2f);
						g.DrawLine(pen, 9.5f, 6.0f, 11.2f, 6.0f);
						g.DrawLine(pen, 0.8f, 6.0f, 2.5f, 6.0f);
						g.DrawLine(pen, 7.75f, 2.97f, 8.6f, 1.5f);
						g.DrawLine(pen, 4.25f, 2.97f, 3.4f, 1.5f);
						g.DrawLine(pen, 7.75f, 9.03f, 8.6f, 10.5f);
						g.DrawLine(pen, 4.25f, 9.03f, 3.4f, 10.5f);
						break;

					case "AboutTabPage":
					default: // chamfered info badge
						g.DrawPolygon(pen, AboutBadgePoints);
						g.DrawLine(pen, 6.0f, 5.4f, 6.0f, 9.0f);
						g.FillEllipse(brush, 5.2f, 2.4f, 1.6f, 1.6f);
						break;
				}
			}
			finally
			{
				g.Restore(state);
			}
		}

		private static void DrawRoundRect(Graphics g, Pen pen, float x, float y, float w, float h, float r)
		{
			using GraphicsPath path = BuildRoundRectPath(x, y, w, h, r);
			g.DrawPath(pen, path);
		}

		private static void FillRoundRect(Graphics g, Brush brush, float x, float y, float w, float h, float r)
		{
			using GraphicsPath path = BuildRoundRectPath(x, y, w, h, r);
			g.FillPath(brush, path);
		}

		private static GraphicsPath BuildRoundRectPath(float x, float y, float w, float h, float r)
		{
			float maxR = MathF.Min(w, h) * 0.5f;
			float clampedR = MathF.Min(r, maxR);
			float d = clampedR * 2f;
			GraphicsPath path = new GraphicsPath();

			// A horizontal capsule (h == 2 * r, the toggle switches) would give zero-length vertical segments
			if (MathF.Abs(h - d) < 0.001f && w > d)
			{
				path.AddArc(x, y, d, d, 90f, 180f);
				path.AddArc(x + w - d, y, d, d, 270f, 180f);
				path.CloseFigure();
				return path;
			}

			path.AddArc(x, y, d, d, 180f, 90f);
			path.AddArc(x + w - d, y, d, d, 270f, 90f);
			path.AddArc(x + w - d, y + h - d, d, d, 0f, 90f);
			path.AddArc(x, y + h - d, d, d, 90f, 90f);
			path.CloseFigure();
			return path;
		}
	}
}
