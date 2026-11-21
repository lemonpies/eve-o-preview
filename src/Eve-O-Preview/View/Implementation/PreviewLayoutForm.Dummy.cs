using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The window's control: the drawn preview (PreviewPartsView, the same drawing the Overlay page hosts in its card) with the 3 x 3 grid of
	// cells over it and the chosen part's cell. A click on a part of the picture picks that part, a click anywhere else puts the chosen part
	// in that cell
	internal sealed class PreviewDummy : PreviewPartsView
	{
		private LayoutPart _selected;

		// A part was picked by a click on it
		public event Action<LayoutPart> PartPicked;
		// The chosen part was put in a cell by a click
		public event Action<ZoomAnchor> CellPicked;

		public LayoutPart Selected
		{
			get => this._selected;
			set
			{
				this._selected = value;
				this.Invalidate();
			}
		}

		// The cell of a point of the control: the grid is 3 x 3 over the whole picture
		public static ZoomAnchor CellAt(Point point, Size size)
		{
			int column = Math.Max(0, Math.Min(2, (point.X * 3) / Math.Max(size.Width, 1)));
			int row = Math.Max(0, Math.Min(2, (point.Y * 3) / Math.Max(size.Height, 1)));
			return (ZoomAnchor)((row * 3) + column);
		}

		// The cell as a rectangle of the control
		public static Rectangle CellRectangle(ZoomAnchor cell, Size size)
		{
			int row = (int)cell / 3;
			int column = (int)cell % 3;
			int left = (size.Width * column) / 3;
			int top = (size.Height * row) / 3;
			return new Rectangle(left, top, ((size.Width * (column + 1)) / 3) - left, ((size.Height * (row + 1)) / 3) - top);
		}

		// A click: on a part it picks the part, anywhere else (or while the zoom anchor, which is no part of the picture, is chosen) it
		// puts the chosen part in the cell
		public void ClickAt(Point point)
		{
			LayoutPart? part = (this._selected == LayoutPart.Zoom) ? null : this.PartAt(point);
			if (part.HasValue)
			{
				this.PartPicked?.Invoke(part.Value);
			}
			else
			{
				this.CellPicked?.Invoke(PreviewDummy.CellAt(point, this.ClientSize));
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left)
			{
				this.ClickAt(e.Location);
			}
		}

		// The picture (the view's own painting), then the chosen part's cell, the grid and the frame round the chosen part
		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			Size size = this.ClientSize;
			using (Brush tint = new SolidBrush(Color.FromArgb(48, SystemColors.Highlight)))
			{
				e.Graphics.FillRectangle(tint, PreviewDummy.CellRectangle(this.Places[this._selected], size));
			}

			using (Pen grid = new Pen(Color.FromArgb(110, Color.White)))
			{
				for (int i = 1; i < 3; i++)
				{
					e.Graphics.DrawLine(grid, (size.Width * i) / 3, 0, (size.Width * i) / 3, size.Height);
					e.Graphics.DrawLine(grid, 0, (size.Height * i) / 3, size.Width, (size.Height * i) / 3);
				}
			}

			Rectangle? chosen = this.HitOf(this._selected);
			if (chosen.HasValue)
			{
				using (Pen frame = new Pen(SystemColors.Highlight, 2))
				{
					e.Graphics.DrawRectangle(frame, Rectangle.Inflate(chosen.Value, 2, 2));
				}
			}
		}
	}
}
