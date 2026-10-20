using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EveOPreview.View.Controls
{
	/// <summary>
	/// Soft Fluent card control (V6 style) replacing framed GroupBox.
	/// Renders with rounded corners, a 1 px border, and styled title text.
	/// </summary>
	public class CardControl : GroupBox
	{
		public CardControl()
		{
			this.SetStyle(
				ControlStyles.UserPaint |
				ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer |
				ControlStyles.ResizeRedraw |
				ControlStyles.SupportsTransparentBackColor,
				true);

			this.DoubleBuffered = true;
			this.Padding = new Padding(8, 4, 8, 8);
			this.Margin = new Padding(4);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			Rectangle r = this.ClientRectangle;
			if (r.Width <= 2 || r.Height <= 2)
			{
				return;
			}

			Color pageBack = this.Parent?.BackColor ?? Ui.CurrentPalette.PageBack;
			using (SolidBrush outside = new SolidBrush(pageBack))
			{
				g.FillRectangle(outside, r);
			}

			Rectangle card = new Rectangle(0, 0, r.Width - 1, r.Height - 1);
			int radius = Math.Max(2, this.LogicalToDeviceUnits(4));

			SmoothingMode previous = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;

			using (GraphicsPath path = CreateRoundedRectanglePath(card, radius))
			{
				Color cardBack = (this.BackColor != Color.Transparent && this.BackColor != Color.Empty && this.BackColor != SystemColors.Control)
					? this.BackColor
					: Ui.CurrentPalette.CardBack;

				using (SolidBrush back = new SolidBrush(cardBack))
				{
					g.FillPath(back, path);
				}

				Color borderColor = Ui.CurrentPalette.CardBorder;
				using (Pen edge = new Pen(borderColor, 1f))
				{
					g.DrawPath(edge, path);
				}
			}
			g.SmoothingMode = previous;

			if (!string.IsNullOrEmpty(this.Text))
			{
				int pad = Math.Max(4, this.LogicalToDeviceUnits(Ui.CardInnerPadding));
				int padTop = Math.Max(2, this.LogicalToDeviceUnits(Ui.CardHeaderPadTop));
				Font baseFont = this.Font ?? Control.DefaultFont;
				using Font titleFont = new Font(baseFont.FontFamily, Math.Max(baseFont.SizeInPoints, 9.25f), FontStyle.Bold);
				Size titleSize = TextRenderer.MeasureText(g, this.Text, titleFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
				Rectangle titleRect = new Rectangle(pad, padTop - this.LogicalToDeviceUnits(1), Math.Max(1, r.Width - pad * 2), titleSize.Height);

				Color headingColor = Ui.CurrentPalette.HeadingText;
				TextRenderer.DrawText(
					g,
					this.Text,
					titleFont,
					titleRect,
					headingColor,
					TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
			}
		}

		public static GraphicsPath CreateRoundedRectanglePath(Rectangle r, int radius)
		{
			GraphicsPath path = new GraphicsPath();
			int d = radius * 2;
			if (d > r.Width) d = r.Width;
			if (d > r.Height) d = r.Height;

			path.AddArc(r.X, r.Y, d, d, 180, 90);
			path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
			path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
			path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
			path.CloseFigure();
			return path;
		}
	}
}
