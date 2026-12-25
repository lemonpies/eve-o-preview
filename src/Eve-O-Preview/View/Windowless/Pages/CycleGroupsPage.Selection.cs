using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.View.Windowless.Pages
{
	// Several rows of Add to group or of Members selected at once (Shift+click, Ctrl+click) and dragged together
	internal sealed partial class CycleGroupsPage
	{
		// The group the two lists' selections were made in: its place, its name and how many groups there were
		private (int Index, string Name, int Groups) _selectionOf = (-1, null, 0);

		/// <summary>Clients were dragged from Add to group onto Members or onto a group in the list: the group's index and their titles, in the list's order.</summary>
		internal Action<int, IReadOnlyList<string>> MembersAdded { get; set; }

		/// <summary>Several members were dragged to another place together: every member of the selected group, in the new order.</summary>
		internal Action<IReadOnlyList<string>> MembersReordered { get; set; }

		private void BindSelection()
		{
			this._sourcesList.AllowMultiSelect = true;
			this.Members.AllowMultiSelect = true;
			this.Members.RowsMoved += (sender, moved) => this.Raise(() => this.MembersReordered?.Invoke(this.Members.Keys));
			// A row dragged from Add to group joins the selected group as + adds it (B57, L45; 00 draws the table as the target, no place in it:
			// .tbox.drop-active), or the group it is dropped on, with every client selected with it
			this.Members.TakesFrom = this._sourcesList;
			this.Members.RowTaken += (sender, taken) => this.AddDragged(taken.Row, this.SelectedIndex);
			this._groupsList.RowsTakeFrom = this._sourcesList;
			this._groupsList.RowTaken += (sender, taken) => this.AddDragged(taken.Row, taken.Index);
		}

		private void AddDragged(ListRowElement dragged, int group)
		{
			IReadOnlyList<ListRowElement> rows = this._sourcesList.RowsDraggedWith(dragged);
			List<string> titles = this._sourceKeys.Where((key, i) => rows.Contains(this._sourcesList.Rows[i])).ToList();
			if (group >= 0 && titles.Count > 0)
			{
				this.Raise(() => this.MembersAdded?.Invoke(group, titles));
			}
		}

		// Whether the selected group is the one the two lists' selections were made in, wherever it moved and whatever it is called now;
		// another group (or none) takes them away
		private bool KeepsSelections(CycleGroupEntry selected)
		{
			(int index, string name, int groups) = this._selectionOf;
			this._selectionOf = (this.SelectedIndex, selected?.Name, this.Entries.Count);
			return string.Equals(selected?.Name, name, StringComparison.Ordinal)
				|| (selected != null && index == this.SelectedIndex && groups == this.Entries.Count && !this.Entries.Any(e => e.Name == name));
		}
	}
}
