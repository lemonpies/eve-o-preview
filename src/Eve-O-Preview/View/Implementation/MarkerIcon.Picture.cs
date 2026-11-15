using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// A marker's icon cell holds a picture as well as a drawn glyph (game-log design 4, "Icon style"): the box is the same, the picture
	// takes the glyph's place. gives Decloak its official symbol this way, and does the same for the status effects
	public static partial class MarkerIcon
	{
		// The room between the box's border and a picture, in pixels at least, and an eighth of the cell otherwise
		private const int PictureMinInset = 2;

		// The pictures the markers' cells hold instead of their drawn glyphs, owned by MarkerIcon and never disposed by a caller. Only
		// Decloak has one (CCP's Cloaking Device symbol, Properties/Resources.resx), and so have the warp scramble, the warp disruption
		// (the Warp Scrambler and Warp Disruptor symbols) and both neutralizer kinds (the Energy Neutralizer symbol). The nosferatu kinds
		// have no official symbol and draw their own glyph, as do the other markers, and so does a kind whose picture is missing
		private static readonly Dictionary<GameLogMarkerKind, Image> Pictures = new Dictionary<GameLogMarkerKind, Image>
		{
			{ GameLogMarkerKind.Decloak, Properties.Resources.ResourceManager.GetObject("EveSymbolCloakingDevice") as Image },
			{ GameLogMarkerKind.WarpScramble, Properties.Resources.ResourceManager.GetObject("EveSymbolWarpScrambler") as Image },
			{ GameLogMarkerKind.WarpDisruption, Properties.Resources.ResourceManager.GetObject("EveSymbolWarpDisruptor") as Image },
			{ GameLogMarkerKind.NeutralizerOnYou, Properties.Resources.ResourceManager.GetObject("EveSymbolEnergyNeutralizer") as Image },
			{ GameLogMarkerKind.NeutralizerByYou, Properties.Resources.ResourceManager.GetObject("EveSymbolEnergyNeutralizer") as Image }
		};

		private static Image PictureOf(GameLogMarkerKind kind)
		{
			return MarkerIcon.Pictures.TryGetValue(kind, out Image picture) ? picture : null;
		}

		private static void DrawPicture(Graphics g, Rectangle cell, Image picture)
		{
			int inset = Math.Max(PictureMinInset, cell.Width / 8);
			Rectangle inner = Rectangle.Inflate(cell, -inset, -inset);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.InterpolationMode = InterpolationMode.HighQualityBicubic;
			g.DrawImage(picture, inner);
		}
	}
}
