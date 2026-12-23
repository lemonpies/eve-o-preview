using System;
using System.Drawing;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// Where the DPS meter's block sits and how large its lines are, worked out without WinForms
	public static partial class OverlayLayout
	{
		// The lines' em in an icon's height, as the ISK counter's text has it, and the least em before the preview's size caps it
		private const float DamageTextEm = 0.62f;
		private const float DamageMinEm = 8f;

		// The lines' em for an icon row's size, made smaller until the block fits between the margins. measure gives the block's size at an em
		public static (float Em, Size Size) FitDamageText(int iconSize, int maxWidth, int maxHeight, Func<float, Size> measure)
		{
			float em = Math.Max(DamageMinEm, iconSize * DamageTextEm);
			Size size = measure(em);
			while (((size.Width > maxWidth) || (size.Height > maxHeight)) && (em > 1f))
			{
				float share = Math.Min((float)maxWidth / size.Width, (float)maxHeight / size.Height);
				em = Math.Max(1f, Math.Min(em - 0.5f, em * share));
				size = measure(em);
			}

			return (em, size);
		}

		// The block at its place, as far from the edge as the icon row is, and inside the preview; empty when the preview has no room
		public static Rectangle DamageText(PartPlace place, Size size, int width, int height, int borderWidth)
		{
			int margin = IconMargin(borderWidth);
			if ((size.Width > width) || (size.Height > height))
			{
				return Rectangle.Empty;
			}

			Point origin = OverlayLayout.LabelPlaceFree(place, width, height, size.Width, size.Height, margin)?.Origin ?? Point.Empty;
			return new Rectangle(Math.Max(0, Math.Min(origin.X, width - size.Width)), Math.Max(0, Math.Min(origin.Y, height - size.Height)), size.Width, size.Height);
		}
	}
}
