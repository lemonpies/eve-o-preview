using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	// The table's selected rows: the one current row (SelectedKey) and, where the page allows it, several at once (04's Members), each drawn as
	// the records draw a selected row; and the rows a drag takes along
	public sealed partial class TableRows
	{
		// The keys selected at once, the current one among them; empty while at most one row is selected (_selected says which)
		private readonly HashSet<string> _together = new HashSet<string>(StringComparer.Ordinal);

		// The key a Shift+click counts from; null: the current row
		private string _anchor;

		/// <summary>
		/// Whether Shift+click selects a range of rows, Ctrl+click adds or takes out one, and a drag of a selected row moves every selected
		/// one, turned on by the page. Off: a click selects one row, whatever key is held
		/// </summary>
		public bool AllowMultiSelect { get; set; }

		/// <summary>Several rows were dragged to another place together: their keys, in order; the rows are in their new order.</summary>
		public event EventHandler<IReadOnlyList<string>> RowsMoved;

		/// <summary>
		/// The selected row's key, or null; a key the table doesn't hold selects nothing. It is drawn as the records draw a selected row and
		/// scrolled into view. With several rows selected: the current one of them; set, it is selected alone
		/// </summary>
		public string SelectedKey
		{
			get => this._selected;
			set
			{
				string key = value != null && this._rows.Any(r => r.Key == value && !r.IsBand) ? value : null;
				this._anchor = null;
				if (key == this._selected && this._together.Count == 0)
				{
					return;
				}

				if (key != null && !this.Selectable)
				{
					throw new InvalidOperationException(this._frame + ": the table's records draw no selected row");
				}

				this.TakeSelection(key, Array.Empty<string>(), key != null);
			}
		}

		/// <summary>The selected rows' keys, in the rows' order.</summary>
		public IReadOnlyList<string> SelectedKeys => this._rows.Where(r => this.IsSelected(r.Key)).Select(r => r.Key).ToList();

		private bool IsSelected(string key) => key == this._selected || this._together.Contains(key);

		// The current row and the rows selected with it, laid out in their looks
		private void TakeSelection(string current, IReadOnlyCollection<string> selected, bool reveal)
		{
			bool hadFocus = this._states.Canvas.FocusedElement is TableRowElement focused && ReferenceEquals(focused.Table, this);
			this._selected = current;
			this._together.Clear();
			if (selected.Count > 1)
			{
				this._together.UnionWith(selected);
			}

			this._reveal = reveal;
			this._states.LayOut();
			// A row of the table that had the focus hands it on to the row selected now (KeyboardSelect: the selected row is the Tab stop)
			TableRowElement row = current == null ? null : this.RowOf(current);
			if (hadFocus && row != null)
			{
				this._states.Canvas.FocusElement(row);
			}

			this.SelectionChanged?.Invoke(this, EventArgs.Empty);
		}

		// The rows were set again (SetRows): a selected row that is gone, or every one where the page keeps none, is selected no more; the first
		// of the others selected with the current row takes its place. True where the current row changed
		private bool DropGoneSelection(bool keep)
		{
			HashSet<string> held = new HashSet<string>(keep ? this._rows.Where(r => !r.IsBand).Select(r => r.Key) : Array.Empty<string>(), StringComparer.Ordinal);
			this._together.IntersectWith(held);
			string current = this._selected == null || held.Contains(this._selected) ? this._selected
				: this._rows.FirstOrDefault(r => this._together.Contains(r.Key))?.Key;
			if (this._together.Count < 2)
			{
				this._together.Clear();
			}

			if (this._anchor != null && !held.Contains(this._anchor))
			{
				this._anchor = null;
			}

			bool changed = current != this._selected;
			this._selected = current;
			return changed;
		}

		/// <summary>A row was clicked with these keys held at the press: it becomes the selected one, or where the table allows it one of several.</summary>
		internal void RowClicked(string key, Keys modifiers)
		{
			if (!this.Selectable)
			{
				// A row of a table whose rows have a tick cell: the click toggles its tick
				this.RowOf(key)?.Tick?.Activate();
				return;
			}

			int clicked = this._rows.FindIndex(r => r.Key == key);
			if (!this.AllowMultiSelect || clicked < 0)
			{
				this.SelectedKey = key;
				return;
			}

			List<int> before = Enumerable.Range(0, this._rows.Count).Where(i => this.IsSelected(this._rows[i].Key)).ToList();
			(int current, IReadOnlyList<int> selected, int anchor) = RowsTogether.AfterClick(clicked, modifiers, this._rows.FindIndex(r => r.Key == this._selected),
				this._rows.FindIndex(r => r.Key == this._anchor), before, i => !this._rows[i].IsBand);
			string next = current < 0 ? null : this._rows[current].Key;
			this._anchor = anchor < 0 ? null : this._rows[anchor].Key;
			if (next != this._selected || !selected.SequenceEqual(before))
			{
				// The row clicked comes into view; one that takes over as the current row because the clicked one left stays where it is
				this.TakeSelection(next, selected.Select(i => this._rows[i].Key).ToList(), current == clicked);
			}
		}

		/// <summary>The keys of the rows a drag of a row moves, in the rows' order: every selected one when it is one of several, else the row alone.</summary>
		internal IReadOnlyList<string> KeysDraggedWith(string key)
		{
			return this._together.Contains(key) ? this.SelectedKeys : new[] { key };
		}

		// The rows as a drop of a row, with those dragged along, leaves them (RowsTogether.Moved)
		private List<TableRow> OrderAfter(IReadOnlyList<string> dragged, int from, int to)
		{
			return RowsTogether.Moved(this._rows, r => dragged.Contains(r.Key), from, to);
		}

		private void MoveTogether(IReadOnlyList<string> dragged, int from, int to)
		{
			List<TableRow> order = this.OrderAfter(dragged, from, to);
			if (order.SequenceEqual(this._rows))
			{
				return;
			}

			this._rows.Clear();
			this._rows.AddRange(order);
			this._states.LayOut();
			this.RowsMoved?.Invoke(this, dragged);
		}
	}
}
