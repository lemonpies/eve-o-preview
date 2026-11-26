using System;
using System.Collections.Generic;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;

namespace EveOPreview.View
{
	// One status effect's colour bleed as the profile sets it (the page spec). Reach is the Intensity X: how far in from the edge the
	// glow goes, as the fade's fraction of the shorter side. Strength is their Intensity Y: the share of the dither's cells painted
	// at the edge. The two are apart, so either can be read as the other's name. Rgb is the colour as 0xRRGGBB. Each number is held
	// to what the painter can draw (OverlayLayout.BleedReachOf, BleedStrengthOf)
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

		// The colour of a painted pixel: always opaque, as the overlay is colour-keyed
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

	// How much of the preview the colour bleed covers where (status-effects design 3.2), worked out without WinForms: an inset edge fade
	// with a faint wash over the whole preview. The numbers are GameLogLayout's (the reference preview of 230 x 129), and every width is
	// a fraction of the shorter side, so the look is the same at every size. The reach and the strength are each effect's own (BleedLook)
	public static partial class OverlayLayout
	{
		// The ordered-dither matrix of 8 by 8 (0 to 63): a pixel is painted when its coverage is above its place in this. The overlay is a
		// colour-keyed window, so a pixel is either see-through or opaque and a translucent fill would hide the client: the opacity is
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
}
