using System.Collections.Generic;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	public sealed partial class TableRows
	{
		// The selected row's template draws the status of the row the record selects (Online); a selected row of another status (an offline
		// character) keeps that row's look with the badge another row of the table draws for its own status, never the selected row's
		private Template WithOwnBadge(Template drawn, IReadOnlyList<string> wanted, ViewData shown)
		{
			string missing = drawn.Kind == RowKind.Selected ? wanted.FirstOrDefault(w => !drawn.Draws.Contains(w)) : null;
			if (missing == null)
			{
				return drawn;
			}

			string signature = TableRows.Signature(this.ColumnsIn(shown));
			ElementData badge = this.StatusTemplates().Where(t => t.Signature == signature && t.Kind != RowKind.Selected)
				.SelectMany(t => t.Row.Descendants()).FirstOrDefault(d => d.Text?.Key == missing && PageFromData.HasClass(d, "sbadge"));
			return badge == null ? drawn : new Template { Kind = drawn.Kind, Signature = drawn.Signature, View = drawn.View, Row = drawn.Row, Draws = drawn.Draws, Badge = badge };
		}

		// A row copy's status badge (and its dot) replaced by a copy of another row's, in the same place of its cell
		private static void SwapBadge(ElementData copy, string name, ElementData donor)
		{
			ElementData old = copy.Descendants().FirstOrDefault(d => PageFromData.HasClass(d, "sbadge"));
			ElementData cell = old == null ? null : copy.Descendants().First(d => d.Children.Contains(old));
			if (cell == null)
			{
				return;
			}

			ElementData fresh = ViewStates.Copy(donor);
			float dx = old.Box.X - donor.Box.X;
			float dy = old.Box.Y - donor.Box.Y;
			foreach (ElementData node in fresh.Descendants())
			{
				node.Name = name + "/" + node.Name;
				node.Id = null;
				node.DrawnBy = node.DrawnBy == null ? null : name + "/" + node.DrawnBy;
				TableRows.Move(node, dx, dy);
			}

			cell.Children[cell.Children.IndexOf(old)] = fresh;
		}
	}
}
