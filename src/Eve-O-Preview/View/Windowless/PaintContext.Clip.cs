using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace EveOPreview.View.Windowless
{
	/// <summary>A rounded clip as PaintContext.Clipped takes it: a device rectangle, its corner radius in device px and how it clips.</summary>
	public readonly struct RoundedClip
	{
		public RoundedClip(Rectangle shape, int radius, CombineMode mode)
		{
			this.Shape = shape;
			this.Radius = radius;
			this.Mode = mode;
		}

		public Rectangle Shape { get; }

		public int Radius { get; }

		public CombineMode Mode { get; }
	}

	/// <summary>
	/// The rounded clip, anti-aliased as the browser clips a box's content at its rounded edge (drift A4: the mock-ups blend the corner
	/// pixels; 00's .cp-cmp, light, has 47C1F6, 6DC2E9 and A9B6C1 at (63..65,196) where an aliased clip painted 38BDF8, 38BDF8 and ACACB3).
	/// The build's corner px still differ from Edge's (41BFF6 where Edge has 47C1F6 at 63,196); not accepted. A GDI+ clip is aliased, so
	/// the content is painted twice: once straight onto the surface inside the device px the shape covers whole (every fill reaches the
	/// surface, and PaintRecorder, as before), and once into a small layer per corner, whose px the shape covers in part are laid over the
	/// surface at the part covered (16 x 16 samples a px), as the browser lays a clipped layer
	/// </summary>
	public sealed partial class PaintContext
	{
		// Samples a px along each side in a rounded corner: 256 levels, as many as a colour channel has
		private const int Samples = 16;

		// The context whose corner layer this context paints (Clipped), else none
		private readonly PaintContext _parent;

		// The rounded clips painted inside now, outermost first, with the clip each started from
		private readonly List<(RoundedClip Clip, Region Outer, Region Partial)> _rounded = new List<(RoundedClip, Region, Region)>();

		private PaintContext(Graphics graphics, PaintContext parent)
			: this(graphics, parent.Scale, parent.Palette, parent.Language)
		{
			this._parent = parent;
		}

		/// <summary>The paint pass this context belongs to: itself, or for a rounded clip's corner layer the context that clipped.</summary>
		internal PaintContext Root => this._parent?.Root ?? this;

		/// <summary>
		/// Paints inside a rounded clip (Intersect: inside the shape, Exclude: outside it), its corners anti-aliased. paint gets the context to
		/// paint in and the device rectangle it paints for: the area, then each corner's part of it (an element's children outside it are
		/// skipped there, Canvas.PaintElement). A paint pass meets it twice, so it holds no state of its own between the two
		/// </summary>
		public void Clipped(RoundedClip clip, Rectangle area, Action<PaintContext, Rectangle> paint)
		{
			if (clip.Mode != CombineMode.Intersect && clip.Mode != CombineMode.Exclude)
			{
				throw new ArgumentException($"a rounded clip intersects or excludes, not {clip.Mode}", nameof(clip));
			}

			Graphics g = this.Graphics;
			using (Matrix world = g.Transform)
			{
				ClipMask mask = ClipMask.Of(clip, world);
				Region outer = g.Clip;
				GraphicsState state = g.Save();
				this._rounded.Add((clip, outer, mask.Partial(world)));
				try
				{
					using (Region hard = clip.Mode == CombineMode.Intersect ? mask.Full(world) : mask.Any(world))
					{
						g.SetClip(hard, clip.Mode);
					}

					paint(this, area);
				}
				finally
				{
					(RoundedClip _, Region kept, Region partial) = this._rounded[this._rounded.Count - 1];
					this._rounded.RemoveAt(this._rounded.Count - 1);
					kept.Dispose();
					partial.Dispose();
					g.Restore(state);
				}

				foreach (ClipMask.Corner corner in mask.Corners)
				{
					this.PaintCorner(corner, clip.Mode, world, area, paint);
				}
			}
		}

		/// <summary>Paints inside every rounded clip of a list, the first outermost (each Clipped inside the one before).</summary>
		public void Clipped(IReadOnlyList<RoundedClip> clips, Rectangle area, Action<PaintContext, Rectangle> paint)
		{
			this.ClippedFrom(clips, 0, area, paint);
		}

		/// <summary>
		/// The clip an element painted later waits with (Canvas.Positioned.cs): the Graphics' clip with the px each rounded clip it is inside
		/// covers in part, and those rounded clips, so that painting it inside them (Clipped) at the pass's end blends their corners as here
		/// </summary>
		internal (Region Clip, RoundedClip[] Rounded) ClipToKeep()
		{
			Region kept = this.Graphics.Clip;
			RoundedClip[] rounded = new RoundedClip[this._rounded.Count];
			for (int i = 0; i < this._rounded.Count; i++)
			{
				(RoundedClip clip, Region outer, Region partial) = this._rounded[i];
				using (Region corner = partial.Clone())
				{
					corner.Intersect(outer);
					kept.Union(corner);
				}

				rounded[i] = clip;
			}

			return (kept, rounded);
		}

		private void ClippedFrom(IReadOnlyList<RoundedClip> clips, int index, Rectangle area, Action<PaintContext, Rectangle> paint)
		{
			if (index == clips.Count)
			{
				paint(this, area);
				return;
			}

			this.Clipped(clips[index], area, (inner, where) => inner.ClippedFrom(clips, index + 1, where, paint));
		}

		// A corner's px covered in part: the content painted into a layer of the corner's box inside the clip it started from, each px kept at
		// the part covered (Exclude: uncovered), then laid over the surface
		private void PaintCorner(ClipMask.Corner corner, CombineMode mode, Matrix world, Rectangle area, Action<PaintContext, Rectangle> paint)
		{
			Rectangle box = corner.Box;
			Graphics g = this.Graphics;
			Rectangle where = Rectangle.Intersect(area, ClipMask.ToWorld(box, world));
			if (where.Width <= 0 || where.Height <= 0)
			{
				return;
			}

			using (Bitmap layer = new Bitmap(box.Width, box.Height, PixelFormat.Format32bppPArgb))
			{
				using (Graphics graphics = Graphics.FromImage(layer))
				using (Matrix toLayer = world.Clone())
				using (Region outer = g.Clip)
				{
					toLayer.Translate(-box.X, -box.Y, MatrixOrder.Append);
					graphics.Transform = toLayer;
					graphics.Clip = outer;
					graphics.SmoothingMode = g.SmoothingMode;
					graphics.PixelOffsetMode = g.PixelOffsetMode;
					graphics.TextRenderingHint = g.TextRenderingHint;
					graphics.TextContrast = g.TextContrast;
					graphics.InterpolationMode = g.InterpolationMode;
					graphics.CompositingQuality = g.CompositingQuality;
					paint(new PaintContext(graphics, this), where);
				}

				ClipMask.Apply(layer, corner, mode);
				GraphicsState state = g.Save();
				g.ResetTransform();
				g.CompositingMode = CompositingMode.SourceOver;
				g.InterpolationMode = InterpolationMode.NearestNeighbor;
				g.PixelOffsetMode = PixelOffsetMode.Half;
				g.DrawImage(layer, box, 0, 0, box.Width, box.Height, GraphicsUnit.Pixel);
				g.Restore(state);
			}
		}

		// The px a rounded rectangle covers on the surface (device px after the Graphics' transform): whole, or in part with the part covered
		private sealed class ClipMask
		{
			private readonly List<Rectangle> _full = new List<Rectangle>();
			private readonly List<Rectangle> _any = new List<Rectangle>();

			public List<Corner> Corners { get; } = new List<Corner>();

			public static ClipMask Of(RoundedClip clip, Matrix world)
			{
				float[] m = world.Elements;
				if (m[1] != 0f || m[2] != 0f)
				{
					throw new InvalidOperationException("a rounded clip under a rotated or skewed transform: the engine only moves and scales");
				}

				RectangleF s = RectangleF.FromLTRB(
					(clip.Shape.Left * m[0]) + m[4], (clip.Shape.Top * m[3]) + m[5], (clip.Shape.Right * m[0]) + m[4], (clip.Shape.Bottom * m[3]) + m[5]);
				// As RoundedPath lays its arcs: the diameter at most the shorter side
				float d = Math.Min(2f * Math.Max(0, clip.Radius), Math.Min(clip.Shape.Width, clip.Shape.Height));
				float rx = d * m[0] / 2f;
				float ry = d * m[3] / 2f;
				ClipMask mask = new ClipMask();
				if (s.Width <= 0f || s.Height <= 0f)
				{
					return mask;
				}

				int top = (int)Math.Floor(s.Top);
				int bottom = (int)Math.Ceiling(s.Bottom);
				int left = (int)Math.Floor(s.Left);
				int right = (int)Math.Ceiling(s.Right);
				// The columns a row's coverage can change in: the left and the right corner's, and the px the straight sides cut
				int leftEnd = Math.Min(right, (int)Math.Ceiling(s.Left + rx) + 1);
				int rightStart = Math.Max(leftEnd, (int)Math.Floor(s.Right - rx) - 1);
				Dictionary<int, Dictionary<Point, float>> quarters = new Dictionary<int, Dictionary<Point, float>>();
				(int Full0, int Full1, int Any0, int Any1) run = (0, 0, 0, 0);
				int runTop = top;
				for (int y = top; y <= bottom; y++)
				{
					(int, int, int, int) row = (0, 0, 0, 0);
					if (y < bottom)
					{
						int full0 = int.MaxValue, full1 = int.MinValue, any0 = int.MaxValue, any1 = int.MinValue;
						void Take(int x, float c)
						{
							if (c <= 0f)
							{
								return;
							}

							any0 = Math.Min(any0, x);
							any1 = Math.Max(any1, x + 1);
							if (c >= 1f)
							{
								full0 = Math.Min(full0, x);
								full1 = Math.Max(full1, x + 1);
								return;
							}

							int quarter = (x + 0.5f < (s.Left + s.Right) / 2f ? 0 : 1) + (y + 0.5f < (s.Top + s.Bottom) / 2f ? 0 : 2);
							if (!quarters.TryGetValue(quarter, out Dictionary<Point, float> part))
							{
								quarters[quarter] = part = new Dictionary<Point, float>();
							}

							part[new Point(x, y)] = c;
						}

						for (int x = left; x < leftEnd; x++)
						{
							Take(x, ClipMask.Coverage(x, y, s, rx, ry));
						}

						for (int x = Math.Max(leftEnd, rightStart); x < right; x++)
						{
							Take(x, ClipMask.Coverage(x, y, s, rx, ry));
						}

						// The middle: as one px of it (the straight sides only)
						if (rightStart > leftEnd)
						{
							float c = ClipMask.Coverage(leftEnd, y, s, rx, ry);
							if (c >= 1f)
							{
								full0 = Math.Min(full0, leftEnd);
								full1 = Math.Max(full1, rightStart);
							}

							for (int x = leftEnd; c > 0f && c < 1f && x < rightStart; x++)
							{
								Take(x, c);
							}

							if (c > 0f)
							{
								any0 = Math.Min(any0, leftEnd);
								any1 = Math.Max(any1, rightStart);
							}
						}

						row = (full0 < full1 ? full0 : 0, full0 < full1 ? full1 : 0, any0 < any1 ? any0 : 0, any0 < any1 ? any1 : 0);
					}

					// Rows alike make one rectangle
					if (y == bottom || !row.Equals(run))
					{
						if (y > runTop)
						{
							if (run.Full1 > run.Full0)
							{
								mask._full.Add(Rectangle.FromLTRB(run.Full0, runTop, run.Full1, y));
							}

							if (run.Any1 > run.Any0)
							{
								mask._any.Add(Rectangle.FromLTRB(run.Any0, runTop, run.Any1, y));
							}
						}

						run = row;
						runTop = y;
					}
				}

				foreach (Dictionary<Point, float> part in quarters.Values)
				{
					mask.Corners.Add(new Corner(part));
				}

				return mask;
			}

			// The part of the px at (x, y) inside the rounded rectangle s with corner radii rx, ry
			private static float Coverage(int x, int y, RectangleF s, float rx, float ry)
			{
				float across = Math.Min(x + 1f, s.Right) - Math.Max(x, s.Left);
				float down = Math.Min(y + 1f, s.Bottom) - Math.Max(y, s.Top);
				if (across <= 0f || down <= 0f)
				{
					return 0f;
				}

				bool inCorner = rx > 0f && ry > 0f && (x < s.Left + rx || x + 1f > s.Right - rx) && (y < s.Top + ry || y + 1f > s.Bottom - ry);
				if (!inCorner)
				{
					return across * down;
				}

				int inside = 0;
				for (int j = 0; j < Samples; j++)
				{
					float py = y + ((j + 0.5f) / Samples);
					for (int i = 0; i < Samples; i++)
					{
						if (ClipMask.Inside(x + ((i + 0.5f) / Samples), py, s, rx, ry))
						{
							inside++;
						}
					}
				}

				return inside / (float)(Samples * Samples);
			}

			private static bool Inside(float x, float y, RectangleF s, float rx, float ry)
			{
				if (x < s.Left || x >= s.Right || y < s.Top || y >= s.Bottom)
				{
					return false;
				}

				float cx = x < s.Left + rx ? s.Left + rx : x > s.Right - rx ? s.Right - rx : x;
				float cy = y < s.Top + ry ? s.Top + ry : y > s.Bottom - ry ? s.Bottom - ry : y;
				float dx = (x - cx) / rx;
				float dy = (y - cy) / ry;
				return (dx * dx) + (dy * dy) <= 1f;
			}

			/// <summary>The px covered whole, in the Graphics' world coordinates.</summary>
			public Region Full(Matrix world)
			{
				return ClipMask.RegionOf(this._full, world);
			}

			/// <summary>The px covered at all, in the Graphics' world coordinates.</summary>
			public Region Any(Matrix world)
			{
				return ClipMask.RegionOf(this._any, world);
			}

			/// <summary>The px covered in part, in the Graphics' world coordinates.</summary>
			public Region Partial(Matrix world)
			{
				List<Rectangle> px = new List<Rectangle>();
				foreach (Corner corner in this.Corners)
				{
					foreach (Point p in corner.Parts.Keys)
					{
						px.Add(new Rectangle(p, new Size(1, 1)));
					}
				}

				return ClipMask.RegionOf(px, world);
			}

			public static Rectangle ToWorld(Rectangle surface, Matrix world)
			{
				float[] m = world.Elements;
				return Rectangle.FromLTRB(
					(int)Math.Floor((surface.Left - m[4]) / m[0]), (int)Math.Floor((surface.Top - m[5]) / m[3]),
					(int)Math.Ceiling((surface.Right - m[4]) / m[0]), (int)Math.Ceiling((surface.Bottom - m[5]) / m[3]));
			}

			// Each px of the layer kept at the part covered (Exclude: the part uncovered); a px not covered in part is painted straight or not at all
			public static void Apply(Bitmap layer, Corner corner, CombineMode mode)
			{
				Rectangle box = corner.Box;
				BitmapData data = layer.LockBits(new Rectangle(0, 0, layer.Width, layer.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
				try
				{
					byte[] bytes = new byte[data.Stride * data.Height];
					Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
					for (int y = 0; y < layer.Height; y++)
					{
						for (int x = 0; x < layer.Width; x++)
						{
							float kept = corner.Parts.TryGetValue(new Point(box.X + x, box.Y + y), out float c) ? (mode == CombineMode.Intersect ? c : 1f - c) : 0f;
							int at = (y * data.Stride) + (x * 4);
							for (int b = 0; b < 4; b++)
							{
								bytes[at + b] = (byte)Math.Round(bytes[at + b] * kept);
							}
						}
					}

					Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
				}
				finally
				{
					layer.UnlockBits(data);
				}
			}

			private static Region RegionOf(List<Rectangle> surface, Matrix world)
			{
				Region region = new Region(Rectangle.Empty);
				foreach (Rectangle r in surface)
				{
					region.Union(r);
				}

				using (Matrix back = world.Clone())
				{
					back.Invert();
					region.Transform(back);
				}

				return region;
			}

			/// <summary>One corner's px covered in part (a quarter of the shape), with its box on the surface.</summary>
			public sealed class Corner
			{
				public Corner(Dictionary<Point, float> parts)
				{
					this.Parts = parts;
					int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
					foreach (Point p in parts.Keys)
					{
						left = Math.Min(left, p.X);
						top = Math.Min(top, p.Y);
						right = Math.Max(right, p.X + 1);
						bottom = Math.Max(bottom, p.Y + 1);
					}

					this.Box = Rectangle.FromLTRB(left, top, right, bottom);
				}

				public Dictionary<Point, float> Parts { get; }

				public Rectangle Box { get; }
			}
		}
	}
}
