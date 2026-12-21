using System;
using System.Drawing;

namespace EveOPreview.View
{
	// A symbol colour the player set (or the drawn default, white for the information statuses) is chosen on the dark theme's box; in the
	// light theme's box the same white is a white square with no shape in it. The glyph keeps the player's colour wherever it reads in the
	// box, and is taken toward black or white, whichever the box is further from, only as far as it needs to read
	public static partial class MarkerIcon
	{
		// The least contrast ratio (WCAG's relative luminance) a symbol colour keeps against its box's fill
		public const double MinContrast = 2.5;

		private const double StepSize = 0.05;

		public static Color Legible(Color symbol, Color back)
		{
			if (MarkerIcon.ContrastOf(symbol, back) >= MarkerIcon.MinContrast)
			{
				return symbol;
			}

			Color target = (MarkerIcon.LuminanceOf(back) > 0.18) ? Color.Black : Color.White;
			Color best = symbol;
			for (double amount = MarkerIcon.StepSize; amount <= 1.0 + 1e-9; amount += MarkerIcon.StepSize)
			{
				best = MarkerIcon.BlendColour(symbol, target, Math.Min(1.0, amount));
				if (MarkerIcon.ContrastOf(best, back) >= MarkerIcon.MinContrast)
				{
					break;
				}
			}

			return best;
		}

		public static double ContrastOf(Color a, Color b)
		{
			double x = MarkerIcon.LuminanceOf(a);
			double y = MarkerIcon.LuminanceOf(b);
			return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
		}

		private static double LuminanceOf(Color colour)
		{
			return (0.2126 * MarkerIcon.Linear(colour.R)) + (0.7152 * MarkerIcon.Linear(colour.G)) + (0.0722 * MarkerIcon.Linear(colour.B));
		}

		private static double Linear(byte channel)
		{
			double value = channel / 255.0;
			return (value <= 0.03928) ? (value / 12.92) : Math.Pow((value + 0.055) / 1.055, 2.4);
		}
	}
}
