using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View.Windowless
{
	/// <summary>How a dragged row's place in its list looks while the drag is under way (00 section 5; point 4).</summary>
	public enum RowGhost
	{
		// 02's status rows and 04's table rows (.st-row.ghost 664-668, tr.ghost td 576-580; drawn 3643, 3974): the ghost's fill and text with
		// a 1 px dashed line above and below
		Dashed,
		// 07's rows (.src-row.s07.ghost 1594, drawn 6124): the row as it is at 48 % with a 1 px dashed line above and below
		Faded,
	}

	/// <summary>
	/// A row a drag moves: a list's row (ListRowElement) or a table's runtime row where its table reorders by drag (TableRowElement; .1). The
	/// canvas paints it lifted and its place as its ghost, and draws its drop line, the same way for both
	/// </summary>
	internal interface IDraggableRow
	{
		/// <summary>What is painted lifted at the pointer: the row, or the page's own lifted row (ListRowElement.Float).</summary>
		Element LiftedElement { get; }

		/// <summary>Whether the canvas is painting it lifted, at the pointer.</summary>
		bool Lifted { get; }

		/// <summary>Whether its place is painted as a dashed ghost while it is dragged.</summary>
		bool DashedGhost { get; }

		/// <summary>The rows its drag moves, in their order: itself, or every selected one where it is one of several.</summary>
		IReadOnlyList<Element> DraggedRows { get; }

		/// <summary>The drop line's place where the row would land over a target at a point (logical px; empty: none).</summary>
		RectangleF DropLine(Element target, PointF point);

		/// <summary>Whether a target is the row's own list or table, over which the drop line alone is drawn, never the target's ring.</summary>
		bool InOwn(Element target);
	}

	/// <summary>
	/// A list row dragged (00 section 5; point 4): its place left behind takes its ghost look (Ghost) while the row follows the pointer
	/// lifted, the point it was taken by staying under the pointer (Canvas.PaintFloat). The lifted row is the row itself in 00's lifted look
	/// (02's .st-row.dragged: the row's fill, a 1 px accent border, radius 4, its name in the lifted text and a 2 px shadow) or, where the
	/// page draws a lifted row of its own, that element (Float: 04's .dnd-float-tr, 07's .src-row.s07.dnd-float, built from the page's
	/// data). A row dropped on a valid place moves there; anywhere else it goes back and nothing changes (Canvas.PointerUp)
	/// </summary>
	public partial class ListRowElement : IDraggableRow
	{
		// --rad-cell (00 27); its shadow is its look's (.st-row.dragged, StateLook.Shadow)
		public const float LiftedRadius = 4f;
		// .src-row.s07.ghost: opacity 0.48 (00 1594)
		public const float FadedOpacity = 0.48f;
		// A 1 px dashed line as the browser draws it: 3 px dashes 3 px apart
		public const float Dash = 3f;

		/// <summary>The look of its place while it is dragged.</summary>
		public RowGhost Ghost { get; set; }

		/// <summary>
		/// The lifted row where the page draws one of its own (laid out at its own place: the canvas moves it to the pointer), or null: the row
		/// itself in the lifted look
		/// </summary>
		public Element Float { get; set; }

		/// <summary>Whether the canvas is painting it lifted, at the pointer.</summary>
		internal bool Lifted => ReferenceEquals(this.Canvas?.FloatingRow, this);

		/// <summary>Whether it is dragged and painted in its place: its ghost.</summary>
		internal bool LeftBehind => (this.State & ElementStates.Dragging) != 0 && !this.Lifted;

		Element IDraggableRow.LiftedElement => this.Float ?? this;

		bool IDraggableRow.Lifted => this.Lifted;

		bool IDraggableRow.DashedGhost => this.LeftBehind && this.Ghost == RowGhost.Dashed;

		IReadOnlyList<Element> IDraggableRow.DraggedRows => this.List?.RowsDraggedWith(this) ?? new[] { this };

		// Moved inside its own list: the line below the row it lands on when it moves down, above it when it moves up; none over another target
		// or where it lands in its own place
		RectangleF IDraggableRow.DropLine(Element target, PointF point)
		{
			if (!(target is ListBoxElement list) || !ReferenceEquals(this.Parent, list))
			{
				return RectangleF.Empty;
			}

			int from = list.Rows.ToList().IndexOf(this);
			int to = list.DropIndex(point);
			if (to == from)
			{
				return RectangleF.Empty;
			}

			RectangleF place = list.Rows[to].Bounds;
			float border = to > from ? place.Bottom : place.Top;
			return new RectangleF(place.Left, border - (Canvas.DropLineHeight / 2f), place.Width, Canvas.DropLineHeight);
		}

		bool IDraggableRow.InOwn(Element target) => this.Parent is ListBoxElement source && ReferenceEquals(source, target);

		/// <summary>
		/// The text colour a label in a dragged row takes: in its dashed ghost every text the ghost's (.st-row.ghost .c-nm, .c-rk, .grip); lifted,
		/// its name the lifted text (.st-row.dragged .c-nm) and the other texts their own; null: its own
		/// </summary>
		internal static Ink? DragTextOf(Element label, Token own)
		{
			// The row the label is: a list's row, or a table's runtime row (.1: a table's row's ghost is always dashed, 00's tr.ghost td);
			// one branch for both
			for (Element walk = label.Parent; walk != null; walk = walk.Parent)
			{
				if (!(walk is IDraggableRow row))
				{
					continue;
				}

				(bool lifted, bool dashed) = (row.Lifted, row.DashedGhost);
				if (lifted)
				{
					return own == Token.RowName || own == Token.Text ? Palette.Look(ElementKind.ListRow, "Float", StateSlot.DragUnderWay).Text : null;
				}

				return dashed ? Palette.Look(ElementKind.ListRow, "Ghost", StateSlot.DragUnderWay).Text : null;
			}

			return null;
		}

		/// <summary>
		/// A dragged row's look under its contents, a list's row's or a table's runtime row's (one routine for both): lifted, the lifted look's
		/// shadow and its fill at radius 4; a dashed ghost, the ghost's fill. With edges, its edges too in the same pass (a list's row: the
		/// lifted look's border, the ghost's dashes); without, PaintDragOver draws them over the contents (a table's row, whose cells paint
		/// between). False: not dragged so, the row's usual paint (a faded ghost is the usual paint, which the canvas draws at 48 % with its
		/// dashes over it: Canvas.PaintFaded)
		/// </summary>
		internal static bool PaintDragUnder(PaintContext context, RectangleF b, bool lifted, bool dashed, bool edges)
		{
			if (lifted)
			{
				StateLook look = Palette.Look(ElementKind.ListRow, "Float", StateSlot.DragUnderWay);
				if (look.Shadow is (float x, float y, Ink shadow))
				{
					context.Box(new RectangleF(b.X + x, b.Y + y, b.Width, b.Height), LiftedRadius, shadow, null);
				}

				context.Box(b, LiftedRadius, look.Fill, edges ? look.Border : null);
				return true;
			}

			if (!dashed)
			{
				return false;
			}

			StateLook ghost = Palette.Look(ElementKind.ListRow, "Ghost", StateSlot.DragUnderWay);
			context.FillRect(b, ghost.Fill.Value);
			if (edges)
			{
				ListRowElement.PaintDashes(context, b, ghost.Border.Value);
			}

			return true;
		}

		/// <summary>A dragged row's edges over its contents (PaintDragUnder without edges): the lifted look's 1 px border, or the ghost's dashes.</summary>
		internal static void PaintDragOver(PaintContext context, RectangleF b, bool lifted, bool dashed)
		{
			if (lifted)
			{
				context.Box(b, LiftedRadius, null, Palette.Look(ElementKind.ListRow, "Float", StateSlot.DragUnderWay).Border);
			}
			else if (dashed)
			{
				ListRowElement.PaintDashes(context, b, Palette.Look(ElementKind.ListRow, "Ghost", StateSlot.DragUnderWay).Border.Value);
			}
		}

		/// <summary>The ghost's 1 px dashed lines along its top and bottom edges.</summary>
		internal void PaintDashes(PaintContext context, Ink ink)
		{
			ListRowElement.PaintDashes(context, this.Bounds, ink);
		}

		/// <summary>A ghost's 1 px dashed lines along the top and bottom edges of a row's bounds (a list's row, a table's runtime row).</summary>
		internal static void PaintDashes(PaintContext context, RectangleF b, Ink ink)
		{
			for (float x = b.Left; x < b.Right; x += 2f * Dash)
			{
				float width = System.Math.Min(Dash, b.Right - x);
				context.FillRect(new RectangleF(x, b.Top, width, 1f), ink);
				context.FillRect(new RectangleF(x, b.Bottom - 1f, width, 1f), ink);
			}
		}
	}
}
