using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	public static partial class PageFromData
	{
		/// <summary>
		/// A collapsed table's cells made after it was built (a header cell another state of its window draws, ViewStates; a runtime row's,
		/// TableRows): the cells gone leave its borders, the cells made give it theirs, taken off them as TakeCollapsedBorders takes a recorded
		/// cell's; the table's own border stays last, as it loses to a cell's at equal width. A table built without its cells (a table another
		/// state draws, built with its rows left out) collapses its cells from here on, its own border taken off it as well
		/// </summary>
		internal static void CollapseRuntimeCells(BoxElement table, ICollection<Element> gone, IEnumerable<Element> made)
		{
			List<(Element Element, (float Width, Token Ink)?[] Sides)> borders = table.CollapsedBorders;
			if (borders == null)
			{
				borders = new List<(Element Element, (float Width, Token Ink)?[] Sides)>();
				if (PageFromData.TakeSides(table) is var own && own != null)
				{
					borders.Add((table, own));
				}
			}

			List<(Element Element, (float Width, Token Ink)?[] Sides)> kept = borders.Where(b => !ReferenceEquals(b.Element, table) && !gone.Contains(b.Element)).ToList();
			foreach (Element cell in made)
			{
				if (PageFromData.TakeSides(cell) is var sides && sides != null)
				{
					kept.Add((cell, sides));
				}
			}

			kept.AddRange(borders.Where(b => ReferenceEquals(b.Element, table)));
			table.CollapsedBorders = kept;
		}

		/// <summary>
		/// A collapsed table's cells in the order of the state shown (ViewStates: rank, the place of a cell's node in the view laid out, null for
		/// a cell the view doesn't lay out), as TakeCollapsedBorders takes them in the order of the view it builds: of two cells' sides of one
		/// width on one edge, the one further up and left wins. The table's own border stays last
		/// </summary>
		internal static void OrderCollapsed(BoxElement table, Func<Element, int?> rank)
		{
			table.CollapsedBorders = table.CollapsedBorders
				.Select((border, index) => (Border: border, Index: index))
				.OrderBy(b => ReferenceEquals(b.Border.Element, table) ? 2 : rank(b.Border.Element).HasValue ? 0 : 1)
				.ThenBy(b => rank(b.Border.Element) ?? b.Index)
				.Select(b => b.Border)
				.ToList();
		}

		/// <summary>A bar's thumb as the state shown draws it (ViewStates): the thumb its gutter's record holds (.vsb .thumb), where it holds one.</summary>
		internal static void TakeDrawnThumb(ScrollBarElement bar, ElementData gutter)
		{
			ElementData thumb = gutter.Descendants().FirstOrDefault(d => PageFromData.HasClass(d, "thumb"));
			if (thumb != null)
			{
				bar.TakeThumb(PageFromData.ThumbOf(gutter, thumb));
			}
		}
	}
}
