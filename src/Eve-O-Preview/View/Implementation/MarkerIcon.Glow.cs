using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View
{
	// The glow of the intel and the Dotlan buttons after a press, drawn over the face: a band of colour along the box's edge that fades
	// towards the glyph, and a faint tint of the whole box, both as strong as the glow is now. Green and red are fixed, like the status
	// markers' colours: a lighter pair on a dark palette's button and a deeper pair on a light one's, so both read
	public static partial class MarkerIcon
	{
		// The band's alpha at its outer edge and the tint's, at full strength
		private const int GlowEdgeAlpha = 230;
		private const int GlowTintAlpha = 48;

		// strength: 0 draws nothing, 1 the full glow
		public static void DrawButtonGlow(Graphics g, Rectangle cell, UiPalette palette, ButtonGlow glow, float strength)
		{
			if ((glow == ButtonGlow.None) || (strength <= 0f))
			{
				return;
			}

			float full = Math.Min(1f, strength);
			Color colour = MarkerIcon.GlowColour(palette, glow);
			GraphicsState saved = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.None;
				using (Brush tint = new SolidBrush(Color.FromArgb((int)Math.Round(GlowTintAlpha * full), colour)))
				{
					g.FillRectangle(tint, cell);
				}

				int band = Math.Max(2, Math.Min(cell.Width, cell.Height) / 6);
				for (int ring = 0; ring < band; ring++)
				{
					float outer = (band - ring) / (float)band;
					using (Pen pen = new Pen(Color.FromArgb((int)Math.Round(GlowEdgeAlpha * full * outer * outer), colour), 1f))
					{
						g.DrawRectangle(pen, cell.X + ring, cell.Y + ring, cell.Width - 1 - (2 * ring), cell.Height - 1 - (2 * ring));
					}
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		// Green for Success, red for Refusal, by the brightness of the palette's button
		internal static Color GlowColour(UiPalette palette, ButtonGlow glow)
		{
			bool dark = palette.ButtonBack.GetBrightness() < 0.5f;
			if (glow == ButtonGlow.Success)
			{
				return dark ? Color.FromArgb(74, 222, 128) : Color.FromArgb(22, 163, 74);
			}

			return dark ? Color.FromArgb(248, 113, 113) : Color.FromArgb(220, 38, 38);
		}
	}
}
