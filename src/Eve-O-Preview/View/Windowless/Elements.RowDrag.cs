using System.Drawing;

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
	/// A list row dragged (00 section 5; point 4): its place left behind takes its ghost look (Ghost) while the row follows the pointer
	/// lifted, the point it was taken by staying under the pointer (Canvas.PaintFloat). The lifted row is the row itself in 00's lifted look
	/// (02's .st-row.dragged: the row's fill, a 1 px accent border, radius 4, its name in the lifted text and a 2 px shadow) or, where the
	/// page draws a lifted row of its own, that element (Float: 04's .dnd-float-tr, 07's .src-row.s07.dnd-float, built from the page's
	/// data). A row dropped on a valid place moves there; anywhere else it goes back and nothing changes (Canvas.PointerUp)
	/// </summary>
	public partial class ListRowElement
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

		/// <summary>
		/// The text colour a label in a dragged row takes: in its dashed ghost every text the ghost's (.st-row.ghost .c-nm, .c-rk, .grip); lifted,
		/// its name the lifted text (.st-row.dragged .c-nm) and the other texts their own; null: its own
		/// </summary>
		internal static Ink? DragTextOf(Element label, Token own)
		{
			for (Element walk = label.Parent; walk != null; walk = walk.Parent)
			{
				// A table's runtime row dragged (.1): its texts as a dashed ghost's and a lifted row's (00's tr.ghost td, .dnd-float-tr)
				if (walk is TableRowElement tableRow)
				{
					if (tableRow.Lifted)
					{
						return own == Token.RowName || own == Token.Text ? Palette.Look(ElementKind.ListRow, "Float", StateSlot.DragUnderWay).Text : null;
					}

					return tableRow.LeftBehind ? Palette.Look(ElementKind.ListRow, "Ghost", StateSlot.DragUnderWay).Text : null;
				}

				if (walk is ListRowElement row)
				{
					if (row.Lifted)
					{
						return own == Token.RowName || own == Token.Text ? Palette.Look(ElementKind.ListRow, "Float", StateSlot.DragUnderWay).Text : null;
					}

					return row.LeftBehind && row.Ghost == RowGhost.Dashed ? Palette.Look(ElementKind.ListRow, "Ghost", StateSlot.DragUnderWay).Text : null;
				}
			}

			return null;
		}

		// The row's own paint while it is dragged (false: its usual paint). A faded ghost is the usual paint, which the canvas draws at 48 %
		// with its dashes over it (Canvas.PaintFaded)
		private bool PaintDragLook(PaintContext context)
		{
			RectangleF b = this.Bounds;
			if (this.Lifted)
			{
				StateLook lifted = Palette.Look(ElementKind.ListRow, "Float", StateSlot.DragUnderWay);
				if (lifted.Shadow is (float x, float y, Ink shadow))
				{
					context.Box(new RectangleF(b.X + x, b.Y + y, b.Width, b.Height), LiftedRadius, shadow, null);
				}

				context.Box(b, LiftedRadius, lifted.Fill, lifted.Border);
				return true;
			}

			if (!this.LeftBehind || this.Ghost != RowGhost.Dashed)
			{
				return false;
			}

			StateLook ghost = Palette.Look(ElementKind.ListRow, "Ghost", StateSlot.DragUnderWay);
			context.FillRect(b, ghost.Fill.Value);
			this.PaintDashes(context, ghost.Border.Value);
			return true;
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
