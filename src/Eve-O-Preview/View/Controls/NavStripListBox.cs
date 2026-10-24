using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View.Controls
{
	/// <summary>
	/// The page list of the settings window (owner drawn): an icon strip that slides out over the page. While it is wider than
	/// its strip it draws a 1 px edge on its right side, so it reads as lying on top of the page. Redraws when its size changes,
	/// so a slide leaves no stale rows.
	/// </summary>
	public sealed class NavStripListBox : ListBox
	{
		private const int WM_PAINT = 0x000F;
		private const int WM_PRINT = 0x0317;

		public NavStripListBox()
		{
			this.ResizeRedraw = true;
		}

		/// <summary>The colour of the edge; set with <see cref="EdgeVisible"/> by the window.</summary>
		public Color EdgeColor { get; set; } = Color.Gray;

		/// <summary>True while the list lies over the page (expanded or sliding).</summary>
		public bool EdgeVisible { get; set; }

		private int _hoverIndex = -1;

		/// <summary>The item under the pointer (-1: none); only the rows that change are redrawn.</summary>
		public int HoverIndex
		{
			get => this._hoverIndex;
			set
			{
				if (this._hoverIndex == value)
				{
					return;
				}

				int previous = this._hoverIndex;
				this._hoverIndex = value;
				this.InvalidateItem(previous);
				this.InvalidateItem(value);
			}
		}

		private void InvalidateItem(int index)
		{
			if (index >= 0 && index < this.Items.Count && this.IsHandleCreated)
			{
				this.Invalidate(this.GetItemRectangle(index));
			}
		}

		protected override void WndProc(ref Message m)
		{
			base.WndProc(ref m);
			if (!this.EdgeVisible || !this.IsHandleCreated)
			{
				return;
			}

			// A paint of the window itself, or a print of it into a device context (WM_PRINT: wParam is the context)
			if (m.Msg == WM_PAINT)
			{
				using (Graphics g = this.CreateGraphics())
				{
					this.DrawEdge(g);
				}
			}
			else if (m.Msg == WM_PRINT && m.WParam != IntPtr.Zero)
			{
				using (Graphics g = Graphics.FromHdc(m.WParam))
				{
					this.DrawEdge(g);
				}
			}
		}

		private void DrawEdge(Graphics g)
		{
			using (Pen pen = new Pen(this.EdgeColor))
			{
				g.DrawLine(pen, this.ClientSize.Width - 1, 0, this.ClientSize.Width - 1, this.ClientSize.Height);
			}
		}
	}
}
