using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using EveOPreview.View.Windowless;

namespace EveOPreview.View
{
	// The four corner marks round a status symbol, as the Status markers table's Symbol color tile and the Dummy preview draw them
	// (MarkerSlotElement), on whole pixels so they are crisp at every size; and where the picture or the glyph stands between them. No dark
	// halo: a preview's symbols have none, and the overlay's key colour would turn its faint pixels opaque. The dots and the "+N" have no marks
	public static partial class MarkerIcon
	{
		// The share of the slot's side the drawing leaves free on each side of a CCP picture (88 % of the slot) and of a glyph (78 %)
		private const float PictureInsetShare = 0.06f;
		private const float GlyphInsetShare = 0.11f;

		// The eight arms of a cell's marks: for each corner its across arm, then the rest of its down arm. No two of them meet, so a
		// see-through colour (a fading symbol's) is laid down once everywhere
		internal static Rectangle[] BracketArms(Rectangle cell)
		{
			int side = Math.Min(cell.Width, cell.Height);
			int thick = Math.Max(1, (int)Math.Round(side * MarkerSlotElement.Thickness / MarkerSlotElement.DrawnSide, MidpointRounding.AwayFromZero));
			int arm = Math.Max(thick + 1, (int)Math.Round(side * MarkerSlotElement.ArmShare, MidpointRounding.AwayFromZero));
			int rest = arm - thick;
			return new[]
			{
				new Rectangle(cell.Left, cell.Top, arm, thick), new Rectangle(cell.Left, cell.Top + thick, thick, rest),
				new Rectangle(cell.Right - arm, cell.Top, arm, thick), new Rectangle(cell.Right - thick, cell.Top + thick, thick, rest),
				new Rectangle(cell.Left, cell.Bottom - thick, arm, thick), new Rectangle(cell.Left, cell.Bottom - arm, thick, rest),
				new Rectangle(cell.Right - arm, cell.Bottom - thick, arm, thick), new Rectangle(cell.Right - thick, cell.Bottom - arm, thick, rest),
			};
		}

		// Drawn over the symbol, whole: a CCP picture's faint glow, which may reach under a mark, leaves the mark its colour and its alpha
		private static void DrawBracket(Graphics g, Rectangle cell, Color colour)
		{
			g.SmoothingMode = SmoothingMode.None;
			g.CompositingMode = CompositingMode.SourceCopy;
			using (Brush brush = new SolidBrush(colour))
			{
				g.FillRectangles(brush, MarkerIcon.BracketArms(cell));
			}
		}

		// Where a glyph stands in its cell
		private static Rectangle GlyphBox(Rectangle cell) => MarkerIcon.InsetBy(cell, GlyphInsetShare);

		// Where a CCP picture stands in its cell
		private static Rectangle PictureBox(Rectangle cell) => MarkerIcon.InsetBy(cell, PictureInsetShare);

		private static Rectangle InsetBy(Rectangle cell, float share)
		{
			int inset = Math.Max(1, (int)Math.Round(cell.Width * share, MidpointRounding.AwayFromZero));
			return Rectangle.Inflate(cell, -inset, -inset);
		}
	}
}
