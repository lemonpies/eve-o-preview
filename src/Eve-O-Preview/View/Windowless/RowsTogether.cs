using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The rules of a list or a table whose rows can be selected several at once (ListBoxElement.AllowMultiSelect, TableRows.AllowMultiSelect),
	/// by the rows' indices, so both follow the same ones: what a click selects, and where a drag puts the rows it moves together
	/// </summary>
	internal static class RowsTogether
	{
		/// <summary>
		/// What a click on a row selects. Plain: that row alone. With Shift: every row from the anchor to it, up or down. With Ctrl: the row
		/// joins the selected ones or leaves them. The anchor is the row of the last click without Shift. A row that can't be selected with
		/// others (a heading) is left out of them; a plain click selects it alone
		/// </summary>
		/// <param name="clicked">The row clicked.</param>
		/// <param name="modifiers">The keys held at the press.</param>
		/// <param name="current">The current row (the one the arrows start from), or -1.</param>
		/// <param name="anchor">The row a Shift+click counts from, or -1: the current one.</param>
		/// <param name="selected">The rows selected now.</param>
		/// <param name="joins">Whether a row can be selected with others.</param>
		internal static (int Current, IReadOnlyList<int> Selected, int Anchor) AfterClick(int clicked, Keys modifiers, int current, int anchor, IReadOnlyList<int> selected, Func<int, bool> joins)
		{
			if ((modifiers & Keys.Shift) != 0)
			{
				int from = anchor >= 0 ? anchor : current >= 0 ? current : clicked;
				List<int> range = Enumerable.Range(Math.Min(from, clicked), Math.Abs(clicked - from) + 1).Where(joins).ToList();
				return range.Count == 0 ? (current, selected, anchor) : (RowsTogether.Nearest(range, clicked), range, from);
			}

			if ((modifiers & Keys.Control) != 0)
			{
				if (!joins(clicked))
				{
					return (current, selected, anchor);
				}

				List<int> others = selected.Where(row => row != clicked && joins(row)).ToList();
				if (!selected.Contains(clicked))
				{
					return (clicked, others.Append(clicked).OrderBy(row => row).ToList(), clicked);
				}

				return (others.Contains(current) ? current : RowsTogether.Nearest(others, clicked), others, clicked);
			}

			return (clicked, new[] { clicked }, clicked);
		}

		// The row nearest to a place, or -1 with none
		private static int Nearest(IReadOnlyList<int> rows, int place)
		{
			return rows.Count == 0 ? -1 : rows.OrderBy(row => Math.Abs(row - place)).First();
		}

		/// <summary>
		/// The rows once those dragged together were dropped, taken by the row at from, on the row at to: one block in their own order, after
		/// that row when the drag went down and before it when it went up, as one dragged row lands. Dropped on the row it was taken by:
		/// unchanged
		/// </summary>
		internal static List<T> Moved<T>(IReadOnlyList<T> rows, Func<T, bool> dragged, int from, int to)
		{
			if (from == to)
			{
				return rows.ToList();
			}

			int border = to > from ? to + 1 : to;
			return rows.Take(border).Where(row => !dragged(row))
				.Concat(rows.Where(dragged))
				.Concat(rows.Skip(border).Where(row => !dragged(row))).ToList();
		}
	}
}
