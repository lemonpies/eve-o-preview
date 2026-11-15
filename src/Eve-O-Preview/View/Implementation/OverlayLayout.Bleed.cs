using System;
using EveOPreview.Services.Implementation;

namespace EveOPreview.View
{
	// How much of the preview the colour bleed covers where (status-effects design 3.2), worked out without WinForms: an inset edge fade
	// with a faint wash over the whole preview. The numbers are GameLogLayout's (the reference preview of 230 x 129), and every width is
	// a fraction of the shorter side, so the look is the same at every size
	public static partial class OverlayLayout
	{
		// The ordered-dither matrix of 8 by 8 (0 to 63): a pixel is painted when its coverage is above its place in this. The overlay is a
		// colour-keyed window, so a pixel is either see-through or opaque and a translucent fill would hide the client: the opacity is
		// the share of the pixels painted in the colour, spread evenly
		private const int BleedDitherSize = 8;
		private static readonly int[,] BleedDither = OverlayLayout.BuildBleedDither();

		private static int[,] BuildBleedDither()
		{
			int[,] matrix = { { 0 } };
			for (int size = 1; size < OverlayLayout.BleedDitherSize; size *= 2)
			{
				int[,] next = new int[size * 2, size * 2];
				for (int row = 0; row < size; row++)
				{
					for (int column = 0; column < size; column++)
					{
						int value = matrix[row, column] * 4;
						next[row, column] = value;
						next[row, column + size] = value + 2;
						next[row + size, column] = value + 3;
						next[row + size, column + size] = value + 1;
					}
				}

				matrix = next;
			}

			return matrix;
		}

		// The fade's width in pixels at a preview of this size: a fraction of the shorter side, no less than the floor, and no more
		// than the ceiling, which wins on a preview so small that the two meet
		public static int BleedFadeWidth(int width, int height)
		{
			int shorter = Math.Max(0, Math.Min(width, height));
			int fade = (int)Math.Round(shorter * GameLogLayout.BleedFadeFraction, MidpointRounding.AwayFromZero);
			fade = Math.Max(fade, GameLogLayout.BleedFadeFloorPixels);
			return Math.Min(fade, (int)(shorter * GameLogLayout.BleedFadeCeilingFraction));
		}

		// The part of the fade next to the edge that keeps the full strength, in pixels: a fraction of the shorter side, and always
		// less than the fade, so the fall has somewhere to go
		public static int BleedSpreadWidth(int width, int height)
		{
			int shorter = Math.Max(0, Math.Min(width, height));
			int spread = (int)Math.Round(shorter * GameLogLayout.BleedSpreadFraction, MidpointRounding.AwayFromZero);
			return Math.Max(0, Math.Min(spread, OverlayLayout.BleedFadeWidth(width, height) - 1));
		}

		// The fade's strength at a pixel this far from the nearest edge (0 for the outermost pixel): the edge strength through the
		// spread, then down in a line to 0 where the fade ends
		public static double BleedFade(int distance, int fadeWidth, int spread)
		{
			if (distance < spread)
			{
				return GameLogLayout.BleedEdgeStrength;
			}

			if (distance >= fadeWidth)
			{
				return 0.0;
			}

			return GameLogLayout.BleedEdgeStrength * (fadeWidth - distance) / (fadeWidth - spread);
		}

		// The two layers together: the fade, then the wash over it
		public static double BleedCoverageOf(double fade)
		{
			return 1.0 - ((1.0 - fade) * (1.0 - GameLogLayout.BleedTint));
		}

		// Whether a pixel is painted at this coverage (0 to 1): the dither's place of the pixel is below it
		public static bool BleedPainted(int x, int y, double coverage)
		{
			int place = OverlayLayout.BleedDither[y % OverlayLayout.BleedDitherSize, x % OverlayLayout.BleedDitherSize];
			return coverage > ((place + 0.5) / (OverlayLayout.BleedDitherSize * OverlayLayout.BleedDitherSize));
		}
	}
}
