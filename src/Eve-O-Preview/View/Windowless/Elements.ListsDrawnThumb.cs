using System.Drawing;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A list's thumb where the drawing places it by CSS (00's font lists draw theirs at top 28 px, 44 px long and at top 16 px, 52 px long
	/// over lists shown from their first row; the coordinator's 10:02:44Z answer: a specimen draws it there, a list the user scrolls places
	/// it by its scroll)
	/// </summary>
	public partial class ListBoxElement
	{
		// The thumb's drawn top in its gutter and its drawn length, while the list hasn't scrolled
		private (float Top, float Length)? _drawnThumb;

		private float _scroll;

		// How far the rows are scrolled; the first scroll ends the drawn thumb (a scroll back to the top too: the thumb then stands where the
		// scroll is)
		private float Scroll
		{
			get => this._scroll;
			set
			{
				if (value != this._scroll)
				{
					this._drawnThumb = null;
				}

				this._scroll = value;
			}
		}

		/// <summary>
		/// Draws the thumb at its drawn top in the gutter (logical px) and length until the list scrolls. Fed with the mock-up's sample data
		/// only: a live list never calls it (drift C11, README 8 point 8)
		/// </summary>
		public void DrawThumbAt(float top, float length)
		{
			this._drawnThumb = (top, length);
		}

		// The drawn thumb in a gutter; null: the thumb stands where the scroll is
		private RectangleF? DrawnThumbIn(RectangleF gutter)
		{
			return this._drawnThumb is { } drawn ? new RectangleF(gutter.Left + 1f + ThumbLeft, gutter.Top + drawn.Top, ThumbWidth, drawn.Length) : (RectangleF?)null;
		}
	}
}
