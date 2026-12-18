using System;
using System.Collections.Generic;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;

namespace EveOPreview.View
{
	// A status's colour bleed as the profile sets it (the Status markers tab). Reach is Strength X: how far in from the edge the glow
	// goes, as a fraction of the shorter side. Strength is Strength Y, in steps of a 64th (the cells of the dither the overlay
	// painted earlier). The two are apart, so either can be read as the other's name. Rgb is the colour as 0xRRGGBB. Each number is held
	// to its range and steps (OverlayLayout.BleedReachOf, BleedStrengthOf); the smooth glow takes them as its depth and its alpha at the
	// edge (OverlayLayout.GlowDepthFraction, GlowEdgeAlpha)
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

		// The colour itself, opaque (the colour picker's start); the glow's alpha is its own (OverlayLayout.GlowPixels)
		public int Argb => unchecked((int)0xFF000000) | this.Rgb;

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
	// straight). The bleeds' settings map onto it so that their defaults are the mockups:
	// - the reach (Intensity X) is the depth: the shape's depth times reach / BleedFadeFraction, so the default 0.10 is E's 0.16 and B's
	//   0.22 of the shorter side, and the ceiling 0.125 is 0.20 and 0.275;
	// - the strength (Intensity Y) is the alpha at the edge: the shape's alpha a laid on k = strength / BleedEdgeStrength times,
	//   1 - (1 - a)^k, so the default 13 of 64 is the mockup's number, fewer is fainter and more is stronger up to near solid, and no
	//   step is lost to a clamp. E's low alpha keeps its share of its high one (the pulse), and B's wash its share of B's edge;
	// - the colour is the look's colour, as before.
	public static partial class OverlayLayout
	{
		// How many times the shape's own alpha is laid on at this strength (1 at the default)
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
			return shape * look.Reach / GameLogLayout.BleedFadeFraction;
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

		// B's wash over the whole preview, in the mockup's share of B's edge; E has none
		public static double GlowWashAlpha(BleedLook look, bool pulse)
		{
			return pulse ? 0.0 : OverlayLayout.GlowEdgeAlpha(look, false) * GameLogLayout.GlowStillWashAlpha / GameLogLayout.GlowStillEdgeAlpha;
		}

		// The alpha of a pixel (x and y from the top left; 0 is the outermost row or column): each edge's glow falls in a line from the
		// edge's alpha to nothing at the depth, the four are laid over each other (a corner is a little stronger and has no seam on its
		// diagonal), and the wash is under them
		public static double GlowAlpha(int x, int y, int width, int height, int depth, double edge, double wash)
		{
			double clear = (1.0 - wash)
				* (1.0 - OverlayLayout.GlowRamp(x, depth, edge)) * (1.0 - OverlayLayout.GlowRamp(width - 1 - x, depth, edge))
				* (1.0 - OverlayLayout.GlowRamp(y, depth, edge)) * (1.0 - OverlayLayout.GlowRamp(height - 1 - y, depth, edge));
			return 1.0 - clear;
		}

		// One edge's glow at a pixel this far from it
		private static double GlowRamp(int distance, int depth, double edge)
		{
			return (distance >= depth) ? 0.0 : edge * (depth - distance) / depth;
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
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					int alpha = (int)Math.Round(255.0 * OverlayLayout.GlowAlpha(x, y, width, height, depth, edge, wash), MidpointRounding.AwayFromZero);
					pixels[(y * width) + x] = premultiplied
						? OverlayLayout.Pack(alpha, OverlayLayout.Premultiply(red, alpha), OverlayLayout.Premultiply(green, alpha), OverlayLayout.Premultiply(blue, alpha))
						: OverlayLayout.Pack(alpha, red, green, blue);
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

		// The window's constant alpha (UpdateLayeredWindow's SourceConstantAlpha): the pulse's level (1 for B) times the opacity the overlay
		// has from the preview's opacity setting (ThumbnailView.SetOpacity), so the glow fades with the preview as the dither did
		public static byte GlowConstantAlpha(double level, double opacity)
		{
			double value = 255.0 * Math.Max(0.0, Math.Min(1.0, level)) * Math.Max(0.0, Math.Min(1.0, opacity));
			return (byte)Math.Round(value, MidpointRounding.AwayFromZero);
		}
	}
}
