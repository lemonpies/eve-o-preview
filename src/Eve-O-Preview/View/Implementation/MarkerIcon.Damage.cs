using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View
{
	// The DPS meter's lines: bold text with a 1 px black outline and no box. Measured from the paths, so the block is known without a Graphics
	public static partial class MarkerIcon
	{
		public static readonly Color DamageIncomingColour = Color.FromArgb(239, 68, 68);
		public static readonly Color DamageOutgoingColour = Color.FromArgb(34, 211, 238);

		private const float DamageLineFactor = 1.2f;
		private const int DamagePad = 2;
		private const float DamageOutline = 1f;
		// The block is never narrower than this reading, so its lines hold still while the numbers change
		private const string DamageWidestUsual = "OUT 88.8K";

		public static Size MeasureDamage(IReadOnlyList<string> lines, float em)
		{
			float width = MarkerIcon.DamageLineWidth(MarkerIcon.DamageWidestUsual, em);
			foreach (string line in lines)
			{
				width = Math.Max(width, MarkerIcon.DamageLineWidth(line, em));
			}

			return new Size((int)Math.Ceiling(width) + (2 * DamagePad), MarkerIcon.DamageLineHeight(em) * lines.Count);
		}

		// The lines one under another from the box's top left, each in its colour over its outline
		public static void DrawDamage(Graphics g, IReadOnlyList<(string Text, Color Colour)> lines, Rectangle box, float em)
		{
			GraphicsState saved = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (Pen outline = new Pen(Color.Black, 2f * DamageOutline) { LineJoin = LineJoin.Round })
				{
					for (int i = 0; i < lines.Count; i++)
					{
						using (GraphicsPath path = MarkerIcon.DamagePath(lines[i].Text, em))
						using (Brush brush = new SolidBrush(lines[i].Colour))
						using (Matrix move = new Matrix())
						{
							move.Translate(box.X + DamagePad - path.GetBounds().X, box.Y + (i * MarkerIcon.DamageLineHeight(em)));
							path.Transform(move);
							g.DrawPath(outline, path);
							g.FillPath(brush, path);
						}
					}
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		private static int DamageLineHeight(float em)
		{
			return (int)Math.Ceiling(em * DamageLineFactor) + (int)DamageOutline;
		}

		private static float DamageLineWidth(string text, float em)
		{
			using (GraphicsPath path = MarkerIcon.DamagePath(text, em))
			{
				return path.GetBounds().Width + (2f * DamageOutline);
			}
		}

		private static GraphicsPath DamagePath(string text, float em)
		{
			GraphicsPath path = new GraphicsPath();
			using (FontFamily family = new FontFamily(System.Drawing.Text.GenericFontFamilies.SansSerif))
			{
				path.AddString(text, family, (int)FontStyle.Bold, em, PointF.Empty, StringFormat.GenericTypographic);
			}

			return path;
		}
	}
}
