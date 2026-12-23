using System.Drawing;

namespace EveOPreview.View.Windowless
{
	public partial class IconElement
	{
		private Bitmap _picture;

		/// <summary>
		/// A picture drawn in place of the glyph, or null for the glyph: a program's own icon in the Add application dialog's Window cell,
		/// scaled into the icon's box as PictureElement draws its picture (PictureElement.PaintFitted). Never disposed here: the page that
		/// sets it owns it, as rows are made again on a search, a selection or a re-read while the picture stays
		/// </summary>
		public Bitmap Picture
		{
			get => this._picture;
			set
			{
				if (!ReferenceEquals(this._picture, value))
				{
					this._picture = value;
					this.Invalidate();
				}
			}
		}
	}
}
