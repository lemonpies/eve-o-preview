using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.View.Windowless.Pages
{
	// Add to group's rows, made again where the player is
	internal sealed partial class CycleGroupsPage
	{
		// The group Add to group last showed and its members then: a row that joined them since was added, and hands on
		private string _sourcesGroup;
		private HashSet<string> _sourcesMembers = new HashSet<string>(StringComparer.Ordinal);

		// Add to group (B51-B59): the EVE characters, then the other applications, each A to Z, members and others mixed; the search keeps
		// the rows whose name holds its text, Hide already in group the others; each section's header counts the rows it shows. The list's
		// scroll stays (fromTop: a new search starts at the top)
		private void ShowSources(bool fromTop = false)
		{
			if (this.Entries == null)
			{
				return;
			}

			CycleGroupEntry selected = this.Selected;
			HashSet<string> members = new HashSet<string>(selected?.Members ?? Array.Empty<string>(), StringComparer.Ordinal);
			string query = (this._searchTextField.TextValue ?? string.Empty).Trim();
			bool hide = this._hideMembersCheckBox.Checked;
			List<(string Key, TemplateRowElement Row)> rows = new List<(string Key, TemplateRowElement Row)>();
			List<string> addable = new List<string>();
			foreach (bool applications in new[] { false, true })
			{
				List<CycleGroupClient> shown = this._clients.Values.Where(c => c.Application == applications)
					.Where(c => query.Length == 0 || c.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
					.Where(c => !hide || !members.Contains(c.Title))
					.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
				string section = applications ? CycleGroupsPage.ApplicationsRow : CycleGroupsPage.CharactersRow;
				rows.Add(("section:" + section, this.MakeSectionRow(section, shown.Count)));
				for (int i = 0; i < shown.Count; i++)
				{
					rows.Add((shown[i].Title, this.MakeSourceRow(shown[i], i, members.Contains(shown[i].Title), selected != null)));
					if (selected != null && !members.Contains(shown[i].Title))
					{
						addable.Add(shown[i].Title);
					}
				}
			}

			List<string> before = this._sourceKeys;
			string selectedKey = this.SelectedSource;
			Element focused = this.Canvas.FocusedElement;
			int focusedAt = focused == null ? -1 : this._sourcesList.Rows.ToList().FindIndex(r => r.Descendants().Contains(focused));
			string focusedKey = focusedAt >= 0 && focusedAt < before.Count ? before[focusedAt] : null;
			bool sameGroup = selected != null && selected.Name == this._sourcesGroup;
			bool Added(string key) => sameGroup && key != null && members.Contains(key) && !this._sourcesMembers.Contains(key);
			// the next row after it, else the nearest before it, that can still be added
			string Next(string key)
			{
				int at = before.IndexOf(key);
				return before.Skip(at + 1).Concat(before.Take(Math.Max(0, at)).Reverse()).FirstOrDefault(addable.Contains);
			}

			string select = Added(selectedKey) ? Next(selectedKey) ?? selectedKey : selectedKey;
			string focusNext = Added(focusedKey) ? Next(focusedKey) : null;
			bool handOnFocus = Added(focusedKey);
			this._sourcesGroup = selected?.Name;
			this._sourcesMembers = members;
			this._sourceKeys = rows.Select(r => r.Key).ToList();
			this.Quietly(() =>
			{
				// the record's scroll gutter while a group is selected and a row besides the two section headers is shown (the members excerpts 3,
				// 4 and 6); none with no group, as the shared sheet's excerpt-1 draws its rows the list's whole width, nor with no character or
				// application row (item 85, E2); a list that scrolls shows its bar either way
				this._sourcesList.DrawnGutter = selected != null && rows.Count > 2;
				this._sourcesList.Refill(rows.Select(r => (ListRowElement)r.Row).ToList(), select == null ? -1 : this._sourceKeys.IndexOf(select), fromTop);
			});

			if (handOnFocus)
			{
				this.Canvas.FocusElement(focusNext == null ? this._sourcesList : this.SourceRow(focusNext)?.Part("btn.ico-add") ?? (Element)this._sourcesList);
			}
		}
	}
}
