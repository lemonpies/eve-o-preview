using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// Where a drag under way would drop (00-shared-states-and-pickers.html section 5, CSS 541 and 774-780): a row moved inside its own list
	/// shows the 2 px drop line on the border between the rows where it would land (margin -1: centred on that border), with its 6 x 6 marker 2
	/// px in and 2 px above the line (radius 1), drawn at 3994 (light 4049); a box that takes a drop from elsewhere shows a 2 px border in the
	/// accent (.tbox.drop-active, drawn at 3834, light 3900). The dragged row's own looks: its place left behind and the row lifted at the
	/// pointer (ListRowElement, Elements.RowDrag.cs; point 4)
	/// </summary>
	public partial class Canvas
	{
		public const float DropLineHeight = 2f;
		public const float DropMarkerSize = 6f;
		public const float DropMarkerInset = 2f;
		public const float DropMarkerRadius = 1f;
		public const float DropBorder = 2f;

		private PointF _dragPoint;
		private Element _floating;

		// What the lifted row is painted against: everywhere (it stands over the window, outside its list)
		private static readonly Rectangle Everywhere = new Rectangle(-100000, -100000, 200000, 200000);

		/// <summary>Where the pointer is while a drag is under way, and where the dragged element was taken (logical px).</summary>
		internal PointF DragPoint => this._dragPoint;

		internal PointF PressPoint => this._pressPoint;

		/// <summary>The dragged row while the canvas paints it lifted at the pointer (ListRowElement.Lifted, TableRowElement.Lifted).</summary>
		internal Element FloatingRow => this._floating;

		// The row a drag under way moves: a list's row, or a table's runtime row where its table reorders by drag (.1); null for another
		// drag
		private Element DraggedRow => this._drag is IDraggableRow ? this._drag : null;

		/// <summary>
		/// Where the lifted row stands while a row is dragged (logical px; empty: none): the point it was taken by stays under the pointer, at
		/// the size of what is lifted (the row, or the page's own lifted row)
		/// </summary>
		public RectangleF FloatBounds
		{
			get
			{
				if (!(this.DraggedRow is Element row))
				{
					return RectangleF.Empty;
				}

				RectangleF lifted = ((IDraggableRow)row).LiftedElement.Bounds;
				return new RectangleF(row.Bounds.X + this._dragPoint.X - this._pressPoint.X, row.Bounds.Y + this._dragPoint.Y - this._pressPoint.Y, lifted.Width, lifted.Height);
			}
		}

		/// <summary>
		/// What a row's drag draws beside the elements in their places (logical px): the lifted row with its shadow, the drop line with its
		/// marker, and the drop target where withTarget (its border, and any look it takes as the target). Null for another drag (a dummy
		/// preview's part): the canvas repaints whole for it
		/// </summary>
		private RectangleF? DragPicture(bool withTarget = true)
		{
			if (this.DraggedRow == null)
			{
				return null;
			}

			RectangleF area = RectangleF.Empty;
			void Take(RectangleF part)
			{
				area = area.IsEmpty ? part : part.IsEmpty ? area : RectangleF.Union(area, part);
			}

			RectangleF lifted = this.FloatBounds;
			Take(lifted);
			if (Palette.Look(ElementKind.ListRow, "Float", StateSlot.DragUnderWay)?.Shadow is (float x, float y, Ink _))
			{
				lifted.Offset(x, y);
				Take(lifted);
			}

			RectangleF line = this.DropLineBounds;
			if (!line.IsEmpty)
			{
				Take(line);
				Take(new RectangleF(line.Left + DropMarkerInset, line.Top - DropMarkerInset, DropMarkerSize, DropMarkerSize));
			}

			if (withTarget && this._dropTarget != null)
			{
				Take(this._dropTarget.Bounds);
			}

			return area;
		}

		// The window under a row's drag, painted once at its size and scale (the elements in their places, the dragged row's place left behind
		// and the focus's mark): each move of the drag repaints from it and paints only the drop place and the lifted row over it, live
		private Bitmap _dragScene;
		private float _dragSceneScale;

		/// <summary>Whether the window under the row being dragged is held painted (the moves of the drag repaint from it).</summary>
		internal bool HoldsDragScene => this._dragScene != null;

		/// <summary>Test seam: whether a row's drag repaints from the window painted once under it (false: every paint paints it all, as before).</summary>
		internal bool PaintsDragFromScene { get; set; } = true;

		/// <summary>The window painted under a drag goes: the next paint of the drag paints it again (an element changed, the drag ended).</summary>
		internal void DropDragScene()
		{
			this._dragScene?.Dispose();
			this._dragScene = null;
		}

		/// <summary>
		/// Paints a row's drag from the window painted once under it (the drop place and the lifted row painted live over it, then the window's
		/// round edge, as PaintCanvas paints them): true where it did; false where no row is dragged on screen, a pass is due or the paint is
		/// scaled, turned or moved by part of a px (a picture), and PaintCanvas paints as always. A paint moved by whole px is the window's own:
		/// its double buffer for a part repaint (Invalidate of the drag's area) is that part's size, moved by the part's place
		/// </summary>
		private bool PaintDragFromScene(Graphics graphics, Rectangle clip)
		{
			Size size = this.ClientSize;
			if (!this.PaintsDragFromScene || this.DraggedRow == null || !this.OnScreen || this._layoutDue || size.Width <= 0 || size.Height <= 0)
			{
				return false;
			}

			using (Matrix transform = graphics.Transform)
			{
				if (!Canvas.MovesByWholePx(transform))
				{
					return false;
				}
			}

			Rectangle whole = new Rectangle(Point.Empty, size);
			if (this._dragScene == null || this._dragScene.Size != size || this._dragSceneScale != this.EngineScale)
			{
				this.DropDragScene();
				Bitmap scene = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
				using (Graphics inScene = Graphics.FromImage(scene))
				{
					PaintContext sceneContext = new PaintContext(inScene, this.EngineScale, this.Palette, this._language);
					sceneContext.FillDevice(whole, this.Background);
					this.PaintInFlowThenPositioned(sceneContext, Rectangle.Inflate(whole, 1, 1));
					this.PaintFocus(sceneContext);
				}

				this._dragScene = scene;
				this._dragSceneScale = this.EngineScale;
			}

			Rectangle shown = Rectangle.Intersect(clip, whole);
			if (shown.Width > 0 && shown.Height > 0)
			{
				// Copied px for px, as painted
				GraphicsState state = graphics.Save();
				graphics.CompositingMode = CompositingMode.SourceCopy;
				graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
				graphics.PixelOffsetMode = PixelOffsetMode.Half;
				graphics.DrawImage(this._dragScene, shown, shown, GraphicsUnit.Pixel);
				graphics.Restore(state);
			}

			PaintContext context = new PaintContext(graphics, this.EngineScale, this.Palette, this._language);
			this.PaintDrop(context);
			this.PaintFloat(context);
			if (this.WindowRadius > 0f)
			{
				context.WindowEdge(whole, this.WindowRadius, this.Background);
			}

			return true;
		}

		// A transform that only moves, by whole px: the window painted once is copied px for px under it
		private static bool MovesByWholePx(Matrix transform)
		{
			float[] m = transform.Elements;
			return Math.Abs(m[0] - 1f) < 0.0001f && Math.Abs(m[3] - 1f) < 0.0001f && m[1] == 0f && m[2] == 0f
				&& Math.Abs(m[4] - (float)Math.Round(m[4])) < 0.0001f && Math.Abs(m[5] - (float)Math.Round(m[5])) < 0.0001f;
		}

		// Repaints a logical area with the paint margin (nothing off screen, nor while a due pass will repaint everything)
		private void InvalidateLogical(RectangleF area)
		{
			if (!area.IsEmpty && this.OnScreen && !this._layoutDue)
			{
				this.Invalidate(Rectangle.Inflate(this.ToDevice(area), this.PaintMargin, this.PaintMargin));
			}
		}

		// The lifted row over everything, moved by whole device px to where it stands
		private void PaintFloat(PaintContext context)
		{
			if (!(this.DraggedRow is Element row))
			{
				return;
			}

			Element lifted = ((IDraggableRow)row).LiftedElement;
			RectangleF at = this.FloatBounds;
			GraphicsState state = context.Graphics.Save();
			context.Graphics.ResetClip();
			context.Graphics.TranslateTransform(context.Px(at.X - lifted.Bounds.X), context.Px(at.Y - lifted.Bounds.Y));
			this._floating = row;
			this.PaintElement(context, lifted, Everywhere);
			this._floating = null;
			context.Graphics.Restore(state);
		}

		// A faded ghost (07's rows): the row as it is, its children included, at 48 % over what is under it, and its dashed lines
		private void PaintFaded(PaintContext context, ListRowElement row)
		{
			Rectangle device = context.Device(row.Bounds);
			if (device.Width <= 0 || device.Height <= 0)
			{
				return;
			}

			using (Bitmap layer = new Bitmap(device.Width, device.Height, PixelFormat.Format32bppPArgb))
			{
				using (Graphics graphics = Graphics.FromImage(layer))
				{
					graphics.TranslateTransform(-device.X, -device.Y);
					PaintContext inLayer = new PaintContext(graphics, context.Scale, context.Palette, context.Language);
					row.Paint(inLayer);
					foreach (Element child in row.Children)
					{
						this.PaintElement(inLayer, child, Everywhere);
					}

					// The dashes fade with the row: they stand on the same element as its opacity (00:1594; the batch 1 review's finding 4)
					row.PaintDashes(inLayer, Palette.Look(ElementKind.ListRow, "Faded", StateSlot.DragUnderWay).Border.Value);
				}

				using (ImageAttributes faded = new ImageAttributes())
				{
					faded.SetColorMatrix(new ColorMatrix { Matrix33 = ListRowElement.FadedOpacity });
					context.Graphics.DrawImage(layer, device, 0, 0, device.Width, device.Height, GraphicsUnit.Pixel, faded);
				}
			}
		}

		/// <summary>The drop line's place while a row would move inside its list (logical px; empty: none).</summary>
		public RectangleF DropLineBounds
		{
			get
			{
				// A list's row moved inside its list, a table's inside its table (TableRows.DropLine): the line where it would land
				return this._drag is IDraggableRow row ? row.DropLine(this._dropTarget, this._dragPoint) : RectangleF.Empty;
			}
		}

		private void PaintDrop(PaintContext context)
		{
			if (this._drag == null || this._dropTarget == null)
			{
				return;
			}

			RectangleF line = this.DropLineBounds;
			if (!line.IsEmpty)
			{
				Ink ink = Palette.Look(ElementKind.ListBox, "Reorder", StateSlot.DropPlace).Fill.Value;
				context.FillRect(line, ink);
				context.Box(new RectangleF(line.Left + DropMarkerInset, line.Top - DropMarkerInset, DropMarkerSize, DropMarkerSize), DropMarkerRadius, ink, null);
				return;
			}

			// A row over its own list or table: the line only
			if (this._drag is IDraggableRow own && own.InOwn(this._dropTarget))
			{
				return;
			}

			// A box that takes the row from elsewhere: its 2 px border in the accent, at the box's own radius (.tbox.drop-active keeps
			// .tbox's --rad-box; its focus target is a row, square)
			Ink border = Palette.Look(ElementKind.ListBox, "Target", StateSlot.DropPlace).Border.Value;
			Rectangle device = context.Device(this._dropTarget.Bounds);
			int radius = context.Px(this._dropTarget.ClipRadius);
			int width = context.Px(DropBorder);
			context.RingDevice(device, radius, Rectangle.Inflate(device, -width, -width), Math.Max(0, radius - width), context.Palette[border]);
		}
	}
}
