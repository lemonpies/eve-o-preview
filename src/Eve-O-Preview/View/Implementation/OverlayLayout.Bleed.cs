using System;
using System.Collections.Generic;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;

namespace EveOPreview.View
{
	// A status's colour bleed as the profile sets it (the Status markers tab). Reach is Strength X: how far the colour washes over the
	// whole preview, as a fraction of the shorter side. Strength is Strength Y, in steps of a 64th (the cells of the dither the overlay
	// painted earlier). The two are apart, so either can be read as the other's name. Rgb is the colour as 0xRRGGBB. Each number is held
	// to its range and steps (OverlayLayout.BleedReachOf, BleedStrengthOf); the smooth glow takes them as its wash over the whole preview
	// and its frame (OverlayLayout.GlowWashAlpha, GlowEdgeAlpha, GlowDepthFraction)
	public readonly struct BleedLook : IEquatable<BleedLook>
	{
		public BleedLook(double reach, double strength, int rgb)
		{
			this.Reach = OverlayLayout.BleedReachOf(reach);
			this.Strength = OverlayLayout.BleedStrengthOf(strength);
			this.Rgb = rgb & 0xFFFFFF;
		}

		public double Reach { get; }
		public double Strength { get; }
		public int Rgb { get; }

		public bool Equals(BleedLook other)
		{
			return (this.Reach == other.Reach) && (this.Strength == other.Strength) && (this.Rgb == other.Rgb);
		}

		public override bool Equals(object obj)
		{
			return (obj is BleedLook other) && this.Equals(other);
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(this.Reach, this.Strength, this.Rgb);
		}
	}

	// The bleeds' reach and strength as the profile holds them, held to what the Strength sliders set (ThumbnailLimits' rules)
	public static partial class OverlayLayout
	{
		public static double BleedReachOf(double reach) => ThumbnailLimits.BleedReachOf(reach);

		public static int BleedEdgeCells(double strength) => ThumbnailLimits.BleedEdgeCells(strength);

		public static double BleedStrengthOf(double strength) => ThumbnailLimits.BleedStrengthOf(strength);
	}

	// The smooth glow (GameLogLayout's Glow constants: shape E with the pulse, B without), worked out without WinForms: the alpha of
	// every pixel, for the glow's own window (BleedGlowWindow, premultiplied) and for the Dummy preview's canvas (GlowPicture,
	// straight). The bleeds' two sliders do two different things, and the mockups' look is at GameLogLayout.BleedFadeFraction and BleedEdgeStrength:
	// - the strength (Intensity Y) is the frame: the alpha at the edge, the shape's alpha a laid on k = strength / BleedEdgeStrength times,
	//   1 - (1 - a)^k, so 13 of 64 is the mockup's number, fewer is fainter and more is stronger up to near solid, and the frame
	//   gets thinner or wider with it (GlowDepthScale: the square root of k, held from half to a quarter more);
	// - the reach (Intensity X) is the wash: how much of the colour lies over the whole preview. The shape's own wash (E none, B its share)
	//   at the mockup's reach, none at the least reach, and up to GlowWashAlphaCeiling at the most, so the top of the slider tints the whole
	//   preview, not only its frame;
	// - the colour is the look's colour, as before.
	public static partial class OverlayLayout
	{
		// The alpha of the wash over the whole preview at the most reach, the top of the slider's tint
		public const double GlowWashAlphaCeiling = 0.60;

		// How much deeper than the shape's own depth the glow ends. Its alpha eases out in a curve (GlowRamp), so most of it lies near the edge:
		// at one and a half times the depth the frame looks as heavy as a straight fall over the depth itself, and ends without a line
		public const double GlowDepthStretch = 1.5;

		// The frame's depth at this strength against the mockup's: the square root of how many times the edge alpha is laid on, held between
		// half the depth and a quarter more, so a stronger frame is a wider one too
		private static double GlowDepthScale(BleedLook look)
		{
			return Math.Max(0.5, Math.Min(1.25, Math.Sqrt(OverlayLayout.GlowLayers(look))));
		}

		// How many times the shape's own alpha is laid on at this strength (1 at the mockup's)
		private static double GlowLayers(BleedLook look)
		{
			return look.Strength / GameLogLayout.BleedEdgeStrength;
		}

		private static double Layered(double alpha, double layers)
		{
			return 1.0 - Math.Pow(1.0 - alpha, layers);
		}

		// The depth as a fraction of the shorter side
		public static double GlowDepthFraction(BleedLook look, bool pulse)
		{
			double shape = pulse ? GameLogLayout.GlowPulseDepthFraction : GameLogLayout.GlowStillDepthFraction;
			return shape * OverlayLayout.GlowDepthStretch * OverlayLayout.GlowDepthScale(look);
		}

		// The depth in pixels at a preview of this size, at least one
		public static int GlowDepth(int width, int height, BleedLook look, bool pulse)
		{
			int shorter = Math.Max(0, Math.Min(width, height));
			return Math.Max(1, (int)Math.Round(shorter * OverlayLayout.GlowDepthFraction(look, pulse), MidpointRounding.AwayFromZero));
		}

		// The alpha at the edge: E's at the top of its pulse (the picture holds it, and the window's constant alpha takes it down to the
		// low one, GlowPulseLevel), B's still one
		public static double GlowEdgeAlpha(BleedLook look, bool pulse)
		{
			return OverlayLayout.Layered(pulse ? GameLogLayout.GlowPulseEdgeAlphaHigh : GameLogLayout.GlowStillEdgeAlpha, OverlayLayout.GlowLayers(look));
		}

		// The wash over the whole preview, set by the reach: the shape's own wash (B's share of its edge, E none) at the mockup's reach, none at
		// the least reach, and GlowWashAlphaCeiling at the most; a straight line between each
		public static double GlowWashAlpha(BleedLook look, bool pulse)
		{
			double own = pulse ? 0.0 : GameLogLayout.GlowStillWashAlpha;
			if (look.Reach <= GameLogLayout.BleedFadeFraction)
			{
				return own * (look.Reach - ThumbnailLimits.BleedReachMin) / (GameLogLayout.BleedFadeFraction - ThumbnailLimits.BleedReachMin);
			}

			return own + ((OverlayLayout.GlowWashAlphaCeiling - own) * (look.Reach - GameLogLayout.BleedFadeFraction) / (ThumbnailLimits.BleedReachMax - GameLogLayout.BleedFadeFraction));
		}

		// The alpha of a pixel (x and y from the top left; 0 is the outermost row or column): each edge's glow eases out from the
		// edge's alpha to nothing at the depth (GlowRamp), the four are laid over each other (a corner is a little stronger and has no seam on
		// its diagonal), and the wash is under them
		public static double GlowAlpha(int x, int y, int width, int height, int depth, double edge, double wash)
		{
			double clear = (1.0 - wash)
				* (1.0 - OverlayLayout.GlowRamp(x, depth, edge)) * (1.0 - OverlayLayout.GlowRamp(width - 1 - x, depth, edge))
				* (1.0 - OverlayLayout.GlowRamp(y, depth, edge)) * (1.0 - OverlayLayout.GlowRamp(height - 1 - y, depth, edge));
			return 1.0 - clear;
		}

		// One edge's glow at a pixel this far from it: the square of what is left of the depth, so it runs out level at the depth. A straight
		// fall ended at a slope there, which showed as a line where the glow stopped
		private static double GlowRamp(int distance, int depth, double edge)
		{
			if (distance >= depth)
			{
				return 0.0;
			}

			double u = (double)(depth - distance) / depth;
			return edge * u * u;
		}

		// The glow's pixels at a preview of this size, row by row, as 0xAARRGGBB in the look's colour: premultiplied for the layered window's
		// bitmap (UpdateLayeredWindow takes no other), straight for a picture GDI+ draws
		public static int[] GlowPixels(int width, int height, BleedLook look, bool pulse, bool premultiplied)
		{
			int depth = OverlayLayout.GlowDepth(width, height, look, pulse);
			double edge = OverlayLayout.GlowEdgeAlpha(look, pulse);
			double wash = OverlayLayout.GlowWashAlpha(look, pulse);
			int red = (look.Rgb >> 16) & 0xFF;
			int green = (look.Rgb >> 8) & 0xFF;
			int blue = look.Rgb & 0xFF;
			int[] pixels = new int[Math.Max(0, width) * Math.Max(0, height)];
			if (pixels.Length == 0)
			{
				return pixels;
			}

			// A pixel's colour depends on its alpha alone
			int[] colours = new int[256];
			for (int alpha = 0; alpha < colours.Length; alpha++)
			{
				colours[alpha] = premultiplied
					? OverlayLayout.Pack(alpha, OverlayLayout.Premultiply(red, alpha), OverlayLayout.Premultiply(green, alpha), OverlayLayout.Premultiply(blue, alpha))
					: OverlayLayout.Pack(alpha, red, green, blue);
			}

			// GlowAlpha's product split into one row of column factors and two factors per row, multiplied in its order: the same pixels
			double[] columns = new double[width];
			for (int x = 0; x < width; x++)
			{
				columns[x] = (1.0 - wash) * (1.0 - OverlayLayout.GlowRamp(x, depth, edge)) * (1.0 - OverlayLayout.GlowRamp(width - 1 - x, depth, edge));
			}

			// The first row neither the top's nor the bottom's glow reaches: every other such row is the same
			int plainRow = -1;
			for (int y = 0; y < height; y++)
			{
				bool plain = (y >= depth) && (height - 1 - y >= depth);
				if (plain && (plainRow >= 0))
				{
					Array.Copy(pixels, plainRow * width, pixels, y * width, width);
					continue;
				}

				double top = 1.0 - OverlayLayout.GlowRamp(y, depth, edge);
				double bottom = 1.0 - OverlayLayout.GlowRamp(height - 1 - y, depth, edge);
				for (int x = 0; x < width; x++)
				{
					double clear = columns[x] * top * bottom;
					pixels[(y * width) + x] = colours[(int)Math.Round(255.0 * (1.0 - clear), MidpointRounding.AwayFromZero)];
				}

				if (plain)
				{
					plainRow = y;
				}
			}

			return pixels;
		}

		private static int Premultiply(int channel, int alpha)
		{
			return ((channel * alpha) + 127) / 255;
		}

		private static int Pack(int alpha, int red, int green, int blue)
		{
			return (alpha << 24) | (red << 16) | (green << 8) | blue;
		}

		// E's pulse at a time (milliseconds of a steady clock): the share of the picture's alpha that shows, from E's low alpha's share of its
		// high one up to all of it and back, smoothly (a cosine), once a period
		public static double GlowPulseLevel(long milliseconds)
		{
			long period = GameLogLayout.GlowPulsePeriodMilliseconds;
			double low = GameLogLayout.GlowPulseEdgeAlphaLow / GameLogLayout.GlowPulseEdgeAlphaHigh;
			double phase = (double)(((milliseconds % period) + period) % period) / period;
			return low + ((1.0 - low) * (1.0 - Math.Cos(2.0 * Math.PI * phase)) / 2.0);
		}

		// The share of its look a pulsing status symbol shows at its dimmest (the mock-up's 30 %)
		public const double SymbolPulseLowLevel = 0.30;

		// A pulsing status symbol's fade at a time (milliseconds of a steady clock), in [0, 1 - SymbolPulseLowLevel]: 0 (all of its look) at
		// the start of each period, down to the dimmest at its middle and back, smoothly (a cosine), over the glow's period. The symbol keeps its size
		public static double SymbolPulseFade(long milliseconds)
		{
			long period = GameLogLayout.GlowPulsePeriodMilliseconds;
			double phase = (double)(((milliseconds % period) + period) % period) / period;
			return (1.0 - OverlayLayout.SymbolPulseLowLevel) * (1.0 - Math.Cos(2.0 * Math.PI * phase)) / 2.0;
		}

		// The window's constant alpha (UpdateLayeredWindow's SourceConstantAlpha): the pulse's level (1 for B) times the opacity the overlay
		// has from the preview's opacity setting (ThumbnailView.SetOpacity), so the glow fades with the preview as the dither did
		public static byte GlowConstantAlpha(double level, double opacity)
		{
			double value = 255.0 * Math.Max(0.0, Math.Min(1.0, level)) * Math.Max(0.0, Math.Min(1.0, opacity));
			return (byte)Math.Round(value, MidpointRounding.AwayFromZero);
		}
	}
}
