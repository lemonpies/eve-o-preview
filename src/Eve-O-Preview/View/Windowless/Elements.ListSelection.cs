using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A list box whose rows can be selected several at once (AllowMultiSelect: 04's Add to group): a click with Shift or Ctrl held, and the
	/// rows a drag takes along. SelectedIndex stays the one current row, which the arrows and the focus's mark go by
	/// </summary>
	public partial class ListBoxElement
	{
		// The rows selected at once, the current one among them; empty while at most one row is selected (SelectedIndex says which)
		private readonly HashSet<ListRowElement> _together = new HashSet<ListRowElement>();

		// The name of the row a Shift+click counts from (it stays through a refill); null: the current row
		private string _anchor;

		/// <summary>
		/// Whether Shift+click selects a range of rows and Ctrl+click adds or takes out one, turned on by the page. Off: a click selects one
		/// row, whatever key is held. A list that also reorders by drag moves the one row dragged
		/// </summary>
		public bool AllowMultiSelect { get; set; }

		/// <summary>The list whose rows can be dropped on a row of this one, named by the page (04's Add to group onto a group), or null: none.</summary>
		public ListBoxElement RowsTakeFrom { get; set; }

		/// <summary>A row of the list RowsTakeFrom names was dropped on the row at an index.</summary>
		public event EventHandler<(ListRowElement Row, int Index)> RowTaken;

		/// <summary>The selected rows' indices, top to bottom.</summary>
		public IReadOnlyList<int> SelectedIndices => Enumerable.Range(0, this.Rows.Count).Where(i => this.IsSelected(this.Rows[i])).ToList();

		/// <summary>Whether a row is selected, alone or with others.</summary>
		internal bool IsSelected(ListRowElement row)
		{
			return (this._selected >= 0 && this._selected < this.Rows.Count && ReferenceEquals(this.Rows[this._selected], row)) || this._together.Contains(row);
		}

		/// <summary>The rows a drag of a row moves, top to bottom: every selected one that can be dragged when it is one of several, else the row alone.</summary>
		internal IReadOnlyList<ListRowElement> RowsDraggedWith(ListRowElement row)
		{
			return this._together.Contains(row) && !this.ReorderByDrag
				? this.Rows.Where(r => this._together.Contains(r) && r.Draggable).ToList()
				: new[] { row };
		}

		/// <summary>A row was clicked with these keys held at the press: it becomes the selected one, or where the list allows it one of several.</summary>
		internal void RowClicked(ListRowElement row, Keys modifiers)
		{
			List<ListRowElement> rows = this.Rows.ToList();
			int clicked = rows.IndexOf(row);
			if (!this.AllowMultiSelect || clicked < 0)
			{
				this.SelectedIndex = clicked;
				return;
			}

			IReadOnlyList<int> before = this.SelectedIndices;
			(int current, IReadOnlyList<int> selected, int anchor) = RowsTogether.AfterClick(clicked, modifiers, this._selected,
				rows.FindIndex(r => r.Name == this._anchor), before, i => !rows[i].Heading);
			this._anchor = anchor < 0 ? null : rows[anchor].Name;
			if (current == this._selected && selected.SequenceEqual(before))
			{
				return;
			}

			this._selected = current;
			this.SetTogether(selected);
			// The row clicked comes into view whole; one that takes over as the current row because the clicked one left stays where it is
			this.ScrollIntoView(current == clicked ? clicked : -1);
			this.Invalidate();
			this.SelectionChanged?.Invoke(this, EventArgs.Empty);
		}

		private void SetTogether(IReadOnlyCollection<int> rows)
		{
			this._together.Clear();
			if (rows.Count > 1)
			{
				this._together.UnionWith(rows.Select(i => this.Rows[i]));
			}
		}

		// The rows selected at once and the anchor, on the rows made again (Refill): the anchor stays where its row is still selected
		private void KeepTogether(IReadOnlyCollection<int> rows, string anchor)
		{
			if (this.AllowMultiSelect && rows != null && rows.Contains(this._selected))
			{
				this.SetTogether(rows);
				this._anchor = this.Rows.Any(r => r.Name == anchor && this.IsSelected(r)) ? anchor : null;
				this.Invalidate();
			}
		}

		/// <summary>Whether a dragged element is a row of the list RowsTakeFrom names.</summary>
		internal bool TakesRow(Element dragged)
		{
			return this.RowsTakeFrom != null && dragged is ListRowElement && ReferenceEquals(dragged.Parent, this.RowsTakeFrom);
		}

		internal void TakeRow(ListRowElement dragged, ListRowElement onto)
		{
			this.RowTaken?.Invoke(this, (dragged, this.Rows.ToList().IndexOf(onto)));
		}
	}

	// The row's side of it
	public partial class ListRowElement
	{
		/// <summary>A heading between the rows (04's Add to group sections): never one of several selected rows.</summary>
		public bool Heading { get; set; }

		// The keys held at the press the canvas acts on now
		private Keys PressModifiers => this.Canvas?.PressModifiers ?? Keys.None;

		/// <summary>Whether a drag of a row can be dropped on this one (ListBoxElement.RowsTakeFrom).</summary>
		public override bool AcceptsDrop(Element dragged, PointF point)
		{
			return this.List?.TakesRow(dragged) == true || base.AcceptsDrop(dragged, point);
		}

		public override void Drop(Element dragged, PointF point)
		{
			if (this.List?.TakesRow(dragged) == true)
			{
				this.List.TakeRow((ListRowElement)dragged, this);
				return;
			}

			base.Drop(dragged, point);
		}
	}
}
