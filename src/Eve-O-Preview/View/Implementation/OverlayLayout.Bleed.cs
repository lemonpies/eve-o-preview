using System;
using System.Collections.Generic;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;

namespace EveOPreview.View
{
	// One status effect's colour bleed as the profile sets it (the page spec). Reach is the Intensity X: how far in from the edge the glow
	// goes, as a fraction of the shorter side. Strength is their Intensity Y, in steps of a 64th (the cells of the dither the overlay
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

	// The bleed of every status effect that has one: the profile's look of each, and the default look (GameLogLayout's constants, what
	// the painter drew earlier) of an effect the caller gives none
	public sealed class BleedLooks : IEquatable<BleedLooks>
	{
		// The status effects with a bleed (status-effects design 3.2, and Under fire and the Decloak effect by design), in the order of
		// their boxes and of their settings in the profile
		public static readonly IReadOnlyList<GameLogMarkerKind> Kinds = Array.AsReadOnly(new[]
		{
			GameLogMarkerKind.UnderFire, GameLogMarkerKind.WarpScramble, GameLogMarkerKind.WarpDisruption, GameLogMarkerKind.DidntWarp,
			GameLogMarkerKind.NeutralizerOnYou, GameLogMarkerKind.NosferatuOnYou, GameLogMarkerKind.DecloakEffect
		});

		// Every effect in its default look. After Kinds, which it reads
		public static readonly BleedLooks Default = new BleedLooks(null);

		// One look per kind, in the order of Kinds
		private readonly BleedLook[] _looks;

		public BleedLooks(IReadOnlyDictionary<GameLogMarkerKind, BleedLook> looks)
		{
			this._looks = new BleedLook[BleedLooks.Kinds.Count];
			for (int i = 0; i < this._looks.Length; i++)
			{
				GameLogMarkerKind kind = BleedLooks.Kinds[i];
				this._looks[i] = ((looks != null) && looks.TryGetValue(kind, out BleedLook look)) ? look : BleedLooks.DefaultOf(kind).Value;
			}
		}

		// The look of a kind's bleed, null for a kind that has none
		public BleedLook? Of(GameLogMarkerKind kind)
		{
			for (int i = 0; i < this._looks.Length; i++)
			{
				if (BleedLooks.Kinds[i] == kind)
				{
					return this._looks[i];
				}
			}

			return null;
		}

		// The colour a kind's bleed has by default, from GameLogLayout's constants; null for every kind without a bleed
		public static int? DefaultRgb(GameLogMarkerKind kind)
		{
			switch (kind)
			{
				case GameLogMarkerKind.UnderFire:
					return GameLogLayout.UnderFireRgb;
				case GameLogMarkerKind.DecloakEffect:
					return GameLogLayout.DecloakEffectRgb;
				case GameLogMarkerKind.WarpScramble:
					return GameLogLayout.WarpScrambleRgb;
				case GameLogMarkerKind.WarpDisruption:
					return GameLogLayout.WarpDisruptionRgb;
				case GameLogMarkerKind.DidntWarp:
					return GameLogLayout.DidntWarpRgb;
				case GameLogMarkerKind.NeutralizerOnYou:
					return GameLogLayout.EnergyNeutralizedRgb;
				case GameLogMarkerKind.NosferatuOnYou:
					return GameLogLayout.NosferatuRgb;
				default:
					return null;
			}
		}

		// A kind's look from what the profile holds: a reach, strength or colour that is unset (null) is the default's, the look every
		// effect had before. Null for a kind without a bleed
		public static BleedLook? LookOf(GameLogMarkerKind kind, double? reach, double? strength, int? rgb)
		{
			int? defaultRgb = BleedLooks.DefaultRgb(kind);
			if (!defaultRgb.HasValue)
			{
				return null;
			}

			return new BleedLook(reach ?? GameLogLayout.BleedFadeFraction, strength ?? GameLogLayout.BleedEdgeStrength, rgb ?? defaultRgb.Value);
		}

		// A kind's default look: GameLogLayout's reach and strength, in the kind's own colour
		public static BleedLook? DefaultOf(GameLogMarkerKind kind)
		{
			return BleedLooks.LookOf(kind, null, null, null);
		}

		public bool Equals(BleedLooks other)
		{
			if (other == null)
			{
				return false;
			}

			for (int i = 0; i < this._looks.Length; i++)
			{
				if (!this._looks[i].Equals(other._looks[i]))
				{
					return false;
				}
			}

			return true;
		}

		public override bool Equals(object obj)
		{
			return (obj is BleedLooks other) && this.Equals(other);
		}

		public override int GetHashCode()
		{
			HashCode hash = new HashCode();
			foreach (BleedLook look in this._looks)
			{
				hash.Add(look);
			}

			return hash.ToHashCode();
		}
	}

	// The colour bleed's dither (status-effects design 3.2), worked out without WinForms: an inset edge fade with a faint wash over the
	// whole preview, as the colour-keyed overlay painted it previously. No window or picture draws it now: the smooth glow below does. What
	// stays of it in use is the strength's steps (BleedEdgeCells, BleedStrengthOf: the Overlay page's strength slider counts the dither's
	// cells, and the profile's numbers keep their meaning); the pixels themselves (BleedPixels and the fade it is made) are still pinned by
	// GameLog.Tests' BleedSettings1011Tests, which do not reach, and go with those tests
	public static partial class OverlayLayout
	{
		// The ordered-dither matrix of 8 by 8 (0 to 63): a pixel is painted when its coverage is above its place in this. The overlay was a
		// colour-keyed window, so a pixel was either see-through or opaque and a translucent fill would hide the client: the opacity was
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

		// A reach held from the floor at the reference preview up to the ceiling: a larger one would only be cut by the painter, a
		// smaller one only raised to the floor. A number that is none (NaN, from a hand-edited file) is the default
		public static double BleedReachOf(double reach)
		{
			if (double.IsNaN(reach))
			{
				return GameLogLayout.BleedFadeFraction;
			}

			return Math.Max(GameLogLayout.BleedReachMinFraction, Math.Min(reach, GameLogLayout.BleedFadeCeilingFraction));
		}

		// How many of the dither's 64 cells a strength paints at the edge: each place of the 8 x 8 matrix once (BleedPainted)
		public static int BleedEdgeCells(double strength)
		{
			int cells = 0;
			for (int y = 0; y < OverlayLayout.BleedDitherSize; y++)
			{
				for (int x = 0; x < OverlayLayout.BleedDitherSize; x++)
				{
					if (OverlayLayout.BleedPainted(x, y, strength))
					{
						cells++;
					}
				}
			}

			return cells;
		}

		// A strength rounded to the cells the dither can paint, from 1 of 64 to all of them: finer steps would paint the same. A
		// step is a whole cell from the default (BleedEdgeStrength, 13 cells), so the default stays the constant exactly and every
		// other value paints its own count of cells. A number that is none (NaN) is the default
		public static double BleedStrengthOf(double strength)
		{
			if (double.IsNaN(strength))
			{
				return GameLogLayout.BleedEdgeStrength;
			}

			int cells = Math.Max(1, Math.Min(OverlayLayout.BleedEdgeCells(strength), GameLogLayout.BleedDitherCells));
			int steps = cells - OverlayLayout.BleedEdgeCells(GameLogLayout.BleedEdgeStrength);
			return (steps == 0) ? GameLogLayout.BleedEdgeStrength : GameLogLayout.BleedEdgeStrength + ((double)steps / GameLogLayout.BleedDitherCells);
		}

		// The fade's width in pixels at a preview of this size: a fraction of the shorter side, no less than the floor, and no more
		// than the ceiling, which wins on a preview so small that the two meet. Without a reach: the default one
		public static int BleedFadeWidth(int width, int height)
		{
			return OverlayLayout.BleedFadeWidth(width, height, GameLogLayout.BleedFadeFraction);
		}

		public static int BleedFadeWidth(int width, int height, double reach)
		{
			int shorter = Math.Max(0, Math.Min(width, height));
			int fade = (int)Math.Round(shorter * reach, MidpointRounding.AwayFromZero);
			fade = Math.Max(fade, GameLogLayout.BleedFadeFloorPixels);
			return Math.Min(fade, (int)(shorter * GameLogLayout.BleedFadeCeilingFraction));
		}

		// The part of the fade next to the edge that keeps the full strength, in pixels: a fraction of the shorter side, and always
		// less than the fade, so the fall has somewhere to go
		public static int BleedSpreadWidth(int width, int height)
		{
			return OverlayLayout.BleedSpreadWidth(width, height, GameLogLayout.BleedFadeFraction);
		}

		public static int BleedSpreadWidth(int width, int height, double reach)
		{
			int shorter = Math.Max(0, Math.Min(width, height));
			int spread = (int)Math.Round(shorter * GameLogLayout.BleedSpreadFraction, MidpointRounding.AwayFromZero);
			return Math.Max(0, Math.Min(spread, OverlayLayout.BleedFadeWidth(width, height, reach) - 1));
		}

		// The fade's strength at a pixel this far from the nearest edge (0 for the outermost pixel): the edge strength through the
		// spread, then down in a line to 0 where the fade ends. Without a strength: the default one
		public static double BleedFade(int distance, int fadeWidth, int spread)
		{
			return OverlayLayout.BleedFade(distance, fadeWidth, spread, GameLogLayout.BleedEdgeStrength);
		}

		public static double BleedFade(int distance, int fadeWidth, int spread, double strength)
		{
			if (distance < spread)
			{
				return strength;
			}

			if (distance >= fadeWidth)
			{
				return 0.0;
			}

			return strength * (fadeWidth - distance) / (fadeWidth - spread);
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

		// The bleed's pixels at a preview of this size, row by row: the look's colour (BleedLook.Argb) where the coverage paints one, 0
		// (see-through) elsewhere
		public static int[] BleedPixels(int width, int height, BleedLook look)
		{
			int fadeWidth = OverlayLayout.BleedFadeWidth(width, height, look.Reach);
			int spread = OverlayLayout.BleedSpreadWidth(width, height, look.Reach);
			double wash = OverlayLayout.BleedCoverageOf(0.0);
			int argb = look.Argb;
			int[] pixels = new int[Math.Max(0, width) * Math.Max(0, height)];
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					int distance = Math.Min(Math.Min(x, y), Math.Min(width - 1 - x, height - 1 - y));
					double coverage = (distance < fadeWidth) ? OverlayLayout.BleedCoverageOf(OverlayLayout.BleedFade(distance, fadeWidth, spread, look.Strength)) : wash;
					if (OverlayLayout.BleedPainted(x, y, coverage))
					{
						pixels[(y * width) + x] = argb;
					}
				}
			}

			return pixels;
		}
	}

	// The smooth glow (GameLogLayout's Glow constants: shape E with the pulse, B without), worked out without WinForms: the alpha of
	// every pixel, for the glow's own window (BleedGlowWindow, premultiplied) and for the pictures of the Overlay page and the Dummy
	// preview (PreviewPartsView, straight). An effect's settings map onto it so that their defaults are the mockups:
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
