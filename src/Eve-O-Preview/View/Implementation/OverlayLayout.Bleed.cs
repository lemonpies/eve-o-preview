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

	// An effect's reach and strength as the profile holds them. The colour-keyed overlay painted them as an 8 x 8 ordered dither
	// previously, and the smooth glow below draws them now; what stays of the dither is the strength's steps (BleedEdgeCells,
	// BleedStrengthOf: the Overlay page's strength slider counts the dither's 64 cells, and the profile's numbers keep their meaning)
	public static partial class OverlayLayout
	{
		// A reach held from the floor at the reference preview up to the ceiling: a larger one would make the glow a frame over the client,
		// a smaller one would be no bleed. A number that is none (NaN, from a hand-edited file) is the default
		public static double BleedReachOf(double reach)
		{
			if (double.IsNaN(reach))
			{
				return GameLogLayout.BleedFadeFraction;
			}

			return Math.Max(GameLogLayout.BleedReachMinFraction, Math.Min(reach, GameLogLayout.BleedFadeCeilingFraction));
		}

		// How many of the dither's 64 cells a strength painted at the edge: the 8 x 8 matrix held each place from 0 to 63 once, and a cell
		// was painted when the strength was above its place's middle, (place + 0.5) / 64
		public static int BleedEdgeCells(double strength)
		{
			int cells = 0;
			for (int place = 0; place < GameLogLayout.BleedDitherCells; place++)
			{
				if (strength > ((place + 0.5) / GameLogLayout.BleedDitherCells))
				{
					cells++;
				}
			}

			return cells;
		}

		// A strength rounded to the cells the dither could paint, from 1 of 64 to all of them, the slider's 64 steps. A step is a whole
		// cell from the default (BleedEdgeStrength, 13 cells), so the default stays the constant exactly and every other value has its
		// own count of cells. A number that is none (NaN) is the default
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
