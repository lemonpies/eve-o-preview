using EveOPreview.View.Implementation;
using System;
using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.View
{
	// The labels' fonts in pixels: the preview and everything else on its overlay are drawn in physical pixels whatever the scaling, and
	// WinForms draws a font given in points at the system DPI, the primary monitor's scaling when EVE-O starts (1.5 times as large at
	// 150 %). It follows no monitor after that: the labels are never visible, so they have no window a DPI change would reach. Each label
	// gets a pixel font of the size the points have at 96 DPI, as the Dummy preview measures with (PreviewsDummyWindow), so at 100 % it is
	// drawn exactly as the font in points was
	public partial class ThumbnailOverlay
	{
		// The pixel fonts the overlay made for its labels, one per label, disposed when replaced and with the overlay. The caller's
		// fonts and the designer's first fonts are never in it, and never disposed here
		private readonly Dictionary<BorderLabel, Font> _ownedLabelFonts = new Dictionary<BorderLabel, Font>();

		// The font's size in pixels at 96 DPI: a pixel font's own size, any other unit's size in points at 96 / 72 pixels a point, less a
		// hundredth. WinForms gives GDI the system DPI times the font's points / 72, rounded up, and works a pixel font's points out from its
		// height in single precision: at 125 % a font of exactly 12 px comes back as 12.0000005 and would be drawn at 13
		private static float LabelPixelSize(Font font)
		{
			return (font.Unit == GraphicsUnit.Pixel) ? font.Size : Math.Max(1F, (font.SizeInPoints * (96F / 72F)) - 0.01F);
		}

		private void SetLabelFont(BorderLabel label, Font font)
		{
			float pixels = ThumbnailOverlay.LabelPixelSize(font);
			Font current = label.Font;
			if ((current.Unit == GraphicsUnit.Pixel) && (current.Size == pixels) && (current.Style == font.Style) && (current.Name == font.Name)
				&& (current.GdiCharSet == font.GdiCharSet))
			{
				return;
			}

			// Only the unit and the size change: the family, the style and the character set are the caller's
			Font pixelFont = new Font(font.FontFamily, pixels, font.Style, GraphicsUnit.Pixel, font.GdiCharSet, font.GdiVerticalFont);
			label.Font = pixelFont;
			if (this._ownedLabelFonts.TryGetValue(label, out Font previous))
			{
				previous.Dispose();
			}

			this._ownedLabelFonts[label] = pixelFont;
		}

		private void DisposeLabelFonts()
		{
			foreach (Font font in this._ownedLabelFonts.Values)
			{
				font.Dispose();
			}

			this._ownedLabelFonts.Clear();
		}
	}
}
