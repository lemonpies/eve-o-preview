using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// A marker's icon cell holds a picture or a glyph of the one icon registry, as the Dummy preview's symbol block draws them: CCP's
	// pictures for the warp scramble, the warp disruption, the neutralizer, the nosferatu and the ECM jam, the marker glyphs for every other
	// status
	public static partial class MarkerIcon
	{
		// The room between the box's border and a picture or glyph, in pixels at least, and an eighth of the cell otherwise
		private const int PictureMinInset = 2;

		private static readonly Dictionary<GameLogMarkerKind, Windowless.PictureName> PictureNames = new Dictionary<GameLogMarkerKind, Windowless.PictureName>
		{
			{ GameLogMarkerKind.WarpScramble, Windowless.PictureName.CcpScrambler },
			{ GameLogMarkerKind.WarpDisruption, Windowless.PictureName.CcpDisruptor },
			{ GameLogMarkerKind.NeutralizerOnYou, Windowless.PictureName.CcpNeutralizer },
			{ GameLogMarkerKind.NosferatuOnYou, Windowless.PictureName.CcpNosferatu },
			{ GameLogMarkerKind.EcmJammed, Windowless.PictureName.CcpEcm },
		};

		// The pictures read once from the registry, owned by MarkerIcon and never disposed by a caller
		private static readonly Dictionary<GameLogMarkerKind, Image> Pictures = new Dictionary<GameLogMarkerKind, Image>();

		private static Image PictureOf(GameLogMarkerKind kind)
		{
			if (!MarkerIcon.PictureNames.TryGetValue(kind, out Windowless.PictureName name))
			{
				return null;
			}

			lock (MarkerIcon.Pictures)
			{
				if (!MarkerIcon.Pictures.TryGetValue(kind, out Image picture))
				{
					picture = Windowless.IconRegistry.Picture(name);
					MarkerIcon.Pictures[kind] = picture;
				}

				return picture;
			}
		}

		// The marker glyph of a status that has no picture; Taking damage's for a kind no status shows a glyph of
		private static Windowless.IconName GlyphOf(GameLogMarkerKind kind)
		{
			switch (kind)
			{
				case GameLogMarkerKind.DidntWarp:
					return Windowless.IconName.MarkerDidntWarp;
				case GameLogMarkerKind.Disconnected:
					return Windowless.IconName.MarkerDisconnected;
				case GameLogMarkerKind.Decloak:
					return Windowless.IconName.MarkerDecloak;
				case GameLogMarkerKind.Aggression:
					return Windowless.IconName.MarkerAggression;
				case GameLogMarkerKind.OutOfAmmo:
					return Windowless.IconName.MarkerAmmo;
				case GameLogMarkerKind.AutopilotArrived:
					return Windowless.IconName.MarkerAutopilot;
				case GameLogMarkerKind.InviteFleet:
				case GameLogMarkerKind.InviteConversation:
					return Windowless.IconName.MarkerInvites;
				case GameLogMarkerKind.BountyTicks:
					return Windowless.IconName.MarkerBounty;
				case GameLogMarkerKind.RattingIdle:
					return Windowless.IconName.MarkerRatting;
				case GameLogMarkerKind.FleetWarp:
					return Windowless.IconName.MarkerFleetWarp;
				case GameLogMarkerKind.FleetRegroup:
					return Windowless.IconName.MarkerFleetRegroup;
				case GameLogMarkerKind.CycleGroup:
					return Windowless.IconName.CycleExcluded;
				default:
					return Windowless.IconName.MarkerUnderFire;
			}
		}

		private static void DrawPicture(Graphics g, Rectangle cell, Image picture, double fade, Color? fadeTarget)
		{
			int inset = Math.Max(PictureMinInset, cell.Width / 8);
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

			// EVE-O's own icon picture (never a client window)
			ColorMatrix matrix = fadeTarget.HasValue ? MarkerIcon.BlendMatrix(fade, fadeTarget.Value) : new ColorMatrix { Matrix33 = (float)(1.0 - fade) };
			using (ImageAttributes attributes = new ImageAttributes())
			{
				attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
				g.DrawImage(picture, inner, 0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel, attributes);
			}
		}

		// Blends a picture's colours toward the overlay's dark key colour and keeps its alpha
		private static ColorMatrix BlendMatrix(double fade, Color target)
		{
			float keep = (float)(1.0 - fade);
			float tr = (float)(fade * (target.R / 255.0));
			float tg = (float)(fade * (target.G / 255.0));
			float tb = (float)(fade * (target.B / 255.0));
			return new ColorMatrix(new[]
			{
				new[] { keep, 0f, 0f, 0f, 0f },
				new[] { 0f, keep, 0f, 0f, 0f },
				new[] { 0f, 0f, keep, 0f, 0f },
				new[] { 0f, 0f, 0f, 1f, 0f },
				new[] { tr, tg, tb, 0f, 1f }
			});
		}
	}
}
