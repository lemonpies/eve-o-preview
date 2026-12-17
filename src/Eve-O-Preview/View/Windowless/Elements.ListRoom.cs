using System;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A box a page put into a list (RoomBox: the shared sheet's empty lines on page 04): the list lays it in the room its run-time rows
	/// leave, in the middle of that room (the whole list when it has no row), after every layout pass and every time it lays its rows. Where
	/// the rows leave less room than the box's line needs, the box stands below the list, which clips it: it is not shown. The box keeps its
	/// laid-out size and what it holds is moved with it (Element.MoveTo)
	/// </summary>
	public partial class ListBoxElement
	{
		private Element _roomBox;
		private Canvas _roomCanvas;

		/// <summary>The box the list lays in the room its rows leave, or null for none.</summary>
		public Element RoomBox
		{
			get => this._roomBox;
			set
			{
				this._roomBox = value;
				this.PlaceRoomBox();
			}
		}

		// The room below the rows: from the last row's bottom (scrolled as the rows are) to the inner bottom
		private RectangleF RoomBelowRows()
		{
			float top = this.InnerTop - this.Scroll + this.ContentHeight;
			float bottom = this.InnerTop + this.InnerHeight;
			return new RectangleF(this.Bounds.Left + this.Edge, top, this.RowsWidth(this.ShowsGutter), Math.Max(0f, bottom - top));
		}

		// The box in the middle of the room below the rows, or below the list where its line doesn't fit there
		private void PlaceRoomBox()
		{
			Element box = this._roomBox;
			if (box == null)
			{
				// no box: the list no longer listens to the canvas's layout passes
				if (this._roomCanvas != null)
				{
					this._roomCanvas.LayoutDone -= this.OnLayoutDone;
					this._roomCanvas = null;
				}

				return;
			}

			if (this.Canvas != null && !ReferenceEquals(this._roomCanvas, this.Canvas))
			{
				// a layout pass puts the box back where its flow lays it: it is laid in the room again once every element took its bounds
				if (this._roomCanvas != null)
				{
					this._roomCanvas.LayoutDone -= this.OnLayoutDone;
				}

				this._roomCanvas = this.Canvas;
				this._roomCanvas.LayoutDone += this.OnLayoutDone;
			}

			RectangleF room = this.RoomBelowRows();
			RectangleF laid = box.Bounds;
			LabelElement line = box.Descendants().OfType<LabelElement>().FirstOrDefault(l => l.Visible);
			float needs = line != null ? line.Bounds.Height : laid.Height;
			float top = room.Height >= needs && needs > 0f ? room.Top + ((room.Height - laid.Height) / 2f) : this.Bounds.Bottom + 1f;
			if (Math.Abs(top - laid.Top) > 0.001f)
			{
				box.MoveTo(new RectangleF(laid.Left, top, laid.Width, laid.Height));
				this.Invalidate();
			}
		}

		private void OnLayoutDone(object sender, EventArgs e)
		{
			this.PlaceRoomBox();
		}
	}
}
