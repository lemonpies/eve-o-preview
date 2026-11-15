using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.View
{
	// The Dotlan button's face: home style, as the intel button's, in the same box and colours: three systems of a star map and their
	// gates, the top one ringed as the system you are. No CCP symbol and no Dotlan logo is in it
	public static partial class MarkerIcon
	{
		// pressed: drawn as the GUI draws a checked control (the accent colours), for as long as the left button is down on it
		public static void DrawDotlanButton(Graphics g, Rectangle cell, UiPalette palette, bool pressed)
		{
			MarkerIcon.DrawButtonFace(g, cell, palette, pressed, MarkerIcon.StarMap);
		}

		// Three systems joined by their gates, and a ring round the top one
		private static List<Shape> StarMap()
		{
			return new List<Shape>
			{
				MarkerIcon.Line(8f, 5.5f, 4.5f, 11.5f, Fine),
				MarkerIcon.Line(8f, 5.5f, 11.5f, 10f, Fine),
				MarkerIcon.Line(4.5f, 11.5f, 11.5f, 10f, Fine),
				MarkerIcon.Ellipse(6.9f, 4.4f, 2.2f, 2.2f, true, 0f),
				MarkerIcon.Ellipse(3.4f, 10.4f, 2.2f, 2.2f, true, 0f),
				MarkerIcon.Ellipse(10.4f, 8.9f, 2.2f, 2.2f, true, 0f),
				MarkerIcon.Ellipse(5.5f, 3f, 5f, 5f, false, Fine)
			};
		}
	}
}
