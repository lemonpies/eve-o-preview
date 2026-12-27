using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The columns of the status rows: every row stands in the columns the view shown draws its own rows in, whichever drawing its row comes.
	/// The page and the wizard's step draw ten of the 19 statuses; the others come from the 1280 x 800 stand-in, whose table has the page's
	/// columns but not the wizard's. And the rank cell goes by the row's place, not by its status: the drawings centre the grip and the number
	/// as one, so a number of two digits stands further left than one of one digit
	/// </summary>
	internal sealed partial class PreviewsMarkersPage
	{
		// A status's drawn row for a place in the order: the view's own as drawn where it draws the status at a rank of as many digits, else
		// a copy with the rank cell of such a row of the view, a row of the stand-in moved into the view's columns first
		private ElementData RowAt(string nameRow, string rank)
		{
			ElementData own = PreviewsMarkersPage.DrawnRow(this.View, nameRow);
			if (PreviewsMarkersPage.DigitsOf(own) == rank.Length)
			{
				return own;
			}

			ElementData drawn = own ?? PreviewsMarkersPage.DrawnRow(PreviewsMarkersPage.Data.View(PreviewsMarkersPage.AllRowsView), nameRow);
			ElementData ranked = PreviewsMarkersPage.RowsOf(this.View).First(r => PreviewsMarkersPage.DigitsOf(r) == rank.Length);
			ElementData row = ViewStates.Copy(drawn);
			if (own == null)
			{
				PreviewsMarkersPage.MoveInto(row, ranked);
			}

			PreviewsMarkersPage.TakeRankCell(row, ranked);
			row.Link(drawn.Parent);
			return row;
		}

		// The status rows a view draws
		private static IEnumerable<ElementData> RowsOf(ViewData view)
		{
			ElementData list = view.Elements.FirstOrDefault(e => e.Key == PreviewsMarkersPage.ListKey);
			return list == null ? Enumerable.Empty<ElementData>() : list.Descendants().Where(d => d.Kind == nameof(ElementKind.ListRow));
		}

		// How many digits the rank of a drawn row has: 0 for no row, and for that of Excluded from cycle group, which the stand-in ranks "—"
		private static int DigitsOf(ElementData row)
		{
			return PreviewsMarkersPage.CellOf(row, "c-rk")?.Children.FirstOrDefault(part => part.Text != null)?.Text.Source.Length ?? 0;
		}

		// A row's cell by its class (c-rk, c-nm, c-sy, c-sc, c-bl, c-cl), or null
		private static ElementData CellOf(ElementData row, string cell)
		{
			return row?.Children.FirstOrDefault(part => part.Classes == cell);
		}

		// Moves the parts of another view's row to where a row of the view shown has them, at that row's size: each part to the left of the
		// same kind of part in the same cell, a colour tile as wide as that one too, and a part that cell doesn't draw (the Cycle group
		// indicator's "—" for a box or a tile) to the middle of what it draws. A cell that draws a look of its own (the Bleed group's tint and its line) is
		// that view's cell, at its place, size and colours
		private static void MoveInto(ElementData row, ElementData own)
		{
			// The parts are centred in their row's height, so half of what the rows' heights differ by goes above them
			float down = own.Box.Y - row.Box.Y + ((own.Box.Height - row.Box.Height) / 2f);
			foreach (ElementData cell in row.Children)
			{
				ElementData ownCell = PreviewsMarkersPage.CellOf(own, cell.Classes);
				RectangleF ownDrawn = (ownCell.Children.FirstOrDefault() ?? ownCell).Box;
				foreach (ElementData part in cell.Children)
				{
					ElementData same = ownCell.Children.FirstOrDefault(p => p.Kind == part.Kind && (p.Text == null) == (part.Text == null));
					float left = same?.Box.X ?? (ownDrawn.X + ((ownDrawn.Width - part.Box.Width) / 2f));
					PreviewsMarkersPage.Move(part, left - part.Box.X, down);
					if (same != null && part.Kind == nameof(ElementKind.ColorTile))
					{
						part.BoxValues = new[] { part.Box.X, part.Box.Y, same.Box.Width, part.Box.Height };
					}
				}

				if (ownCell.Tokens.Count > 0)
				{
					cell.BoxValues = new[] { ownCell.Box.X, ownCell.Box.Y, ownCell.Box.Width, ownCell.Box.Height };
					cell.Tokens = ownCell.Tokens;
					continue;
				}

				cell.BoxValues = new[] { ownCell.Box.X, cell.Box.Y + down, ownCell.Box.Width, cell.Box.Height };
			}

			row.BoxValues = new[] { own.Box.X, own.Box.Y, own.Box.Width, own.Box.Height };
		}

		// Gives a row the rank cell of another row of the same columns: its grip and its rank text, at this row's height
		private static void TakeRankCell(ElementData row, ElementData from)
		{
			ElementData cell = PreviewsMarkersPage.CellOf(row, "c-rk");
			cell.Children.Clear();
			foreach (ElementData part in PreviewsMarkersPage.CellOf(from, "c-rk").Children)
			{
				ElementData copy = ViewStates.Copy(part);
				PreviewsMarkersPage.Move(copy, 0f, row.Box.Y - from.Box.Y);
				cell.Children.Add(copy);
			}
		}

		// Moves a part with everything in it
		private static void Move(ElementData part, float across, float down)
		{
			foreach (ElementData node in part.Descendants())
			{
				RectangleF box = node.Box;
				node.BoxValues = new[] { box.X + across, box.Y + down, box.Width, box.Height };
			}
		}
	}
}
