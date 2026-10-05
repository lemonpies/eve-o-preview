using System;

namespace EveOPreview.View
{
	// What opacity a preview is set to, without WinForms. The settings window offers 20% to 100% in steps of 1%, and a
	// preview shows what is asked: only a change too small to see (below half a step) is left out, so a refresh that asks
	// for the same value again doesn't set it again
	public static class PreviewOpacity
	{
		public const double EPSILON = 0.005;

		// The opacity to set, or null when the preview shows it already
		public static double? Next(double requested, double current)
		{
			if (requested > 1.0)
			{
				requested = 1.0;
			}

			return (Math.Abs(requested - current) < PreviewOpacity.EPSILON) ? (double?)null : requested;
		}
	}
}
