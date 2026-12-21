#if !LINUX
using System;
using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.View.Windowless.Direct2D
{
	/// <summary>
	/// The surface's drawing state, as a Graphics' Save and Restore keep it: what is pushed (an axis-aligned clip, a layer with a mask or an
	/// opacity, a move) in order, each undone by Restore down to a saved depth. The frame's own clip, its device area, lies under them all
	/// </summary>
	internal sealed partial class D2DSurface
	{
		// The layers made for the target, reused from the bottom up: a layer is pushed once at a time
		private readonly List<IntPtr> _layers = new List<IntPtr>();
		private int _layersUsed;

		private readonly List<Entry> _stack = new List<Entry>();

		// The move now (device px) and the clip now (device px, the axis-aligned clips' intersection)
		private PointF _offset;
		private RectangleF _clip;
		// Active PushOpacity layers: inside one the layer starts transparent so text switches to grayscale until the last one pops
		private int _opacityDepth;

		private enum Pushed
		{
			Clip,
			Layer,
			OpacityLayer,
			Move,
		}

		/// <summary>The depth to Restore to: what is pushed now.</summary>
		public int Save()
		{
			return this._stack.Count;
		}

		/// <summary>Undoes what was pushed since a Save, the last first.</summary>
		public void Restore(int depth)
		{
			while (this._stack.Count > depth)
			{
				this.Pop();
			}
		}

		/// <summary>The clip now (the axis-aligned clips' intersection), in the coordinates the elements draw in (the move taken off).</summary>
		public RectangleF ClipBounds => new RectangleF(this._clip.X - this._offset.X, this._clip.Y - this._offset.Y, this._clip.Width, this._clip.Height);

		/// <summary>Draws inside a rectangle too (an aliased clip, as GDI+ clips), in the elements' coordinates.</summary>
		public void PushClip(RectangleF rect)
		{
			this._stack.Add(new Entry(Pushed.Clip, this._offset, this._clip, IntPtr.Zero));
			this._clip = RectangleF.Intersect(this._clip, new RectangleF(rect.X + this._offset.X, rect.Y + this._offset.Y, rect.Width, rect.Height));
			D2D1_RECT_F clip = new D2D1_RECT_F(rect);
			this._methods.PushAxisAlignedClip(this._target, ref clip, D2D.ANTIALIAS_MODE_ALIASED);
		}

		/// <summary>
		/// Draws inside a geometry's area too, its edge anti-aliased (a rounded clip): a layer masked by it, in the elements' coordinates. The
		/// surface owns the geometry from here and releases it when the layer is undone
		/// </summary>
		public void PushMask(IntPtr geometry, bool smooth)
		{
			IntPtr layer;
			try
			{
				layer = this.Layer();
			}
			catch
			{
				// No layer made (ComTable.Check): the geometry is released here, as nothing pushed owns it, and the frame is given up (Render)
				ComTable.Release(ref geometry);
				throw;
			}

			this._stack.Add(new Entry(Pushed.Layer, this._offset, this._clip, geometry));
			// At full opacity outside an opacity layer, initialize the mask layer from the opaque pixels already painted underneath so
			// ClearType text inside rounded dialogs, cards and popups blends against the real background instead of transparent pixels
			D2D1_LAYER_PARAMETERS parameters = new D2D1_LAYER_PARAMETERS
			{
				ContentBounds = D2D1_RECT_F.Infinite,
				GeometricMask = geometry,
				MaskAntialiasMode = smooth ? D2D.ANTIALIAS_MODE_PER_PRIMITIVE : D2D.ANTIALIAS_MODE_ALIASED,
				MaskTransform = D2D1_MATRIX_3X2_F.Identity,
				Opacity = 1f,
				OpacityBrush = IntPtr.Zero,
				LayerOptions = this._opacityDepth == 0 ? D2D.LAYER_OPTIONS_INITIALIZE_FOR_CLEARTYPE : D2D.LAYER_OPTIONS_NONE,
			};
			this._methods.PushLayer(this._target, ref parameters, layer);
		}

		/// <summary>
		/// Draws what follows inside a rectangle as one layer laid over at an opacity (CSS opacity on an element): an aliased clip to the
		/// rectangle, as the picture GDI+ lays over is as large as it, and the layer at the opacity; both undone by Restore
		/// </summary>
		public void PushOpacity(Rectangle rect, float opacity)
		{
			this.PushClip(rect);
			IntPtr layer = this.Layer();
			this._stack.Add(new Entry(Pushed.OpacityLayer, this._offset, this._clip, IntPtr.Zero));
			D2D1_LAYER_PARAMETERS parameters = new D2D1_LAYER_PARAMETERS
			{
				ContentBounds = new D2D1_RECT_F(rect),
				GeometricMask = IntPtr.Zero,
				MaskAntialiasMode = D2D.ANTIALIAS_MODE_ALIASED,
				MaskTransform = D2D1_MATRIX_3X2_F.Identity,
				Opacity = Math.Max(0f, Math.Min(1f, opacity)),
				OpacityBrush = IntPtr.Zero,
				LayerOptions = D2D.LAYER_OPTIONS_NONE,
			};
			this._methods.PushLayer(this._target, ref parameters, layer);
			// An opacity layer starts transparent (copying the background would blend it twice): switch text to grayscale so ClearType
			// never corrupts glyphs drawn onto transparent pixels
			this._opacityDepth++;
			if (this._opacityDepth == 1)
			{
				this._methods.SetTextAntialiasMode(this._target, D2D.TEXT_ANTIALIAS_MODE_GRAYSCALE);
			}
		}

		/// <summary>Moves what follows by device px (a Graphics' TranslateTransform), undone by Restore.</summary>
		public void Move(float dx, float dy)
		{
			this._stack.Add(new Entry(Pushed.Move, this._offset, this._clip, IntPtr.Zero));
			this._offset = new PointF(this._offset.X + dx, this._offset.Y + dy);
			this.ApplyOffset();
		}

		// A frame starts: no move, the frame's clip at the bottom of the state, ClearType text
		private void StartFrame(Rectangle area)
		{
			this._antialias = -1;
			this._offset = PointF.Empty;
			this._clip = area;
			this._opacityDepth = 0;
			this.ApplyOffset();
			this._methods.SetTextAntialiasMode(this._target, D2D.TEXT_ANTIALIAS_MODE_CLEARTYPE);
			D2D1_RECT_F clip = new D2D1_RECT_F(area);
			this._methods.PushAxisAlignedClip(this._target, ref clip, D2D.ANTIALIAS_MODE_ALIASED);
		}

		// A frame ends, however its paint ended: what is still pushed is undone, then the frame's own clip
		private void EndFrame()
		{
			this.Restore(0);
			this._methods.PopAxisAlignedClip(this._target);
		}

		private void ApplyOffset()
		{
			D2D1_MATRIX_3X2_F move = D2D1_MATRIX_3X2_F.Placed(1f, this._offset.X, this._offset.Y);
			this._methods.SetTransform(this._target, ref move);
		}

		private void Pop()
		{
			Entry entry = this._stack[this._stack.Count - 1];
			this._stack.RemoveAt(this._stack.Count - 1);
			switch (entry.Kind)
			{
				case Pushed.Clip:
					this._methods.PopAxisAlignedClip(this._target);
					break;
				case Pushed.Layer:
					this._methods.PopLayer(this._target);
					this._layersUsed--;
					IntPtr mask = entry.Mask;
					ComTable.Release(ref mask);
					break;
				case Pushed.OpacityLayer:
					this._methods.PopLayer(this._target);
					this._layersUsed--;
					if (this._opacityDepth > 0 && --this._opacityDepth == 0)
					{
						this._methods.SetTextAntialiasMode(this._target, D2D.TEXT_ANTIALIAS_MODE_CLEARTYPE);
					}
					break;
				default:
					this._offset = entry.Offset;
					this.ApplyOffset();
					break;
			}

			this._clip = entry.Clip;
		}

		// A layer for the next push: the one this depth used before, else a new one
		private IntPtr Layer()
		{
			if (this._layersUsed == this._layers.Count)
			{
				ComTable.Check(this._methods.CreateLayer(this._target, IntPtr.Zero, out IntPtr layer), "CreateLayer");
				this._layers.Add(layer);
			}

			return this._layers[this._layersUsed++];
		}

		// One thing pushed, with the move and the clip it undoes to, and the mask it releases (a layer's)
		private readonly struct Entry
		{
			public Entry(Pushed kind, PointF offset, RectangleF clip, IntPtr mask)
			{
				this.Kind = kind;
				this.Offset = offset;
				this.Clip = clip;
				this.Mask = mask;
			}

			public Pushed Kind { get; }

			public PointF Offset { get; }

			public RectangleF Clip { get; }

			public IntPtr Mask { get; }
		}
	}
}
#endif
