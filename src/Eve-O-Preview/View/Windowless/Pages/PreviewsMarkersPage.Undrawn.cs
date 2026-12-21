using System.Drawing;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The statuses no drawing of the Status markers tab draws a row: the ECM jam, the fleet warp and the fleet regroup. Each is shown in a
	/// copy of the drawn row of a status of its colour whose boxes start as its own do (Warp scrambled's for the ECM jam, Autopilot complete's
	/// for the two fleet moves), with its own symbol in place of that row's and its own name set over that row's, as the rank is: the rows keep
	/// the drawn look, and no element the drawings don't draw is added
	/// </summary>
	internal sealed partial class PreviewsMarkersPage
	{
		// Each such status by its name row, with the name row of the drawn row it is shown in and its symbol: an icon of the registry by its
		// name, or a picture by its name
		private static readonly (string NameRow, string DrawnRow, string Icon, string Picture)[] Undrawn =
		{
			("31c2c85cef", "f040e709aa", null, nameof(PictureName.CcpEcm)),
			("553e29a5fd", "dd139a3416", nameof(IconName.MarkerFleetWarp), null),
			("94e315662b", "dd139a3416", nameof(IconName.MarkerFleetRegroup), null),
		};

		// The row of a status no drawing draws, in a view: a copy of the drawn row it is shown in, with the status's own symbol; null for any
		// other status, or where the view draws that drawn row neither. The copy keeps the drawn row's name text, which every language's
		// record holds (NameUndrawn sets the status's own over it)
		private static ElementData UndrawnRow(ViewData view, string nameRow)
		{
			(string NameRow, string DrawnRow, string Icon, string Picture) undrawn = PreviewsMarkersPage.Undrawn.FirstOrDefault(u => u.NameRow == nameRow);
			ElementData drawn = undrawn.NameRow == null ? null : PreviewsMarkersPage.DrawnRow(view, undrawn.DrawnRow);
			if (drawn == null)
			{
				return null;
			}

			ElementData row = ViewStates.Copy(drawn);
			row.Link(drawn.Parent);
			foreach (ElementData part in row.Descendants().Where(d => d.Kind == nameof(ElementKind.Icon) && (d.Icon != null || d.Picture != null)))
			{
				// The symbol in the marker slot: the status's own, in the slot's colour as drawn
				part.Icon = undrawn.Icon;
				part.Picture = undrawn.Picture;
			}

			return row;
		}

		// The Cycle group indicator's drawn row has no grip and ranks it "—" (the stand-in draws it pinned, never moved). It is a status like the
		// others now, dragged and ranked by a number as they are: a copy of the drawn row whose rank cell is a copy of the cell of a drawn
		// status's row (its grip and its rank text, put at this row's height); every other element of the row stays as drawn (its Bleed and
		// Bleed color cells are the drawn "—")
		private static ElementData NumberedRank(ElementData drawn)
		{
			ElementData donorRow = PreviewsMarkersPage.DrawnRow(PreviewsMarkersPage.Data.View(PreviewsMarkersPage.AllRowsView), PreviewsMarkersPage.StatusRows[10]);
			ElementData donor = PreviewsMarkersPage.RankCellOf(donorRow);
			ElementData row = ViewStates.Copy(drawn);
			row.Link(drawn.Parent);
			ElementData cell = PreviewsMarkersPage.RankCellOf(row);
			if (donor == null || cell == null)
			{
				return drawn;
			}

			float down = row.Box.Y - donorRow.Box.Y;
			cell.Children.Clear();
			foreach (ElementData part in donor.Children)
			{
				ElementData copy = ViewStates.Copy(part);
				foreach (ElementData node in copy.Descendants())
				{
					RectangleF box = node.Box;
					node.BoxValues = new[] { box.X, box.Y + down, box.Width, box.Height };
				}

				cell.Children.Add(copy);
			}

			row.Link(drawn.Parent);
			return row;
		}

		// The rank cell (.c-rk) of a row, or null
		private static ElementData RankCellOf(ElementData row)
		{
			return row?.Descendants().FirstOrDefault(d => d.Classes == "c-rk");
		}

		// The name of a status no drawing draws on its row (the status's own row of the locale), over the drawn row's name text the copy
		// kept; nothing for any other status
		private static void NameUndrawn(TemplateRowElement row, RowTemplate template, string nameRow, string name)
		{
			string drawnRow = PreviewsMarkersPage.Undrawn.FirstOrDefault(u => u.NameRow == nameRow).DrawnRow;
			RowTemplatePart part = drawnRow == null ? null : template.Parts.FirstOrDefault(p => p.Data.Text != null && p.Data.Text.Key == drawnRow);
			if (part != null)
			{
				row.SetText(part.Name, name);
			}
		}
	}
}
