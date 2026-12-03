using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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
		// (the Warp Scrambler and Warp Disruptor symbols) and the neutralizer (the Energy Neutralizer symbol). The nosferatu has no
		// official symbol and draws its own glyph, as do the other markers, and so does a kind whose picture is missing
		private static readonly Dictionary<GameLogMarkerKind, Image> Pictures = new Dictionary<GameLogMarkerKind, Image>
		{
			{ GameLogMarkerKind.Decloak, Properties.Resources.ResourceManager.GetObject("EveSymbolCloakingDevice") as Image },
			{ GameLogMarkerKind.WarpScramble, Properties.Resources.ResourceManager.GetObject("EveSymbolWarpScrambler") as Image },
			{ GameLogMarkerKind.WarpDisruption, Properties.Resources.ResourceManager.GetObject("EveSymbolWarpDisruptor") as Image },
			{ GameLogMarkerKind.NeutralizerOnYou, Properties.Resources.ResourceManager.GetObject("EveSymbolEnergyNeutralizer") as Image }
		};

		private static Image PictureOf(GameLogMarkerKind kind)
		{
			return MarkerIcon.Pictures.TryGetValue(kind, out Image picture) ? picture : null;
		}

		private static void DrawPicture(Graphics g, Rectangle cell, Image picture, double fade, Color fadeTarget)
		{
			int inset = (fade > 0.0) ? Math.Min(cell.Width / 4, Math.Max(PictureMinInset, cell.Width / 8)) : Math.Max(PictureMinInset, cell.Width / 8);
			Rectangle inner = Rectangle.Inflate(cell, -inset, -inset);
			if ((inner.Width <= 0) || (inner.Height <= 0))
			{
				return;
			}

			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.InterpolationMode = InterpolationMode.HighQualityBicubic;
			if (fade <= 0.0)
			{
				g.DrawImage(picture, inner);
				return;
			}

			// Blend EVE-O's own icon picture toward the overlay's dark key colour (never a client window)
			float keep = (float)(1.0 - fade);
			float tr = (float)(fade * (fadeTarget.R / 255.0));
			float tg = (float)(fade * (fadeTarget.G / 255.0));
			float tb = (float)(fade * (fadeTarget.B / 255.0));
			ColorMatrix matrix = new ColorMatrix(new[]
			{
				new[] { keep, 0f, 0f, 0f, 0f },
				new[] { 0f, keep, 0f, 0f, 0f },
				new[] { 0f, 0f, keep, 0f, 0f },
				new[] { 0f, 0f, 0f, 1f, 0f },
				new[] { tr, tg, tb, 0f, 1f }
			});
			using (ImageAttributes attributes = new ImageAttributes())
			{
				attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
				g.DrawImage(picture, inner, 0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel, attributes);
			}
		}
	}
}
