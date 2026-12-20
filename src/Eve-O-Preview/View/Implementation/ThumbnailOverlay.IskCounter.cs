using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The game log's ISK counter on the overlay (game-log design 4): a text at the bottom left, moved when a label is there. It is text
	// and no marker, so it has no end of its own: the game log hands it again while the total stands, and an empty text takes it off
	public partial class ThumbnailOverlay
	{
		private string _iskText = string.Empty;
		private int _iskSizePercent;

		public string IskText => this._iskText;

		// The text and the size percentage of the icon row, which the text follows (GameLogIconSizePercent). The call paints again only
		// when either changed
		public void SetIskText(string text, int sizePercent)
		{
			string shown = text ?? string.Empty;
			if ((shown == this._iskText) && ((shown.Length == 0) || (sizePercent == this._iskSizePercent)))
			{
				return;
			}

			this._iskText = shown;
			this._iskSizePercent = sizePercent;
			this.PaintVersion++;
		}

		// Where the text sits now, empty when none is painted. It keeps off the labels, and the icon row at one of the nine anchors keeps off
		// it; a row the player put off the anchors keeps off nothing, so the text keeps off that row
		public Rectangle GetIskTextBox()
		{
			PaintedParts parts = this.GetPaintedParts();
			if (!parts.HasFlag(PaintedParts.IskCounter))
			{
				return Rectangle.Empty;
			}

			List<Rectangle> keepOff = this.LabelRectangles(parts);
			if (this.MarkerRowIsFree && parts.HasFlag(PaintedParts.Markers))
			{
				Rectangle row = OverlayLayout.IconRowBounds(this.GetMarkerRow());
				if (!row.IsEmpty)
				{
					keepOff.Add(row);
				}
			}

			Size size = MarkerIcon.MeasureText(this._iskText, OverlayLayout.IconSize(this.ClientSize.Height, this._iskSizePercent));
			return OverlayLayout.IskText(size, this.ClientSize.Width, this.ClientSize.Height, this._showBorderWidth, keepOff);
		}

		private void ShowIskCounter(PaintEventArgs e)
		{
			// A repaint's area the box doesn't meet leaves the text out: it is drawn inside its box (ThumbnailOverlay.OverlayAreaPictureBox_Paint)
			Rectangle box = this.GetIskTextBox();
			if ((box.Width > 0) && Rectangle.Inflate(box, 1, 1).IntersectsWith(e.ClipRectangle))
			{
				MarkerIcon.DrawText(e.Graphics, this._iskText, box, Ui.CurrentPalette);
			}
		}
	}
}
