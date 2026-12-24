using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using EveOPreview.View.Windowless;

namespace EveOPreview.View
{
	// The active client border's Dual comet style (OutlineStyle.DualComet): the line faint all round, and two comets half the way round apart
	// that run clockwise over it, each brightest near its front and fading away behind it. The preview's overlay and the Dummy preview paint
	// it. A paint makes nothing: its places are whole pixels worked out as they are filled, by the caller's one brush
	internal static class DualCometBorder
	{
		/// <summary>One lap of a comet, in milliseconds.</summary>
		public const long LapMilliseconds = 6500;

		/// <summary>The comets, spread evenly over the way round.</summary>
		public const int Comets = 2;

		/// <summary>A comet's length, front to the end of its tail, as a share of the way round.</summary>
		public const double CometShare = 0.14;

		/// <summary>The faint line's opacity.</summary>
		public const double BaseOpacity = 0.24;

		/// <summary>What a comet's brightest point adds to the faint line's opacity: 78 % together.</summary>
		public const double CometOpacity = 0.54;

		// The front part of a comet over which it brightens, from this share of its light to all of it
		private const double FrontShare = 0.12;
		private const double FrontLight = 0.25;
		private const double TailPower = 1.75;

		// A comet is filled in slices of one opacity: 2 px each, longer on a long border so that a comet never takes more than these
		private const int MinSlice = 2;
		private const int MaxSlices = 128;

		/// <summary>How far round the first comet's front is at a time (milliseconds of a steady clock): 0 at the top left corner, up to 1.</summary>
		public static double LapAt(long milliseconds)
		{
			long into = ((milliseconds % LapMilliseconds) + LapMilliseconds) % LapMilliseconds;
			return (double)into / LapMilliseconds;
		}

		/// <summary>A comet's light at a point of its length (0 its front, 1 the end of its tail): 0 to 1, and 0 off the comet.</summary>
		public static double LightAt(double along)
		{
			if ((along < 0.0) || (along > 1.0))
			{
				return 0.0;
			}

			if (along < FrontShare)
			{
				return FrontLight + ((1.0 - FrontLight) * Math.Sin(along / FrontShare * Math.PI / 2.0));
			}

			return Math.Pow(1.0 - ((along - FrontShare) / (1.0 - FrontShare)), TailPower);
		}

		// The opacity a comet's slice is filled with over the faint line, so that the two together are the faint line's and the light's share
		internal static double OpacityOver(double light)
		{
			return CometOpacity * light / (1.0 - BaseOpacity);
		}

		/// <summary>
		/// The border's line as one way round, clockwise from the top left corner, in whole pixels: each side runs from its corner up to the next
		/// side's, so the four cover the outer pixels once each, corners included
		/// </summary>
		internal readonly struct Track
		{
			private readonly Rectangle _outer;
			private readonly int _thickness;
			private readonly int _across;
			private readonly int _down;

			public Track(Rectangle outer, int thickness)
			{
				this._outer = outer;
				this._thickness = thickness;
				bool any = (thickness > 0) && (outer.Width > thickness) && (outer.Height > thickness);
				this._across = any ? outer.Width - thickness : 0;
				this._down = any ? outer.Height - thickness : 0;
			}

			/// <summary>The pixels round; 0 where the border has no room.</summary>
			public int Length => 2 * (this._across + this._down);

			/// <summary>The length of a comet on this way round, in pixels.</summary>
			public int CometLength => Math.Max(1, (int)Math.Round(this.Length * CometShare));

			/// <summary>The length of the slices a comet is filled in here, in pixels.</summary>
			public int Slice => Math.Max(MinSlice, (this.CometLength + MaxSlices - 1) / MaxSlices);

			/// <summary>The first part of a run of pixels from a place on, as far as its side goes: its rectangle, and how many of the run it takes.</summary>
			public int Take(int at, int count, out Rectangle part)
			{
				int length = this.Length;
				int place = ((at % length) + length) % length;
				int taken;
				if (place < this._across)
				{
					taken = Math.Min(count, this._across - place);
					part = new Rectangle(this._outer.Left + place, this._outer.Top, taken, this._thickness);
					return taken;
				}

				place -= this._across;
				if (place < this._down)
				{
					taken = Math.Min(count, this._down - place);
					part = new Rectangle(this._outer.Right - this._thickness, this._outer.Top + place, this._thickness, taken);
					return taken;
				}

				place -= this._down;
				if (place < this._across)
				{
					taken = Math.Min(count, this._across - place);
					part = new Rectangle(this._outer.Right - place - taken, this._outer.Bottom - this._thickness, taken, this._thickness);
					return taken;
				}

				place -= this._across;
				taken = Math.Min(count, this._down - place);
				part = new Rectangle(this._outer.Left, this._outer.Bottom - place - taken, this._thickness, taken);
				return taken;
			}
		}

		/// <summary>
		/// Paints the border over the outer pixels of a rectangle, its first comet's front this far round; what lies outside the clip is left out.
		/// The brush is the caller's to keep: its colour is set for each part
		/// </summary>
		public static void Paint(Graphics g, Rectangle outer, int thickness, Color colour, double lap, SolidBrush brush, Rectangle clip)
		{
			Track track = new Track(outer, thickness);
			int length = track.Length;
			if (length == 0)
			{
				return;
			}

			// Whole pixels: smoothed, two parts that meet would show the seam
			SmoothingMode smoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.None;
			brush.Color = DualCometBorder.At(colour, BaseOpacity);
			DualCometBorder.Fill(g, brush, track, 0, length, clip);

			int comet = track.CometLength;
			int slice = track.Slice;
			for (int i = 0; i < Comets; i++)
			{
				double front = (lap + ((double)i / Comets)) * length;
				// The slices stay where they are while the light moves over them, so a step of less than a pixel shows too
				for (int at = (int)Math.Floor((front - comet) / slice) * slice; at < front; at += slice)
				{
					double light = DualCometBorder.LightAt((front - at - (slice / 2.0)) / comet);
					Color shown = DualCometBorder.At(colour, DualCometBorder.OpacityOver(light));
					if (shown.A > 0)
					{
						brush.Color = shown;
						DualCometBorder.Fill(g, brush, track, at, slice, clip);
					}
				}
			}

			g.SmoothingMode = smoothing;
		}

		/// <summary>
		/// The run of pixels a comet covers from one place to the next, its slices whole: where it begins and how many. Where the comets' runs
		/// together are the whole way round (a timer that stood still for long), the first comet's is all of it and the others' nothing
		/// </summary>
		internal static (int At, int Count) Changed(in Track track, double from, double to, int comet)
		{
			int length = track.Length;
			double moved = (to >= from) ? to - from : to - from + 1.0;
			int count = track.CometLength + (int)Math.Ceiling(moved * length) + (2 * track.Slice) + 1;
			if ((count * Comets) >= length)
			{
				return (0, (comet == 0) ? length : 0);
			}

			double front = (from + ((double)comet / Comets)) * length;
			return ((int)Math.Floor(front) - track.CometLength - track.Slice, count);
		}

		private static Color At(Color colour, double opacity)
		{
			return Color.FromArgb((int)Math.Round(255.0 * opacity), colour);
		}

		private static void Fill(Graphics g, SolidBrush brush, in Track track, int at, int count, Rectangle clip)
		{
			while (count > 0)
			{
				int taken = track.Take(at, count, out Rectangle part);
				if (part.IntersectsWith(clip))
				{
					PaintTarget.FillRectangle(g, brush, part);
				}

				at += taken;
				count -= taken;
			}
		}
	}
}
