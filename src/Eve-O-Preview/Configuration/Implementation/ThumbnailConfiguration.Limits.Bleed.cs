namespace EveOPreview.Configuration.Implementation
{
	// The bleeds' limits on their own (the reader's tests compile them with the bleed's painter, without the rest of the limits)
	public static partial class ThumbnailLimits
	{
		// The bleeds' two Strength sliders (the Status markers tab). X, the reach: how far the colour washes over the whole preview, a fraction
		// of the shorter side, a light tint by default, none at the least (3 of the reference preview's 129 px) and the whole
		// preview tinted at the most (OverlayLayout.GlowWashAlpha). Y, the strength of the frame at the edge: in whole 64ths (the cells of the
		// dither the overlay painted earlier), from 1 to all 64, 14 of them by default; the frame's width follows it. The mock-up's look is at
		// numbers of its own (GameLogLayout.BleedFadeFraction and BleedEdgeStrength), which the defaults don't move
		public const double BleedReachDefault = 0.136;
		public const double BleedReachMin = 3.0 / 129;
		public const double BleedReachMax = 0.30;
		public const double BleedStrengthDefault = 0.215625;
		public const int BleedStrengthCells = 64;

		// A reach held to its range; a number that is none (NaN, from a hand-edited file) is the default
		public static double BleedReachOf(double reach)
		{
			return double.IsNaN(reach) ? ThumbnailLimits.BleedReachDefault : System.Math.Max(ThumbnailLimits.BleedReachMin, System.Math.Min(reach, ThumbnailLimits.BleedReachMax));
		}

		// How many of the dither's 64 cells a strength painted at the edge: the 8 x 8 matrix held each place from 0 to 63 once, and a cell
		// was painted when the strength was above its place's middle, (place + 0.5) / 64
		public static int BleedEdgeCells(double strength)
		{
			int cells = 0;
			for (int place = 0; place < ThumbnailLimits.BleedStrengthCells; place++)
			{
				if (strength > ((place + 0.5) / ThumbnailLimits.BleedStrengthCells))
				{
					cells++;
				}
			}

			return cells;
		}

		// A strength rounded to whole cells, from 1 of 64 to all of them, the Y slider's 64 steps. A step is a whole cell from the default
		// (14 cells), so the default stays the constant exactly and every other value has its own count of cells. NaN is the default
		public static double BleedStrengthOf(double strength)
		{
			if (double.IsNaN(strength))
			{
				return ThumbnailLimits.BleedStrengthDefault;
			}

			int cells = System.Math.Max(1, System.Math.Min(ThumbnailLimits.BleedEdgeCells(strength), ThumbnailLimits.BleedStrengthCells));
			int steps = cells - ThumbnailLimits.BleedEdgeCells(ThumbnailLimits.BleedStrengthDefault);
			return (steps == 0) ? ThumbnailLimits.BleedStrengthDefault : ThumbnailLimits.BleedStrengthDefault + ((double)steps / ThumbnailLimits.BleedStrengthCells);
		}
	}
}
