using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>A part the Dummy canvas moves: a text label (.dprev-lbl, .dprev-isk), the status markers (.dprev-syms), the cycle group mark (.dprev-cyc), the DPS meter's two lines (.dprev-dps).</summary>
	public enum NinePart
	{
		Label,
		Markers,
		CycleMark,
		Damage,
	}

	/// <summary>A part dropped at another place: the part and its new place (PartPlace: a share of the room it can move in).</summary>
	public sealed class NineCellMovedEventArgs : EventArgs
	{
		public NineCellMovedEventArgs(Element part, PartPlace place)
		{
			this.Part = part;
			this.Place = place;
		}

		public Element Part { get; }

		public PartPlace Place { get; }
	}

	/// <summary>
	/// 02's Dummy canvas (.dprev-canvas; 02-previews-dummy-preview-and-cycle-group-indicator.html 140-179, 00-shared-states-and-pickers.html
	/// 803-842 and 1610-1616; step 6): the preview's picture with its parts, each anywhere on it (b). A part stands at its place (PartPlace),
	/// the share of the room it can move: inside the canvas's border less 6 px at the left and right and 5 px at the top and bottom, less its
	/// own size, so a part never crosses the border and the nine places the 3 x 3 grid lines guide to are the shares 0, 0.5 and 1. Parts may
	/// overlap. A part is dragged by the canvas's drag: it follows the pointer (.dprev-drag), kept inside the border, its place shows
	/// .dprev-ghost; a drop with the pointer on the canvas moves it where its dragged copy stands, and a drop outside the canvas, or Esc,
	/// puts it back. The canvas clips what it holds to its inside (overflow hidden)
	/// </summary>
	public sealed partial class NineCellElement : BoxElement
	{
		/// <summary>The class of the canvas in the record.</summary>
		public const string CanvasClass = "dprev-canvas";

		/// <summary>A part's least distance from the canvas's inside left or right edge (left 6px, right 6px), and from its top or bottom (top 5px, bottom 5px).</summary>
		public const float SideInset = 6f;

		public const float EndInset = 5f;

		/// <summary>Two parts a record draws in one cell of its grid stand side by side this far apart (.dprev-pair gap 4px): where a part is first met.</summary>
		public const float PairGap = 4f;

		/// <summary>The ghosts of the markers and of the cycle group mark: opacity 0.4 and 0.45 (00 1615, 1613).</summary>
		public const float MarkersGhostOpacity = 0.4f;

		public const float CycleGhostOpacity = 0.45f;

		/// <summary>A dragged box part's shadow: 2px 2px 0 (00 1614, 1616).</summary>
		public const float DragShadowOffset = 2f;

		/// <summary>The cycle group mark's icon halo: drop-shadow(0 0 1px rgba(0, 0, 0, 0.9)) (02 173; Token.CycleMarkHalo), its blur in px.</summary>
		public const float CycleHaloBlur = 1f;

		// The record's names of the canvas's grid lines (dprev-gv1, dprev-gv2, dprev-gh1, dprev-gh2)
		private const string GuidePrefix = "dprev-g";

		private static readonly Rectangle Everywhere = new Rectangle(-100000, -100000, 200000, 200000);

		private readonly float _border;
		private readonly Dictionary<Element, NinePart> _kinds = new Dictionary<Element, NinePart>();
		private readonly Dictionary<Element, PartPlace> _places = new Dictionary<Element, PartPlace>();
		// The grid cell each part the record draws stands in, until the page or a drop gives it a place of its own (DrawnPlaces)
		private readonly Dictionary<Element, Point> _drawnCells = new Dictionary<Element, Point>();
		private readonly List<Element> _order = new List<Element>();
		private (Size Size, BleedLook Look, bool Pulse, Bitmap Picture)? _glow;

		/// <summary>A canvas with a border of a width all round (the record's 4 px): its parts are inside it.</summary>
		public NineCellElement(string name, float border)
			: base(name)
		{
			this._border = border;
			this.Clips = true;
		}

		/// <summary>A part was dropped at another place (the page keeps where each part stands).</summary>
		public event EventHandler<NineCellMovedEventArgs> PartMoved;

		/// <summary>The canvas's inside: where its parts are (its padding box).</summary>
		public RectangleF Inner => new RectangleF(this.Bounds.X + this._border, this.Bounds.Y + this._border, Math.Max(0f, this.Bounds.Width - (2f * this._border)), Math.Max(0f, this.Bounds.Height - (2f * this._border)));

		// A canvas with no border (02's .dashed-host) clips its children at its edge, where its svg's outline is drawn; one with a border at Inner
		internal override bool ClipsInsideHairline => this._border > 0f;

		/// <summary>
		/// The status bleed the canvas shows, as the preview's glow window draws it (GlowPicture.Make and Draw: OverlayLayout.GlowPixels):
		/// the status's look, the pulse's shape or the still one, and the share of the glow's alpha shown (the pulse's level, 1 at its top); null
		/// for none. It is drawn inside the border, under the canvas's own drawings and its parts
		/// </summary>
		public (BleedLook Look, bool Pulse, double Level)? Bleed { get; set; }

		/// <summary>
		/// The active client border the canvas shows round its edge, painted as a preview paints it (ThumbnailOverlay.PaintBorder, and Flow's
		/// comets by DualCometBorder): its colour, its thickness (px at 100 %, drawn at ContentScale), its style and how far round Flow's comets
		/// are; null for none. It is drawn over the bleed and the canvas's own drawings, under its parts, and moves no part
		/// </summary>
		public (Color Colour, int Thickness, OutlineStyle Style, double Lap)? ActiveBorder { get; set; }

		private void PaintActiveBorder(PaintContext context)
		{
			if (!(this.ActiveBorder is (Color colour, int thickness, OutlineStyle style, double lap)))
			{
				return;
			}

			Rectangle device = context.Device(this.Bounds);
			int width = Math.Max(1, context.Px(thickness * this.ContentScale));
			if (style == OutlineStyle.DualComet)
			{
				DualCometBorder.Paint(context.Graphics, device, width, colour, lap, this._cometBrush ??= new SolidBrush(colour), device);
				return;
			}

			// As on the preview's overlay: smoothed, and the outer half of the line's glow cut off at the edge
			PaintState state = context.Save();
			context.Clip(device);
			context.Move(device.X, device.Y);
			context.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			context.Graphics.PixelOffsetMode = PixelOffsetMode.Default;
			ThumbnailOverlay.PaintBorder(context.Graphics, device.Size, colour, width, style);
			context.Restore(state);
		}

		// The one brush of every comet paint, made with the first
		private SolidBrush _cometBrush;

		/// <summary>The parts, in the order the record draws them.</summary>
		public IReadOnlyList<Element> Parts => this._order;

		/// <summary>Which part a recorded node is, by its class, or null: the canvas's own drawings (its stars, its grid lines).</summary>
		public static NinePart? PartOf(ElementData data)
		{
			string[] classes = data.Classes?.Split(' ') ?? new string[0];
			return classes.Contains("dprev-lbl") || classes.Contains("dprev-isk") ? NinePart.Label
				: classes.Contains("dprev-syms") ? NinePart.Markers
				: classes.Contains("dprev-cyc") ? NinePart.CycleMark
				: classes.Contains("dprev-dps") ? NinePart.Damage
				: (NinePart?)null;
		}

		/// <summary>Takes a child as a part: it is dragged, and stands where the record draws it until it moves.</summary>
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

		/// <summary>The place a part stands at (PartPlace: the share of its room across and down, 0 to 1).</summary>
		public PartPlace PlaceOf(Element part)
		{
			this.Canvas?.FlushLayout();
			return this._places[part];
		}

		/// <summary>Puts a part at a place (where the page kept it), each share kept from 0 to 1: false when it is no part, or stands there already.</summary>
		public bool Place(Element part, PartPlace place)
		{
			this.Canvas?.FlushLayout();
			PartPlace kept = place.Clamp();
			if (!this._kinds.ContainsKey(part))
			{
				return false;
			}

			// From now on the part keeps its own place, wherever the record draws it
			this._drawnCells.Remove(part);
			if (this._places.TryGetValue(part, out PartPlace at) && at == kept)
			{
				return false;
			}

			this._places[part] = kept;
			this.Arrange();
			this.Invalidate();
			return true;
		}

		/// <summary>The box a part's dragged copy stands in, its top left moved by an offset and kept inside the canvas's border less the insets.</summary>
		public RectangleF DraggedBounds(Element part, PointF offset)
		{
			RectangleF inner = this.Inner;
			RectangleF b = part.Bounds;
			float left = NineCellElement.Keep(b.Left + offset.X, inner.Left + this.SideRoom, inner.Right - this.SideRoom - b.Width);
			float top = NineCellElement.Keep(b.Top + offset.Y, inner.Top + this.EndRoom, inner.Bottom - this.EndRoom - b.Height);
			return new RectangleF(left, top, b.Width, b.Height);
		}

		// A drop with the pointer anywhere on the canvas, its border included
		public override bool AcceptsDrop(Element dragged, PointF point)
		{
			return dragged != null && this._kinds.ContainsKey(dragged) && this.Bounds.Contains(point);
		}

		// The part goes where its dragged copy stands: the pointer's way from where it was pressed, kept inside the border; its place to three
		// decimals, as a profile keeps it
		public override void Drop(Element dragged, PointF point)
		{
			Canvas canvas = this.Canvas;
			if (canvas == null || dragged == null || !this._kinds.ContainsKey(dragged))
			{
				return;
			}

			RectangleF at = this.DraggedBounds(dragged, new PointF(point.X - canvas.PressPoint.X, point.Y - canvas.PressPoint.Y));
			PartPlace dropped = this.PlaceAt(dragged, at.Location);
			// An axis the part has no room on keeps its share: a drop can say nothing about it (a wide symbol block dragged down)
			PartPlace now = this.PlaceOf(dragged);
			RectangleF inner = this.Inner;
			bool across = inner.Width - (2f * this.SideRoom) - dragged.Bounds.Width > 0f;
			bool down = inner.Height - (2f * this.EndRoom) - dragged.Bounds.Height > 0f;
			PartPlace place = new PartPlace(across ? dropped.X : now.X, down ? dropped.Y : now.Y).Rounded(NineCellElement.PlaceDecimals);
			if (this.Place(dragged, place))
			{
				this.PartMoved?.Invoke(this, new NineCellMovedEventArgs(dragged, place));
			}
		}

		// The decimals a dropped place keeps (ThumbnailConfiguration.RestrictedPlace's)
		private const int PlaceDecimals = 3;

		// The pass put every part where the record draws it: a part met for the first time stands in the grid cell its middle is in, and each
		// part the page or a drop has not placed yet takes the place it is drawn at in its cell (DrawnPlaces); then each part goes to its place.
		// The cells are read before the canvas takes the preview's size (FitPreview), as the record draws them
		internal override void LaidOut()
		{
			foreach (Element met in this._order.Where(p => !this._places.ContainsKey(p) && !this._drawnCells.ContainsKey(p)))
			{
				this._drawnCells[met] = this.CellOfMiddle(met.Bounds);
			}

			this.FitPreview();

			foreach (KeyValuePair<Element, PartPlace> drawn in this.DrawnPlaces())
			{
				this._places[drawn.Key] = drawn.Value;
			}

			this.Arrange();
		}

		// The places of the parts the record draws, as its 3 x 3 grid of cells draws them at the canvas's size now: a part 6 px from its cell's
		// left or right in the side columns and centred in the middle one, 5 px from its top or bottom in the top and bottom rows and centred in
		// the middle one (a part alone in its cell: the place 0, 0.5 or 1 across and down); two shown in one cell side by side PairGap apart,
		// lined up as their row (.dprev-pair), each at the place that keeps it there
		private Dictionary<Element, PartPlace> DrawnPlaces()
		{
			Dictionary<Element, PartPlace> places = new Dictionary<Element, PartPlace>();
			RectangleF inner = this.Inner;
			foreach (IGrouping<Point, Element> group in this._order.Where(p => this._drawnCells.ContainsKey(p)).GroupBy(p => this._drawnCells[p]))
			{
				Point cell = group.Key;
				List<Element> shown = group.Where(p => p.Visible).ToList();
				foreach (Element alone in group.Where(p => !p.Visible || shown.Count == 1))
				{
					places[alone] = new PartPlace(cell.X / 2.0, cell.Y / 2.0);
				}

				if (shown.Count < 2)
				{
					continue;
				}

				float width = shown.Sum(p => p.Bounds.Width) + (this.PairRoom * (shown.Count - 1));
				float height = shown.Max(p => p.Bounds.Height);
				float left = cell.X == 0 ? inner.Left + this.SideRoom : cell.X == 1 ? inner.Left + ((inner.Width - width) / 2f) : inner.Right - this.SideRoom - width;
				float top = cell.Y == 0 ? inner.Top + this.EndRoom : cell.Y == 1 ? inner.Top + ((inner.Height - height) / 2f) : inner.Bottom - this.EndRoom - height;
				foreach (Element part in shown)
				{
					RectangleF b = part.Bounds;
					float y = cell.Y == 0 ? top : cell.Y == 1 ? top + ((height - b.Height) / 2f) : top + height - b.Height;
					places[part] = this.PlaceAt(part, new PointF(left, y));
					left += b.Width + this.PairRoom;
				}
			}

			return places;
		}

		// The cell of the record's 3 x 3 grid a box's middle is in (the nearest at the canvas's edge)
		private Point CellOfMiddle(RectangleF box)
		{
			RectangleF inner = this.Inner;
			int Third(float at, float start, float length) => length <= 0f ? 0 : Math.Max(0, Math.Min(2, (int)Math.Floor((at - start) / (length / 3f))));
			return new Point(Third(box.Left + (box.Width / 2f), inner.Left, inner.Width), Third(box.Top + (box.Height / 2f), inner.Top, inner.Height));
		}

		// The place of a part whose top left stands at a point (PartPlace.ShareAt across and down)
		private PartPlace PlaceAt(Element part, PointF location)
		{
			RectangleF inner = this.Inner;
			RectangleF b = part.Bounds;
			return new PartPlace(PartPlace.ShareAt(location.X - inner.Left, this.SideRoom, inner.Width, b.Width), PartPlace.ShareAt(location.Y - inner.Top, this.EndRoom, inner.Height, b.Height));
		}

		// The top left of a part at a place (PartPlace.Along across and down)
		private PointF SpotOf(Element part, PartPlace place)
		{
			RectangleF inner = this.Inner;
			RectangleF b = part.Bounds;
			return new PointF(inner.Left + (float)PartPlace.Along(place.X, this.SideRoom, inner.Width, b.Width), inner.Top + (float)PartPlace.Along(place.Y, this.EndRoom, inner.Height, b.Height));
		}

		// A value kept from least to most (least where the two cross: a part larger than its room)
		private static float Keep(float value, float least, float most)
		{
			return most < least ? least : Math.Max(least, Math.Min(most, value));
		}

		// Each shown part at its place
		private void Arrange()
		{
			foreach (Element part in this._order.Where(p => p.Visible && this._places.ContainsKey(p)))
			{
				RectangleF b = part.Bounds;
				PointF at = this.SpotOf(part, this._places[part]);
				NineCellElement.MoveBy(part, at.X - b.Left, at.Y - b.Top);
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
		// inside the canvas's border; the active client border round the edge between the drawings and the parts
		internal override bool PaintChildren(PaintContext context, Rectangle clip)
		{
			Canvas canvas = this.Canvas;
			if (canvas == null)
			{
				return false;
			}

			Rectangle inside = Rectangle.Intersect(clip, context.Device(this.Inner));
			PaintState state = context.Save();
			context.Clip(inside);
			this.PaintBleed(context);
			foreach (Element child in this.Children.Where(c => !this._kinds.ContainsKey(c)))
			{
				if (child.Name.StartsWith(GuidePrefix, StringComparison.Ordinal))
				{
					this.PaintGuide(context, child, inside);
				}
				else
				{
					canvas.PaintChild(context, child, inside);
				}
			}

			context.Restore(state);
			this.PaintActiveBorder(context);
			state = context.Save();
			context.Clip(inside);
			Element dragged = canvas.DraggedElement != null && this._kinds.ContainsKey(canvas.DraggedElement) ? canvas.DraggedElement : null;
			if (dragged != null)
			{
				// No cell snaps any more: the ghost where the part was, its copy where it would be dropped, kept inside the border
				RectangleF b = dragged.Bounds;
				RectangleF at = this.DraggedBounds(dragged, new PointF(canvas.DragPoint.X - canvas.PressPoint.X, canvas.DragPoint.Y - canvas.PressPoint.Y));
				this.PaintGhost(context, dragged);
				this.PaintDragged(context, dragged, new PointF(at.Left - b.Left, at.Top - b.Top));
			}

			foreach (Element part in this.Children.Where(c => this._kinds.ContainsKey(c) && !ReferenceEquals(c, dragged)))
			{
				canvas.PaintChild(context, part, inside);
			}

			context.Restore(state);
			return true;
		}

		// A grid line (.dprev-gv1, .dprev-gh1: the 3 x 3 cells' dividers) painted round the status markers' block, never through it: the block's
		// back is see-through, and a divider across a row of symbols read as a split in it
		private void PaintGuide(PaintContext context, Element guide, Rectangle inside)
		{
			List<RoundedClip> around = this._order
				.Where(p => p.Visible && this._kinds[p] == NinePart.Markers)
				.Select(p => context.Device(p.Bounds))
				.Where(b => b.IntersectsWith(inside))
				.Select(b => new RoundedClip(b, 0, CombineMode.Exclude))
				.ToList();
			context.Clipped(around, inside, (inner, where) => this.Canvas.PaintChild(inner, guide, where));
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
			PaintState state = context.Save();
			context.Move(device.X, device.Y);
			GlowPicture.Draw(context.Graphics, this.GlowOf(device.Size, look, pulse), level);
			context.Restore(state);
		}

		// The glow's picture at a size, made once for a look and kept while only the pulse's level changes (each step of the Dummy's pulse
		// draws the same picture at another alpha, as the preview's glow window changes only its constant alpha)
		private Bitmap GlowOf(Size size, BleedLook look, bool pulse)
		{
			if (this._glow == null || this._glow.Value.Size != size || !this._glow.Value.Look.Equals(look) || this._glow.Value.Pulse != pulse)
			{
				this._glow?.Picture.Dispose();
				this._glow = (size, look, pulse, GlowPicture.Make(size, look, pulse));
			}

			return this._glow.Value.Picture;
		}

		protected override void Detached()
		{
			this._glow?.Picture.Dispose();
			this._glow = null;
			this._cometBrush?.Dispose();
			this._cometBrush = null;
			base.Detached();
		}

		// Where the part was: a label as .dprev-ghost (its dashed border and text in the ghost's orange, no outline), the DPS meter's block in
		// that look too, a box part faded with its ghost border (.ghost)
		private void PaintGhost(PaintContext context, Element part)
		{
			if (part is LabelElement label)
			{
				label.PaintLook(context, null, Token.DummyGhostBorder, true, Token.DummyGhostText, null);
				return;
			}

			if (part is BoxElement text && this._kinds[part] == NinePart.Damage)
			{
				context.DashedBox(text.Bounds, text.Radius, null, Token.DummyGhostBorder);
				foreach (LabelElement line in text.Children.OfType<LabelElement>())
				{
					line.PaintLook(context, null, null, false, Token.DummyGhostText, null);
				}

				return;
			}

			if (part is BoxElement box)
			{
				bool markers = this._kinds[part] == NinePart.Markers;
				this.PaintFaded(context, box, markers ? Token.DummySymsGhostBorder : Token.DummyCycGhostBorder, markers ? MarkersGhostOpacity : CycleGhostOpacity);
			}
		}

		// The part where a drop would put it (moved with the pointer, kept inside the border): a label as .dprev-drag (its dark back, the accent border, its text and outline), a box part as .drag (the
		// accent border, its back, the 2 px shadow)
		private void PaintDragged(PaintContext context, Element part, PointF offset)
		{
			Point device = new Point(context.Px(offset.X), context.Px(offset.Y));
			PaintState state = context.Save();
			context.Move(device.X, device.Y);
			if (part is LabelElement label)
			{
				label.PaintLook(context, Token.DummyDragBack, Token.DummyAccent, false, null, label.Outline);
			}
			else if (part is BoxElement text && this._kinds[part] == NinePart.Damage)
			{
				context.Box(text.Bounds, text.Radius, Token.DummyDragBack, Token.DummyAccent);
				foreach (LabelElement line in text.Children.OfType<LabelElement>())
				{
					line.PaintLook(context, null, null, false, line.LiveInk, line.Outline);
				}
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

			context.Restore(state);
		}

		// A box part as it is, its border in another colour, laid over what is under it at an opacity (CSS opacity on the element)
		private void PaintFaded(PaintContext context, BoxElement box, Ink border, float opacity)
		{
			Rectangle device = context.Device(box.Bounds);
			if (device.Width <= 0 || device.Height <= 0)
			{
				return;
			}

			context.InLayer(device, opacity, inLayer =>
			{
				box.PaintBox(inLayer, box.Fill, border);
				foreach (Element child in box.Children)
				{
					this.Canvas.PaintChild(inLayer, child, Everywhere);
				}
			});
		}
	}
}
