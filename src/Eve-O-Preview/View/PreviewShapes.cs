using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View
{
	// What a shape of the size editor stands for. EveWindow and Monitor are the shape of the running clients' client area and of the main
	// monitor; Fixed is one of the presets (16:9 and so on); Free has no fixed shape; Custom is the shape of a size that matches no other
	// entry
	public enum PreviewShapeKind
	{
		EveWindow,
		Monitor,
		Fixed,
		Free,
		Custom
	}

	// A shape: its kind and the two terms of its ratio (width and height; for EveWindow and Monitor the size they were read from, for Fixed
	// the preset's terms such as 16 and 9, for Custom the size's own terms; unused for Free)
	public readonly struct PreviewShape : IEquatable<PreviewShape>
	{
		public PreviewShape(PreviewShapeKind kind, int width, int height)
		{
			this.Kind = kind;
			this.Width = width;
			this.Height = height;
		}

		public PreviewShapeKind Kind { get; }
		public int Width { get; }
		public int Height { get; }

		// Width over height; 0 for Free (and for a shape with no height)
		public double Ratio => ((this.Kind != PreviewShapeKind.Free) && (this.Height > 0)) ? (double)this.Width / this.Height : 0D;
		public bool HasRatio => this.Ratio > 0D;

		public bool Equals(PreviewShape other)
		{
			return (this.Kind == other.Kind) && (this.Width == other.Width) && (this.Height == other.Height);
		}

		public override bool Equals(object obj)
		{
			return (obj is PreviewShape other) && this.Equals(other);
		}

		public override int GetHashCode()
		{
			return (((int)this.Kind * 397) ^ (this.Width * 31)) ^ this.Height;
		}
	}

	// Where the suggestion for a fresh profile came from, in the order tried (question 2 of the design note): the running clients, the main
	// monitor, then 16:9
	public enum PreviewSuggestionSource
	{
		EveWindow,
		Monitor,
		Default
	}

	// The rules of the size editor that need no window: the shapes, a height from a width, clamping that keeps a shape, the slider's range,
	// the nearest shape of a size, the suggestion and the example box's layout. Pure functions, so the rules are unit tests
	public static class PreviewShapes
	{
		// The three sizes the wizard used to offer as radio buttons: the slider has a tick mark at each width (question 3)
		public static readonly int[] TickWidths = { 192, 384, 576 };
		// The width the suggestion for a fresh profile is made at (the old Medium size)
		public const int SuggestedWidth = 384;
		// A size counts as a shape's when its ratio is within this share of it
		public const double MatchTolerance = 0.01;
		private const double Sliver = 1e-6;

		// The size a new profile has (ThumbnailConfiguration's default), 16:9
		public static readonly Size DefaultSize = new Size(384, 216);

		public static readonly PreviewShape Default = new PreviewShape(PreviewShapeKind.Fixed, 16, 9);
		public static readonly PreviewShape Free = new PreviewShape(PreviewShapeKind.Free, 0, 0);

		// The presets of the Shape list, in its order
		public static readonly PreviewShape[] Presets =
		{
			new PreviewShape(PreviewShapeKind.Fixed, 16, 9),
			new PreviewShape(PreviewShapeKind.Fixed, 16, 10),
			new PreviewShape(PreviewShapeKind.Fixed, 21, 9),
			new PreviewShape(PreviewShapeKind.Fixed, 32, 9),
			new PreviewShape(PreviewShapeKind.Fixed, 4, 3)
		};

		// The height a width has in a shape, whole pixels
		public static int HeightFor(double ratio, int width)
		{
			return (ratio > 0D) ? (int)Math.Round(width / ratio, MidpointRounding.AwayFromZero) : width;
		}

		// The widths a shape can have inside the limits: the width at which its height is the minimum height up to the width at which it is
		// the maximum height, held inside the minimum and maximum widths (the rule the Previews page's scale slider uses)
		public static (int Minimum, int Maximum) WidthRange(double ratio, Size minimum, Size maximum)
		{
			if (ratio <= 0D)
			{
				return (minimum.Width, Math.Max(minimum.Width, maximum.Width));
			}

			// The sliver keeps a product that is a whole number in binary floating point (108 * 21/9 is 252.00000000000003) from costing a pixel
			int low = Math.Max(minimum.Width, (int)Math.Ceiling((minimum.Height * ratio) - PreviewShapes.Sliver));
			int high = Math.Min(maximum.Width, (int)Math.Floor((maximum.Height * ratio) + PreviewShapes.Sliver));
			return (low, Math.Max(low, high));
		}

		// The size nearest to this one that is inside the limits and keeps the ratio (to within the whole pixel): the width is held to the
		// shape's range, the height follows. Width and height clamped each on their own would change the ratio when a limit bites
		public static Size ClampKeepingRatio(Size size, double ratio, Size minimum, Size maximum)
		{
			if (ratio <= 0D)
			{
				return PreviewShapes.ClampEach(size, minimum, maximum);
			}

			(int low, int high) = PreviewShapes.WidthRange(ratio, minimum, maximum);
			int width = Math.Min(Math.Max(size.Width, low), high);
			int height = PreviewShapes.HeightFor(ratio, width);
			// The rounding of a height can leave it one pixel outside the limits
			height = Math.Min(Math.Max(height, minimum.Height), Math.Max(minimum.Height, maximum.Height));
			return new Size(width, height);
		}

		// Width and height each held to the limits, as a size with no shape to keep is
		public static Size ClampEach(Size size, Size minimum, Size maximum)
		{
			return new Size(
				Math.Min(Math.Max(size.Width, minimum.Width), Math.Max(minimum.Width, maximum.Width)),
				Math.Min(Math.Max(size.Height, minimum.Height), Math.Max(minimum.Height, maximum.Height)));
		}

		// A size's ratio over a shape's, minus one: how far apart they are as a share of the shape
		private static double Deviation(Size size, double ratio)
		{
			return Math.Abs(((double)size.Width / size.Height / ratio) - 1D);
		}

		// The first of the candidates whose ratio the size is within one percent of, or the Custom shape of the size itself. The candidates
		// are tried in the order given: the entries that stand for the player's own EVE window and monitor first, then the presets
		public static PreviewShape ShapeOf(Size size, IEnumerable<PreviewShape> candidates)
		{
			if ((size.Width <= 0) || (size.Height <= 0))
			{
				return PreviewShapes.Default;
			}

			foreach (PreviewShape candidate in candidates)
			{
				if (candidate.HasRatio && (PreviewShapes.Deviation(size, candidate.Ratio) <= PreviewShapes.MatchTolerance))
				{
					return candidate;
				}
			}

			return new PreviewShape(PreviewShapeKind.Custom, size.Width, size.Height);
		}

		// The ratio as the Custom entry names it: the two terms in their lowest whole numbers when they are small ("8:5"), else the width
		// over the height with two decimals ("1.78:1")
		public static string RatioText(int width, int height)
		{
			if ((width <= 0) || (height <= 0))
			{
				return string.Empty;
			}

			int divisor = PreviewShapes.GreatestCommonDivisor(width, height);
			int reducedWidth = width / divisor;
			int reducedHeight = height / divisor;
			if ((reducedWidth <= 99) && (reducedHeight <= 99))
			{
				return reducedWidth + ":" + reducedHeight;
			}

			return ((double)width / height).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ":1";
		}

		private static int GreatestCommonDivisor(int a, int b)
		{
			while (b != 0)
			{
				int rest = a % b;
				a = b;
				b = rest;
			}

			return Math.Max(1, Math.Abs(a));
		}

		// The size most running clients have; a tie goes to the largest (by area). null when the list holds no usable size
		public static Size? MostCommon(IEnumerable<Size> sizes)
		{
			if (sizes == null)
			{
				return null;
			}

			IEnumerable<IGrouping<Size, Size>> groups = sizes.Where(size => (size.Width > 0) && (size.Height > 0)).GroupBy(size => size);
			IGrouping<Size, Size> best = groups
				.OrderByDescending(group => group.Count())
				.ThenByDescending(group => (long)group.Key.Width * group.Key.Height)
				.FirstOrDefault();
			return (best != null) ? best.Key : (Size?)null;
		}

		// The shape a fresh profile starts with and where it came from: the running clients' client-area size (the most common), else the
		// main monitor, else 16:9. The shape's terms are the size it was read from
		public static (PreviewShape Shape, PreviewSuggestionSource Source) Suggest(IEnumerable<Size> clientAreas, Size? monitor)
		{
			Size? client = PreviewShapes.MostCommon(clientAreas);
			if (client.HasValue)
			{
				return (new PreviewShape(PreviewShapeKind.EveWindow, client.Value.Width, client.Value.Height), PreviewSuggestionSource.EveWindow);
			}

			if (monitor.HasValue && (monitor.Value.Width > 0) && (monitor.Value.Height > 0))
			{
				return (new PreviewShape(PreviewShapeKind.Monitor, monitor.Value.Width, monitor.Value.Height), PreviewSuggestionSource.Monitor);
			}

			return (PreviewShapes.Default, PreviewSuggestionSource.Default);
		}

		// The size a suggestion gives: the shape at the suggested width, or the nearest width its range allows (both dimensions kept to the
		// limits with the shape kept)
		public static Size SuggestedSize(PreviewShape shape, Size minimum, Size maximum)
		{
			double ratio = shape.HasRatio ? shape.Ratio : PreviewShapes.Default.Ratio;
			return PreviewShapes.ClampKeepingRatio(new Size(PreviewShapes.SuggestedWidth, PreviewShapes.HeightFor(ratio, PreviewShapes.SuggestedWidth)), ratio, minimum, maximum);
		}

		// How much of the monitor the previews cover in percent, whole: the previews' area (one preview of this size for each) over the
		// monitor's, held to 0..100
		public static int CoveragePercent(int previews, Size preview, Size monitor)
		{
			if ((monitor.Width <= 0) || (monitor.Height <= 0) || (previews <= 0))
			{
				return 0;
			}

			double share = (double)previews * preview.Width * preview.Height / ((double)monitor.Width * monitor.Height);
			return Math.Min(100, Math.Max(0, (int)Math.Round(share * 100D)));
		}

		// The example box: the monitor drawn to scale inside the box (kept in its own shape, at the top left), and a rectangle for each
		// preview, placed in a row from the top left of the monitor and wrapping to the next row where the monitor ends. Plain rectangles:
		// nothing of a client. Returns the monitor's rectangle and the previews' (both in the box's coordinates)
		public static (Rectangle Monitor, IReadOnlyList<Rectangle> Previews) ExampleLayout(Size monitor, Size preview, int count, Size box)
		{
			if ((monitor.Width <= 0) || (monitor.Height <= 0) || (box.Width <= 0) || (box.Height <= 0))
			{
				return (Rectangle.Empty, Array.Empty<Rectangle>());
			}

			double scale = Math.Min((double)box.Width / monitor.Width, (double)box.Height / monitor.Height);
			Rectangle screen = new Rectangle(0, 0, Math.Max(1, (int)Math.Round(monitor.Width * scale)), Math.Max(1, (int)Math.Round(monitor.Height * scale)));
			List<Rectangle> previews = new List<Rectangle>();
			int x = 0;
			int y = 0;
			for (int index = 0; index < Math.Max(1, count); index++)
			{
				if ((x > 0) && ((x + preview.Width) > monitor.Width))
				{
					x = 0;
					y += preview.Height;
				}

				if (y >= monitor.Height)
				{
					break;
				}

				int left = (int)Math.Round(x * scale);
				int top = (int)Math.Round(y * scale);
				int right = (int)Math.Round(Math.Min(x + preview.Width, monitor.Width) * scale);
				int bottom = (int)Math.Round(Math.Min(y + preview.Height, monitor.Height) * scale);
				previews.Add(new Rectangle(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top)));
				x += preview.Width;
			}

			return (screen, previews);
		}
	}
}
