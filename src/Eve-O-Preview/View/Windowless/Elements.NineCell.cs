using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>A part the Dummy canvas moves: a text label (.dprev-lbl, .dprev-isk), the status markers (.dprev-syms), the cycle group mark (.dprev-cyc).</summary>
	public enum NinePart
	{
		Label,
		Markers,
		CycleMark,
	}

	/// <summary>A part dropped in another cell: the part and its new column and row (0 to 2, from the top left).</summary>
	public sealed class NineCellMovedEventArgs : EventArgs
	{
		public NineCellMovedEventArgs(Element part, Point cell)
		{
			this.Part = part;
			this.Cell = cell;
		}

		public Element Part { get; }

		public Point Cell { get; }
	}

	/// <summary>
	/// 02's Dummy canvas (.dprev-canvas; 02-previews-dummy-preview-and-cycle-group-indicator.html 140-179, 00-shared-states-and-pickers.html
	/// 803-842 and 1610-1616; step 6): a 3 x 3 grid of cells over the preview's picture, its parts each in a cell. A part stands 6 px from the
	/// cell's left or right in the side columns and centred in the middle one, 5 px from its top or bottom in the top and bottom rows and
	/// centred in the middle one; two in one cell stand side by side 4 px apart (.dprev-pair), lined up as their row (top, middle, bottom). A
	/// part is dragged by the canvas's drag: it follows the pointer free (.dprev-drag), the cell under the pointer shows .dprev-snap, its place
	/// shows .dprev-ghost; a drop on a cell with room moves it there, the arriving part on the inside of the one already there (the canvas's
	/// middle side; my proposal Q3), and a drop on a full cell, outside the canvas, or Esc puts it back. The canvas clips what it holds to its
	/// inside (overflow hidden)
	/// </summary>
	public sealed class NineCellElement : BoxElement
	{
		/// <summary>The class of the canvas in the record.</summary>
		public const string CanvasClass = "dprev-canvas";

		/// <summary>A part's distance from its cell's left or right edge (left 6px, right 6px), and from its top or bottom (top 5px, bottom 5px).</summary>
		public const float SideInset = 6f;

		public const float EndInset = 5f;

		/// <summary>Two parts in one cell: the gap between them (.dprev-pair gap 4px), and the most a cell holds.</summary>
		public const float PairGap = 4f;

		public const int MostInCell = 2;

		/// <summary>The ghosts of the markers and of the cycle group mark: opacity 0.4 and 0.45 (00 1615, 1613).</summary>
		public const float MarkersGhostOpacity = 0.4f;

		public const float CycleGhostOpacity = 0.45f;

		/// <summary>A dragged box part's shadow: 2px 2px 0 (00 1614, 1616).</summary>
		public const float DragShadowOffset = 2f;

		/// <summary>The cycle group mark's icon halo: drop-shadow(0 0 1px rgba(0, 0, 0, 0.9)) (02 173; Token.CycleMarkHalo), its blur in px.</summary>
		public const float CycleHaloBlur = 1f;

		private static readonly Rectangle Everywhere = new Rectangle(-100000, -100000, 200000, 200000);

		private readonly float _border;
		private readonly Dictionary<Element, NinePart> _kinds = new Dictionary<Element, NinePart>();
		private readonly Dictionary<Element, Point> _cells = new Dictionary<Element, Point>();
		private readonly List<Element> _order = new List<Element>();

		/// <summary>A canvas with a border of a width all round (the record's 4 px): its cells are inside it.</summary>
		public NineCellElement(string name, float border)
			: base(name)
		{
			this._border = border;
			this.Clips = true;
		}

		/// <summary>A part was dropped in another cell (the page keeps where each part stands).</summary>
		public event EventHandler<NineCellMovedEventArgs> PartMoved;

		/// <summary>The canvas's inside: where its cells are (its padding box).</summary>
		public RectangleF Inner => new RectangleF(this.Bounds.X + this._border, this.Bounds.Y + this._border, Math.Max(0f, this.Bounds.Width - (2f * this._border)), Math.Max(0f, this.Bounds.Height - (2f * this._border)));

		// A canvas with no border (02's .dashed-host) clips its children at its edge, where its svg's outline is drawn; one with a border at Inner
		internal override bool ClipsInsideHairline => this._border > 0f;

		/// <summary>
		/// The status bleed the canvas shows, as the preview draws it (PreviewDummyPainter.GlowPicture and DrawGlow: OverlayLayout.GlowPixels):
		/// the status's look, the pulse's shape or the still one, and the share of the glow's alpha shown (the pulse's level, 1 at its top); null
		/// for none. It is drawn inside the border, under the canvas's own drawings and its parts
		/// </summary>
		public (BleedLook Look, bool Pulse, double Level)? Bleed { get; set; }

		/// <summary>The parts, in the order they stand in their cells.</summary>
		public IReadOnlyList<Element> Parts => this._order;

		/// <summary>Which part a recorded node is, by its class, or null: the canvas's own drawings (its stars, its grid lines).</summary>
		public static NinePart? PartOf(ElementData data)
		{
			string[] classes = data.Classes?.Split(' ') ?? new string[0];
			return classes.Contains("dprev-lbl") || classes.Contains("dprev-isk") ? NinePart.Label
				: classes.Contains("dprev-syms") ? NinePart.Markers
				: classes.Contains("dprev-cyc") ? NinePart.CycleMark
				: (NinePart?)null;
		}

		/// <summary>Takes a child as a part: it is dragged, and stands in the cell the layout puts it in until it moves.</summary>
		internal void TakePart(Element part, NinePart kind)
		{
			if (!ReferenceEquals(part.Parent, this))
			{
				throw new ArgumentException(part.Name + ": not a child of the canvas", nameof(part));
			}

			part.Draggable = true;
			this._kinds[part] = kind;
			this._order.Add(part);
		}

		public NinePart KindOf(Element part) => this._kinds[part];

		/// <summary>The cell a part stands in (column and row, 0 to 2).</summary>
		public Point CellOf(Element part)
		{
			this.Canvas?.FlushLayout();
			return this._cells[part];
		}

		/// <summary>The cell under a logical point inside the canvas (the nearest at its edge).</summary>
		public Point CellAt(PointF point)
		{
			RectangleF inner = this.Inner;
			int Third(float at, float start, float length) => length <= 0f ? 0 : Math.Max(0, Math.Min(2, (int)Math.Floor((at - start) / (length / 3f))));
			return new Point(Third(point.X, inner.Left, inner.Width), Third(point.Y, inner.Top, inner.Height));
		}

		/// <summary>A cell's place (the snap's: left, top, width and height 33.33 % of the inside, 00 816-819).</summary>
		public RectangleF CellBounds(Point cell)
		{
			RectangleF inner = this.Inner;
			float width = inner.Width / 3f;
			float height = inner.Height / 3f;
			return new RectangleF(inner.Left + (cell.X * width), inner.Top + (cell.Y * height), width, height);
		}

		/// <summary>Whether a cell has room for a part: fewer than two others in it.</summary>
		public bool HasRoom(Point cell, Element part)
		{
			return this._order.Count(p => !ReferenceEquals(p, part) && this._cells.TryGetValue(p, out Point at) && at == cell) < MostInCell;
		}

		/// <summary>Puts a part in a cell (where the page kept it), when the cell has room: false when it hasn't, or it stands there already.</summary>
		public bool Place(Element part, Point cell)
		{
			this.Canvas?.FlushLayout();
			if (!this._kinds.ContainsKey(part) || cell.X < 0 || cell.X > 2 || cell.Y < 0 || cell.Y > 2 || !this.HasRoom(cell, part) || this._cells[part] == cell)
			{
				return false;
			}

			List<Element> there = this._order.Where(p => !ReferenceEquals(p, part) && this._cells[p] == cell).ToList();
			this._order.Remove(part);
			if (there.Count == 0)
			{
				this._order.Add(part);
			}
			else
			{
				// The arriving part on the inside of the one there: before it in the right column, after it elsewhere
				int at = this._order.IndexOf(there[0]);
				this._order.Insert(cell.X == 2 ? at : at + 1, part);
			}

			this._cells[part] = cell;
			this.Arrange();
			this.Invalidate();
			return true;
		}

		public override bool AcceptsDrop(Element dragged, PointF point)
		{
			return dragged != null && this._kinds.ContainsKey(dragged) && this.Inner.Contains(point) && this.HasRoom(this.CellAt(point), dragged);
		}

		public override void Drop(Element dragged, PointF point)
		{
			Point cell = this.CellAt(point);
			if (this.Place(dragged, cell))
			{
				this.PartMoved?.Invoke(this, new NineCellMovedEventArgs(dragged, cell));
			}
		}

		// The pass put every part where the record draws it: a part met for the first time takes the cell its middle is in, then each part goes
		// to its cell's place
		internal override void LaidOut()
		{
			foreach (Element part in this._order.Where(p => !this._cells.ContainsKey(p)))
			{
				RectangleF b = part.Bounds;
				this._cells[part] = this.CellAt(new PointF(b.Left + (b.Width / 2f), b.Top + (b.Height / 2f)));
			}

			this.Arrange();
		}

		// Each cell's parts at their place: side by side, the group at its column's side or middle and its row's top, middle or bottom
		private void Arrange()
		{
			RectangleF inner = this.Inner;
			foreach (IGrouping<Point, Element> group in this._order.Where(p => p.Visible).GroupBy(p => this._cells[p]))
			{
				Point cell = group.Key;
				List<Element> parts = group.ToList();
				float width = parts.Sum(p => p.Bounds.Width) + (PairGap * (parts.Count - 1));
				float height = parts.Max(p => p.Bounds.Height);
				float left = cell.X == 0 ? inner.Left + SideInset : cell.X == 1 ? inner.Left + ((inner.Width - width) / 2f) : inner.Right - SideInset - width;
				float top = cell.Y == 0 ? inner.Top + EndInset : cell.Y == 1 ? inner.Top + ((inner.Height - height) / 2f) : inner.Bottom - EndInset - height;
				foreach (Element part in parts)
				{
					RectangleF b = part.Bounds;
					float y = cell.Y == 0 ? top : cell.Y == 1 ? top + ((height - b.Height) / 2f) : top + height - b.Height;
					NineCellElement.MoveBy(part, left - b.Left, y - b.Top);
					left += b.Width + PairGap;
				}
			}
		}

		// A part and what it holds moved, their laid-out lines with them (MoveTo shifts them: E5)
		private static void MoveBy(Element part, float dx, float dy)
		{
			if (Math.Abs(dx) < 0.001f && Math.Abs(dy) < 0.001f)
			{
				return;
			}

			RectangleF b = part.Bounds;
			part.MoveTo(new RectangleF(b.Left + dx, b.Top + dy, b.Width, b.Height));
		}

		// The canvas's own drawings first (its stars and grid lines), then a drag's looks, then the parts, as 00 draws them (3755-3779), all
		// inside the canvas's border
		internal override bool PaintChildren(PaintContext context, Rectangle clip)
		{
			Canvas canvas = this.Canvas;
			if (canvas == null)
			{
				return false;
			}

			Rectangle inside = Rectangle.Intersect(clip, context.Device(this.Inner));
			GraphicsState state = context.Graphics.Save();
			context.Graphics.SetClip(inside, CombineMode.Intersect);
			this.PaintBleed(context);
			foreach (Element child in this.Children.Where(c => !this._kinds.ContainsKey(c)))
			{
				canvas.PaintChild(context, child, inside);
			}

			Element dragged = canvas.DraggedElement != null && this._kinds.ContainsKey(canvas.DraggedElement) ? canvas.DraggedElement : null;
			if (dragged != null)
			{
				if (ReferenceEquals(canvas.DropTarget, this))
				{
					context.Box(this.CellBounds(this.CellAt(canvas.DragPoint)), 0f, Token.DummySnapBack, Token.DummyAccent);
				}

				this.PaintGhost(context, dragged);
				this.PaintDragged(context, dragged, new PointF(canvas.DragPoint.X - canvas.PressPoint.X, canvas.DragPoint.Y - canvas.PressPoint.Y));
			}

			foreach (Element part in this.Children.Where(c => this._kinds.ContainsKey(c) && !ReferenceEquals(c, dragged)))
			{
				canvas.PaintChild(context, part, inside);
			}

			context.Graphics.Restore(state);
			return true;
		}

		// The bleed's glow over the canvas's inside, one pixel of it to one device pixel, as the preview draws it over its picture
		private void PaintBleed(PaintContext context)
		{
			Rectangle device = context.Device(this.Inner);
			if (!this.Bleed.HasValue || device.Width <= 0 || device.Height <= 0)
			{
				return;
			}

			(BleedLook look, bool pulse, double level) = this.Bleed.Value;
			GraphicsState state = context.Graphics.Save();
			context.Graphics.TranslateTransform(device.X, device.Y);
			using (Bitmap glow = PreviewDummyPainter.GlowPicture(device.Size, look, pulse))
			{
				PreviewDummyPainter.DrawGlow(context.Graphics, glow, level);
			}

			context.Graphics.Restore(state);
		}

		// Where the part was: a label as .dprev-ghost (its dashed border and text in the ghost's orange, no outline), a box part faded with its
		// ghost border (.ghost)
		private void PaintGhost(PaintContext context, Element part)
		{
			if (part is LabelElement label)
			{
				label.PaintLook(context, null, Token.DummyGhostBorder, true, Token.DummyGhostText, null);
				return;
			}

			if (part is BoxElement box)
			{
				bool markers = this._kinds[part] == NinePart.Markers;
				this.PaintFaded(context, box, markers ? Token.DummySymsGhostBorder : Token.DummyCycGhostBorder, markers ? MarkersGhostOpacity : CycleGhostOpacity);
			}
		}

		// The part at the pointer: a label as .dprev-drag (its dark back, the accent border, its text and outline), a box part as .drag (the
		// accent border, its back, the 2 px shadow)
		private void PaintDragged(PaintContext context, Element part, PointF offset)
		{
			Point device = new Point(context.Px(offset.X), context.Px(offset.Y));
			GraphicsState state = context.Graphics.Save();
			context.Graphics.TranslateTransform(device.X, device.Y);
			if (part is LabelElement label)
			{
				label.PaintLook(context, Token.DummyDragBack, Token.DummyAccent, false, null, label.Outline);
			}
			else if (part is BoxElement box)
			{
				RectangleF b = box.Bounds;
				context.Box(new RectangleF(b.X + DragShadowOffset, b.Y + DragShadowOffset, b.Width, b.Height), box.Radius, Token.DummyDragShadow, null);
				context.Box(b, box.Radius, this._kinds[part] == NinePart.Markers ? Token.DummySymsDragBack : Token.DummyCycDragBack, Token.DummyAccent);
				foreach (Element child in box.Children)
				{
					this.Canvas.PaintChild(context, child, Everywhere);
				}
			}

			context.Graphics.Restore(state);
		}

		// A box part as it is, its border in another colour, laid over what is under it at an opacity (CSS opacity on the element)
		private void PaintFaded(PaintContext context, BoxElement box, Ink border, float opacity)
		{
			Rectangle device = context.Device(box.Bounds);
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
					box.PaintBox(inLayer, box.Fill, border);
					foreach (Element child in box.Children)
					{
						this.Canvas.PaintChild(inLayer, child, Everywhere);
					}
				}

				using (ImageAttributes faded = new ImageAttributes())
				{
					faded.SetColorMatrix(new ColorMatrix { Matrix33 = opacity });
					context.Graphics.DrawImage(layer, device, 0, 0, device.Width, device.Height, GraphicsUnit.Pixel, faded);
				}
			}
		}
	}
}
