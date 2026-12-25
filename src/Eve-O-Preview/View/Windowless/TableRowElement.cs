using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A table's runtime row (TableRows): it holds its cells; a click on it selects it where its table draws a selected row. In a table that
	/// draws no selected row, a row with a tick cell takes the pointer: a click on it toggles its tick, and while the pointer is on it or
	/// presses it (its tick included) its cells take 00's row hover and pressed fills (00:569-570, table.grid tr.hov td and tr.prs td, the
	/// alternate row's alike); a table without tick cells is as before
	/// </summary>
	public sealed class TableRowElement : Element, IDraggableRow
	{
		private readonly TableRows _table;

		internal TableRowElement(string name, TableRows table, string key)
			: base(name)
		{
			this._table = table;
			this.Key = key;
		}

		public override ElementKind Kind => ElementKind.Box;

		/// <summary>The table the row is in.</summary>
		internal TableRows Table => this._table;

		/// <summary>Whether the canvas is painting it lifted, at the pointer (its table reorders by drag: .1).</summary>
		internal bool Lifted => ReferenceEquals(this.Canvas?.FloatingRow, this);

		/// <summary>Whether it is dragged and painted in its place: its dashed ghost (00's tr.ghost td).</summary>
		internal bool LeftBehind => (this.State & ElementStates.Dragging) != 0 && !this.Lifted;

		// A dragged table row: itself lifted; its ghost always dashed; its drop line where its table puts it; its own table its frame
		Element IDraggableRow.LiftedElement => this;

		bool IDraggableRow.Lifted => this.Lifted;

		bool IDraggableRow.DashedGhost => this.LeftBehind;

		IReadOnlyList<Element> IDraggableRow.DraggedRows => this._table.KeysDraggedWith(this.Key).Select(this._table.RowOf).ToList();

		RectangleF IDraggableRow.DropLine(Element target, PointF point) => this._table.DropLine(this, target, point);

		bool IDraggableRow.InOwn(Element target) => this._table.IsFrame(target);

		/// <summary>The row's key (TableRow.Key).</summary>
		public string Key { get; }

		/// <summary>The row's place among its table's rows (TableRows.Keys), counted from 0.</summary>
		internal int Index { get; set; }

		public override bool TakesPointer => this._table.Selectable || this.Tick != null || this.Draggable;

		/// <summary>The table's one Tab stop where it takes the keyboard (TableRows.KeyboardSelect): its selected row, else its first row.</summary>
		public override bool Focusable => this._table.IsKeyboardRow(this.Key);

		/// <summary>Up, Down, Home and End select the row that way, which takes the focus (TableRows.KeyboardSelect).</summary>
		public override bool Arrow(System.Windows.Forms.Keys key)
		{
			return this._table.ArrowFrom(key);
		}

		/// <summary>The row is drawn from the table's alternate row (its hover and pressed looks are the alternate row's).</summary>
		internal bool Alternate { get; set; }

		/// <summary>The row's tick box, where its table draws no selected row and the row has a tick cell; else null.</summary>
		internal CheckBoxElement Tick => this._table.Selectable ? null : TableRowElement.FirstTick(this);

		public override void Click(PointF point)
		{
			this._table.RowClicked(this.Key, this.Canvas?.PressModifiers ?? Keys.None);
		}

		/// <summary>
		/// The fill a cell of a row that takes the pointer for its tick paints in place of its own while the pointer is on the row or presses it
		/// (00:569-570), or null: its own. Only a cell, the row's own child with a fill of its own, takes it
		/// </summary>
		internal static Ink? CellFill(Element cell)
		{
			// A dragged row (.1): lifted, its cells see-through over the row's own lifted box; left behind, the ghost's fill
			if (cell.Parent is TableRowElement dragged && dragged.Lifted)
			{
				return Palette.SeeThrough;
			}

			if (cell.Parent is TableRowElement ghost && ghost.LeftBehind)
			{
				return Palette.Look(ElementKind.ListRow, "Ghost", StateSlot.DragUnderWay).Fill;
			}

			if (!(cell.Parent is TableRowElement row) || row.Tick == null || !(row.Canvas is Canvas canvas))
			{
				return null;
			}

			StateSlot? slot = TableRowElement.Holds(row, canvas.PressedElement) ? StateSlot.Pressed
				: TableRowElement.Holds(row, canvas.HoveredElement) ? StateSlot.Hover
				: (StateSlot?)null;
			return slot == null ? null : Palette.Look(ElementKind.ListRow, row.Alternate ? "Alternate" : "Plain", slot.Value)?.Fill;
		}

		// The row itself or an element in it
		private static bool Holds(TableRowElement row, Element element)
		{
			for (Element walk = element; walk != null; walk = walk.Parent)
			{
				if (ReferenceEquals(walk, row))
				{
					return true;
				}
			}

			return false;
		}

		private static CheckBoxElement FirstTick(Element element)
		{
			foreach (Element child in element.Children)
			{
				if (child is CheckBoxElement tick)
				{
					return tick;
				}

				if (TableRowElement.FirstTick(child) is CheckBoxElement under)
				{
					return under;
				}
			}

			return null;
		}

		/// <summary>The row an element is in, where it takes the pointer for its tick (the canvas repaints it whole as the pointer comes and goes); else null.</summary>
		internal static TableRowElement TickRowOf(Element element)
		{
			for (Element walk = element; walk != null; walk = walk.Parent)
			{
				if (walk is TableRowElement row)
				{
					return row.Tick != null ? row : null;
				}
			}

			return null;
		}

		// Dragged (.1; 00's tr.ghost td and .dnd-float-tr, as a list's row: ListRowElement.PaintDragUnder and PaintDragOver): lifted, the lifted look's shadow and
		// fill under its cells; left behind, the ghost's fill under them. Else nothing: its cells paint the row
		public override void Paint(PaintContext context)
		{
			ListRowElement.PaintDragUnder(context, this.Bounds, this.Lifted, this.LeftBehind, false);
		}

		// Over its cells: the lifted row's 1 px accent border, or the ghost's dashed lines (the list row's routine)
		internal override void PaintAfterChildren(PaintContext context)
		{
			ListRowElement.PaintDragOver(context, this.Bounds, this.Lifted, this.LeftBehind);
		}
	}
}
