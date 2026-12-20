using System;
using System.Globalization;
using Newtonsoft.Json;

namespace EveOPreview.Configuration
{
	// Where a preview component (a label, the status markers, the cycle group mark) stands on a preview: X and Y from 0 to 1, the share of
	// the room the component can move in, the preview inside its margin less the component's own size:
	//
	//     left = margin + X * max(0, width - 2 * margin - partWidth)
	//     top  = margin + Y * max(0, height - 2 * margin - partHeight)
	//
	// 0 is flush left (top), 1 flush right (bottom), 0.5 centred, so a component never leaves the preview, a resized preview keeps the
	// places, and a component that grows keeps its edge. The nine anchors are exactly {0, 0.5, 1} x {0, 0.5, 1} (FromAnchor, TryAsAnchor)
	public readonly struct PartPlace : IEquatable<PartPlace>
	{
		[JsonConstructor]
		public PartPlace(double x, double y)
		{
			this.X = x;
			this.Y = y;
		}

		public double X { get; }

		public double Y { get; }

		// Both shares are numbers (no NaN, no infinity)
		[JsonIgnore]
		public bool IsFinite => double.IsFinite(this.X) && double.IsFinite(this.Y);

		// The place with each share kept from 0 to 1; a NaN share is 0
		public PartPlace Clamp()
		{
			return new PartPlace(PartPlace.Share(this.X), PartPlace.Share(this.Y));
		}

		// The place each share of which is kept from 0 to 1 and rounded to a number of decimals (half away from zero)
		public PartPlace Rounded(int decimals)
		{
			PartPlace clamped = this.Clamp();
			return new PartPlace(Math.Round(clamped.X, decimals, MidpointRounding.AwayFromZero), Math.Round(clamped.Y, decimals, MidpointRounding.AwayFromZero));
		}

		// An anchor's place: its column and row as 0, 0.5 or 1; an anchor out of range is the top left
		public static PartPlace FromAnchor(ZoomAnchor anchor)
		{
			int index = (int)anchor;
			if (index < 0 || index > 8)
			{
				index = 0;
			}

			return new PartPlace((index % 3) / 2.0, (index / 3) / 2.0);
		}

		// The anchor the place is, when both shares are exactly 0, 0.5 or 1
		public bool TryAsAnchor(out ZoomAnchor anchor)
		{
			int column = PartPlace.Step(this.X);
			int row = PartPlace.Step(this.Y);
			if (column < 0 || row < 0)
			{
				anchor = ZoomAnchor.NW;
				return false;
			}

			anchor = (ZoomAnchor)((row * 3) + column);
			return true;
		}

		// The anchor nearest the place (each share rounded to 0, 0.5 or 1)
		public ZoomAnchor NearestAnchor()
		{
			PartPlace clamped = this.Clamp();
			int column = (int)Math.Round(clamped.X * 2.0, MidpointRounding.AwayFromZero);
			int row = (int)Math.Round(clamped.Y * 2.0, MidpointRounding.AwayFromZero);
			return (ZoomAnchor)((row * 3) + column);
		}

		// Where a component length long stands along a side length long at a share of its room, margin in from both ends
		public static double Along(double share, double margin, double length, double partLength)
		{
			return margin + (PartPlace.Share(share) * Math.Max(0.0, length - (2.0 * margin) - partLength));
		}

		// The share of the room a component length long standing at offset has (Along's inverse), kept from 0 to 1; 0 when it has no room
		public static double ShareAt(double offset, double margin, double length, double partLength)
		{
			double room = length - (2.0 * margin) - partLength;
			return (room <= 0.0) ? 0.0 : PartPlace.Share((offset - margin) / room);
		}

		public bool Equals(PartPlace other)
		{
			return this.X.Equals(other.X) && this.Y.Equals(other.Y);
		}

		public override bool Equals(object obj)
		{
			return (obj is PartPlace other) && this.Equals(other);
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(this.X, this.Y);
		}

		public static bool operator ==(PartPlace left, PartPlace right) => left.Equals(right);

		public static bool operator !=(PartPlace left, PartPlace right) => !left.Equals(right);

		public override string ToString()
		{
			return "(" + this.X.ToString(CultureInfo.InvariantCulture) + ", " + this.Y.ToString(CultureInfo.InvariantCulture) + ")";
		}

		// A share kept from 0 to 1, NaN as 0
		private static double Share(double value)
		{
			return double.IsNaN(value) ? 0.0 : Math.Max(0.0, Math.Min(1.0, value));
		}

		// 0, 1 or 2 for a share of exactly 0, 0.5 or 1; -1 for any other
		private static int Step(double value)
		{
			return (value == 0.0) ? 0 : (value == 0.5) ? 1 : (value == 1.0) ? 2 : -1;
		}
	}
}
