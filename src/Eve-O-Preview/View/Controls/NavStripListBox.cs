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
