using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View
{
	// What a shape of the size editor stands for. EveWindow and Monitor are the shape of the running clients' client area and of a monitor
	// (one entry for each monitor); Fixed is one of the presets (16:9 and so on); Free has no fixed shape; Custom is the shape of a size
	// that matches no other entry
	public enum PreviewShapeKind
	{
		EveWindow,
		Monitor,
		Fixed,
		Free,
		Custom
	}

	// A monitor as Windows lists it: the device name it is told apart by (such as \\.\DISPLAY2), its size and whether it is the main one
	public readonly struct PreviewMonitor
	{
		public PreviewMonitor(string name, Size size, bool primary)
		{
			this.Name = name;
			this.Size = size;
			this.Primary = primary;
		}

		public string Name { get; }
		public Size Size { get; }
		public bool Primary { get; }
	}

	// A shape: its kind and the two terms of its ratio (width and height; for EveWindow and Monitor the size they were read from, for Fixed
	// the preset's terms such as 16 and 9, for Custom the size's own terms; unused for Free). A Monitor shape also carries the device name of
	// the monitor it was made for (null for the one unnamed main monitor of a host that gave only a size): two monitors of one size are two
	// shapes
	public readonly struct PreviewShape : IEquatable<PreviewShape>
	{
		public PreviewShape(PreviewShapeKind kind, int width, int height, string monitorName = null)
		{
			this.Kind = kind;
			this.Width = width;
			this.Height = height;
			this.MonitorName = ((kind == PreviewShapeKind.Monitor) && !string.IsNullOrEmpty(monitorName)) ? monitorName : null;
		}

		public PreviewShapeKind Kind { get; }
		public int Width { get; }
		public int Height { get; }
		public string MonitorName { get; }

		// Width over height; 0 for Free (and for a shape with no height)
		public double Ratio => ((this.Kind != PreviewShapeKind.Free) && (this.Height > 0)) ? (double)this.Width / this.Height : 0D;
		public bool HasRatio => this.Ratio > 0D;

		public bool Equals(PreviewShape other)
		{
			return (this.Kind == other.Kind) && (this.Width == other.Width) && (this.Height == other.Height)
				&& string.Equals(this.MonitorName, other.MonitorName, StringComparison.OrdinalIgnoreCase);
		}

		public override bool Equals(object obj)
		{
			return (obj is PreviewShape other) && this.Equals(other);
		}

		public override int GetHashCode()
		{
			int hash = (((int)this.Kind * 397) ^ (this.Width * 31)) ^ this.Height;
			return (this.MonitorName == null) ? hash : (hash ^ StringComparer.OrdinalIgnoreCase.GetHashCode(this.MonitorName));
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

		// The size a left + right drag gives: the size the drag began at, scaled by the pointer's whole way from there (its projection on the
		// size's diagonal, so a pull along either side or the diagonal grows it), at the ratio and inside the limits. Always from the start
		// size and never from the last step's, so the whole pixels' rounding never adds up
		public static Size ScaleKeepingRatio(Size start, double ratio, int offsetX, int offsetY, Size minimum, Size maximum)
		{
			if ((start.Width <= 0) || (start.Height <= 0))
			{
				return PreviewShapes.ClampEach(start, minimum, maximum);
			}

			double width = start.Width;
			double height = start.Height;
			double scale = Math.Max(0D, 1D + (((offsetX * width) + (offsetY * height)) / ((width * width) + (height * height))));
			int scaledWidth = (int)Math.Round(width * scale, MidpointRounding.AwayFromZero);
			return PreviewShapes.ClampKeepingRatio(new Size(scaledWidth, PreviewShapes.HeightFor(ratio, scaledWidth)), ratio, minimum, maximum);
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

		// The Monitor shapes the list offers: one for each monitor with a usable size, the main one first and the others in the order
		// Windows lists them, each carrying its device name. When none is listed, the one unnamed shape of the main monitor's size, as
		// before; no shape at all when that has no usable size either
		public static IReadOnlyList<PreviewShape> MonitorShapes(IEnumerable<PreviewMonitor> monitors, Size? main)
		{
			List<PreviewShape> shapes = new List<PreviewShape>();
			if (monitors != null)
			{
				foreach (PreviewMonitor monitor in monitors.Where(candidate => (candidate.Size.Width > 0) && (candidate.Size.Height > 0)).OrderBy(candidate => candidate.Primary ? 0 : 1))
				{
					PreviewShape shape = new PreviewShape(PreviewShapeKind.Monitor, monitor.Size.Width, monitor.Size.Height, monitor.Name);
					if ((shape.MonitorName == null) || !shapes.Any(known => string.Equals(known.MonitorName, shape.MonitorName, StringComparison.OrdinalIgnoreCase)))
					{
						shapes.Add(shape);
					}
				}
			}

			if ((shapes.Count == 0) && main.HasValue && (main.Value.Width > 0) && (main.Value.Height > 0))
			{
				shapes.Add(new PreviewShape(PreviewShapeKind.Monitor, main.Value.Width, main.Value.Height));
			}

			return shapes;
		}

		// A Monitor shape that names a monitor the list does not offer: the saved choice of a monitor that is not there now (unplugged, or a
		// profile moved to another PC)
		public static bool IsGoneMonitor(PreviewShape shape, IReadOnlyList<PreviewShape> monitors)
		{
			return (shape.Kind == PreviewShapeKind.Monitor) && (shape.MonitorName != null)
				&& !monitors.Any(known => string.Equals(known.MonitorName, shape.MonitorName, StringComparison.OrdinalIgnoreCase));
		}

		// The shape of a saved size and the monitor name saved with it (null or empty: none, as in a profile of an earlier version, which
		// reads as ShapeOf reads it). A name the list offers gives that monitor's shape when the size has its ratio, so two monitors of one
		// size stay apart. A name it does not offer (the monitor is gone) gives the main monitor's size under the saved name, so the choice is
		// still there when the monitor comes back; the size itself is not touched. The main monitor is the first of the monitors
		public static PreviewShape ShapeOf(Size size, IEnumerable<PreviewShape> candidates, IReadOnlyList<PreviewShape> monitors, string savedMonitor)
		{
			if ((size.Width > 0) && (size.Height > 0) && !string.IsNullOrEmpty(savedMonitor) && (monitors.Count > 0))
			{
				foreach (PreviewShape known in monitors)
				{
					if (string.Equals(known.MonitorName, savedMonitor, StringComparison.OrdinalIgnoreCase))
					{
						return (known.HasRatio && (PreviewShapes.Deviation(size, known.Ratio) <= PreviewShapes.MatchTolerance))
							? known
							: PreviewShapes.ShapeOf(size, candidates);
					}
				}

				return new PreviewShape(PreviewShapeKind.Monitor, monitors[0].Width, monitors[0].Height, savedMonitor);
			}

			return PreviewShapes.ShapeOf(size, candidates);
		}

		// The place in the monitors of the one a size was chosen for (savedMonitor; none saved: the main one, the first) while the size has
		// that monitor's ratio to the pixel; -1: none, the size is Custom
		public static int ChosenMonitor(Size size, IReadOnlyList<PreviewShape> monitors, string savedMonitor)
		{
			for (int i = 0; i < monitors.Count; i++)
			{
				bool named = string.IsNullOrEmpty(savedMonitor) ? i == 0 : string.Equals(monitors[i].MonitorName, savedMonitor, StringComparison.OrdinalIgnoreCase);
				if (named && (PreviewShapes.HeightFor(monitors[i].Ratio, size.Width) == size.Height))
				{
					return i;
				}
			}

			return -1;
		}

		// A device name as the list shows it: Windows' "\\.\DISPLAY2" is shown as "DISPLAY2"
		public static string DisplayName(string deviceName)
		{
			string name = (deviceName ?? string.Empty).Trim();
			return name.StartsWith(@"\\.\", StringComparison.Ordinal) ? name.Substring(4) : name;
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

		// The size that has a client area's ratio and covers about as much of the screen as the reference size, inside the limits with the
		// ratio kept. The reference size, held to the limits, when the client area can't be read (a minimized client's is 0 x 0)
		public static Size SizeMatchingArea(Size clientArea, Size referenceSize, Size minimum, Size maximum)
		{
			if ((clientArea.Width <= 0) || (clientArea.Height <= 0))
			{
				return PreviewShapes.ClampEach(referenceSize, minimum, maximum);
			}

			double ratio = (double)clientArea.Width / clientArea.Height;
			double area = (double)referenceSize.Width * referenceSize.Height;
			int width = (int)Math.Round(Math.Sqrt(area * ratio), MidpointRounding.AwayFromZero);
			return PreviewShapes.ClampKeepingRatio(new Size(width, PreviewShapes.HeightFor(ratio, width)), ratio, minimum, maximum);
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
