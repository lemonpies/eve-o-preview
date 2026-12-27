using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.View.Windowless
{
	// The rows given again as they are (a client's push that changed no row): the table as laid out stands, and nothing is composed
	public sealed partial class TableRows
	{
		// The canvas's language the rows held now were last composed in, or null: not composed since they were set
		private string _composedIn;

		// Whether the rows laid out now are these ones, with nothing selected that the call would let go of
		private bool ShowsAlready(List<TableRow> next, bool keepSelection)
		{
			bool selectionStays = keepSelection || (this._selected == null && this._together.Count == 0 && this._anchor == null);
			return selectionStays && this._composedIn != null && this._composedIn == this._states.Canvas.Language
				&& next.Count == this._rows.Count && next.Zip(this._rows, TableRows.IsSameRow).All(same => same);
		}

		// Whether a row given now draws as the one held. The very same object is never taken for unchanged: its settable values may have changed
		private static bool IsSameRow(TableRow given, TableRow held)
		{
			return !ReferenceEquals(given, held)
				&& given.Key == held.Key
				&& given.IsBand == held.IsBand
				&& given.Forgotten == held.Forgotten
				&& given.Offline == held.Offline
				&& given.Names == held.Names
				&& given.NameText == held.NameText
				&& given.Cells.SequenceEqual(held.Cells, StringComparer.Ordinal)
				&& (given.RunCells ?? Array.Empty<int>()).SequenceEqual(held.RunCells ?? Array.Empty<int>())
				&& given.AllStatuses.SequenceEqual(held.AllStatuses, StringComparer.Ordinal);
		}
	}
}
