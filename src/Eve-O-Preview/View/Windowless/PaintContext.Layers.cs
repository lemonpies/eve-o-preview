using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
#if !LINUX
using System.Collections.Generic;
using EveOPreview.View.Windowless.Direct2D;
#endif

namespace EveOPreview.View.Windowless
{
	/// <summary>The drawing state a paint saves and restores, as a Graphics' Save and Restore keep it: GDI+'s own, or a Direct2D surface's depth.</summary>
	public readonly struct PaintState
	{
		internal PaintState(GraphicsState gdi, int depth)
		{
			this.Gdi = gdi;
			this.Depth = depth;
		}

		internal GraphicsState Gdi { get; }

		internal int Depth { get; }
	}

	/// <summary>
	/// What a paint pushes and undoes: a clip, a move, a layer laid over at an opacity. On a GDI+ Graphics (a picture, a test, the Linux build)
	/// each is the Graphics call it always was (Save, SetClip, TranslateTransform, Restore, a layer drawn into a picture); on a window's Direct2D
	/// surface (Windows) the surface's own: an axis-aligned clip, a masked layer, the target's transform, a layer at an opacity
	/// </summary>
	public sealed partial class PaintContext
	{
#if !LINUX
		/// <summary>A paint on a window's Direct2D surface: the elements draw on its stand-in Graphics (D2DSurface.Proxy), which hands their drawing to it.</summary>
		internal PaintContext(D2DSurface d2d, float scale, Palette palette, string language)
			: this(d2d.Proxy, scale, palette, language)
		{
			this.D2D = d2d;
		}

		/// <summary>The window's Direct2D surface this paint draws on; null on a GDI+ Graphics.</summary>
		internal D2DSurface D2D { get; }

		/// <summary>Whether this paint draws on a window's Direct2D surface.</summary>
		public bool OnGpu => this.D2D != null;
#else
		/// <summary>Whether this paint draws on a window's Direct2D surface: never in the Linux build.</summary>
		public bool OnGpu => false;
#endif

		/// <summary>
		/// Whether this paint leaves the window's round corners to DWM (Canvas.SystemRoundsCorners, a live paint): the record's window box
		/// (BoxElement.IsWindowBox) is then drawn, and clips its children, square
		/// </summary>
		internal bool SquareWindow { get; set; }

		/// <summary>
		/// The drawing state now, to Restore to: the Graphics' (on the GPU the stand-in's, whose smoothing the elements set) and the surface's
		/// depth
		/// </summary>
		public PaintState Save()
		{
#if !LINUX
			if (this.D2D != null)
			{
				return new PaintState(this.Graphics.Save(), this.D2D.Save());
			}
#endif
			return new PaintState(this.Graphics.Save(), 0);
		}

		/// <summary>The drawing state as it was at a Save: every clip, move and layer since undone.</summary>
		public void Restore(PaintState state)
		{
#if !LINUX
			this.D2D?.Restore(state.Depth);
#endif
			this.Graphics.Restore(state.Gdi);
		}

		/// <summary>Draws inside a device rectangle too (GDI+'s SetClip with CombineMode.Intersect).</summary>
		public void Clip(Rectangle device)
		{
#if !LINUX
			if (this.D2D != null)
			{
				this.D2D.PushClip(device);
				return;
			}
#endif
			this.Graphics.SetClip(device, CombineMode.Intersect);
		}

		/// <summary>Draws inside a rectangle of fractional device px too (a text field's selection band).</summary>
		public void Clip(RectangleF device)
		{
#if !LINUX
			if (this.D2D != null)
			{
				this.D2D.PushClip(device);
				return;
			}
#endif
			this.Graphics.SetClip(device, CombineMode.Intersect);
		}

		/// <summary>
		/// Draws inside a region: Intersect, inside it too; Replace, inside it alone (a positioned element painted at the pass's end, whose
		/// clip was kept: on the GPU the pass's end has nothing else pushed, so inside it and the frame's own area)
		/// </summary>
		public void Clip(Region region, CombineMode mode)
		{
#if !LINUX
			if (this.D2D != null)
			{
				this.ClipOnGpu(region);
				return;
			}
#endif
			this.Graphics.SetClip(region, mode);
		}

		/// <summary>
		/// Draws unclipped (GDI+'s ResetClip): on the GPU, inside the frame's own area only. Called at the pass's top level, where nothing else is
		/// pushed (the lifted row, Canvas.PaintFloat)
		/// </summary>
		public void ResetClip()
		{
			if (!this.OnGpu)
			{
				this.Graphics.ResetClip();
			}
		}

		/// <summary>Moves what follows by device px (GDI+'s TranslateTransform).</summary>
		public void Move(float dx, float dy)
		{
#if !LINUX
			if (this.D2D != null)
			{
				this.D2D.Move(dx, dy);
				return;
			}
#endif
			this.Graphics.TranslateTransform(dx, dy);
		}

		/// <summary>
		/// Paints into one layer of a device rectangle laid over at an opacity (CSS opacity on an element): on GDI+ a picture painted by a new
		/// context and drawn at the opacity, on the GPU a Direct2D layer. paint gets a context of its own, as the picture's was, so an element in
		/// the layer is painted in it and never lifted out of it (Canvas.Lifts)
		/// </summary>
		public void InLayer(Rectangle device, float opacity, Action<PaintContext> paint)
		{
#if !LINUX
			if (this.D2D != null)
			{
				int depth = this.D2D.Save();
				try
				{
					this.D2D.PushOpacity(device, opacity);
					paint(new PaintContext(this.D2D, this.Scale, this.Palette, this.Language));
				}
				finally
				{
					this.D2D.Restore(depth);
				}

				return;
			}
#endif
			using (Bitmap layer = new Bitmap(device.Width, device.Height, PixelFormat.Format32bppPArgb))
			{
				using (Graphics graphics = Graphics.FromImage(layer))
				{
					graphics.TranslateTransform(-device.X, -device.Y);
					paint(new PaintContext(graphics, this.Scale, this.Palette, this.Language));
				}

				using (ImageAttributes faded = new ImageAttributes())
				{
					faded.SetColorMatrix(new ColorMatrix { Matrix33 = opacity });
					this.Graphics.DrawImage(layer, device, 0, 0, device.Width, device.Height, GraphicsUnit.Pixel, faded);
				}
			}
		}

#if !LINUX
		// A box's rounded fill as Direct2D's own rounded rectangle: the diameter at most the shorter side, as RoundedPath lays its arcs
		private bool FillRoundedOnGpu(Rectangle device, int radius, Color colour)
		{
			if (this.D2D == null)
			{
				return false;
			}

			this.D2D.FillRoundedRectangle(device, Math.Min(2 * radius, Math.Min(device.Width, device.Height)) / 2f, colour);
			return true;
		}

		// A rounded box's 1 px border as Direct2D's own stroke: the ring Box draws by GDI+ (Ring: the outer radius r, the inner r less a
		// hairline, round one centre), its centre line half a hairline in, so no path geometry is made for each box at each paint
		private bool BorderRoundedOnGpu(Rectangle device, int radius, Color colour)
		{
			if (this.D2D == null)
			{
				return false;
			}

			float half = this.Hairline / 2f;
			float r = Math.Min(2 * radius, Math.Min(device.Width, device.Height)) / 2f;
			RectangleF centred = new RectangleF(device.X + half, device.Y + half, device.Width - this.Hairline, device.Height - this.Hairline);
			this.D2D.DrawRoundedRectangle(centred, Math.Max(0f, r - half), colour, this.Hairline);
			return true;
		}

		private bool DiscOnGpu(Rectangle device, Color colour)
		{
			if (this.D2D == null)
			{
				return false;
			}

			this.D2D.FillEllipse(device, colour);
			return true;
		}

		// A rounded clip on the GPU: a layer masked by the rounded rectangle (Intersect) or by all but it (Exclude), its edge anti-aliased as
		// the browser clips a box's content (drift A4)
		private void ClipRoundedOnGpu(RoundedClip clip)
		{
			float radius = Math.Min(2f * Math.Max(0, clip.Radius), Math.Min(clip.Shape.Width, clip.Shape.Height)) / 2f;
			if (clip.Mode == CombineMode.Intersect)
			{
				this.D2D.PushMask(D2DFactory.RoundedGeometry(clip.Shape, radius), true);
				return;
			}

			// Exclude: the rounded rectangle cut out of a rectangle beyond the frame (every px the paint can reach)
			RectangleF beyond = RectangleF.Inflate(this.D2D.ClipBounds, 1f, 1f);
			beyond = RectangleF.Union(beyond, RectangleF.Inflate(clip.Shape, 1f, 1f));
			using (GraphicsPath outside = new GraphicsPath(FillMode.Alternate))
			using (GraphicsPath inside = PaintContext.RoundedPath(clip.Shape, (int)Math.Round(radius)))
			{
				outside.AddRectangle(beyond);
				outside.AddPath(inside, false);
				this.D2D.PushMask(D2DGeometry.Build(D2DFactory.Factory, outside, 0f), true);
			}
		}

		// A region's clip on the GPU: a rectangle's as an axis-aligned clip, any other as a layer masked by its rectangles, aliased as GDI+ clips
		private void ClipOnGpu(Region region)
		{
			RectangleF[] scans;
			using (Matrix identity = new Matrix())
			{
				scans = region.GetRegionScans(identity);
			}

			if (scans.Length == 1)
			{
				this.D2D.PushClip(scans[0]);
				return;
			}

			List<D2DGeometry.Figure> figures = new List<D2DGeometry.Figure>();
			foreach (RectangleF r in scans)
			{
				D2DGeometry.Figure figure = new D2DGeometry.Figure { Start = r.Location, Closed = true };
				figure.Segments.Add((false, new[] { new PointF(r.Right, r.Top) }));
				figure.Segments.Add((false, new[] { new PointF(r.Right, r.Bottom) }));
				figure.Segments.Add((false, new[] { new PointF(r.Left, r.Bottom) }));
				figures.Add(figure);
			}

			this.D2D.PushMask(D2DGeometry.Build(D2DFactory.Factory, figures, FillMode.Alternate), false);
		}
#else
		private bool FillRoundedOnGpu(Rectangle device, int radius, Color colour)
		{
			return false;
		}

		private bool BorderRoundedOnGpu(Rectangle device, int radius, Color colour)
		{
			return false;
		}

		private bool DiscOnGpu(Rectangle device, Color colour)
		{
			return false;
		}
#endif
	}
}
