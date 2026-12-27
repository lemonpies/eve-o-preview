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

		// The text and its own size percentage, which follows the icon row's (OverlayLayout.IskTextSizePercent). The call paints again only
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
