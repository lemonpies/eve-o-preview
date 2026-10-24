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
			this.Padding = new Padding(8, 8, 8, 8);
			this.Margin = new Padding(4);
		}

		private Font GetTitleFont(out bool dispose)
		{
			Font baseFont = this.Font ?? Control.DefaultFont;
			if (baseFont.SizeInPoints <= 9.25f && (baseFont.FontFamily == null || string.Equals(baseFont.FontFamily.Name, FontFamily.GenericSansSerif.Name, StringComparison.OrdinalIgnoreCase)))
			{
				dispose = false;
				return MainForm.SectionTitleFont;
			}

			dispose = true;
			return new Font(baseFont.FontFamily, Math.Max(baseFont.SizeInPoints, 9.25f), FontStyle.Bold);
		}

		/// <summary>The width the title needs on one line, in the title's own font (a card narrower than this cuts its title).</summary>
		public int TitleTextWidth
		{
			get
			{
				Font titleFont = this.GetTitleFont(out bool dispose);
				try
				{
					return TextRenderer.MeasureText(this.Text, titleFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
				}
				finally
				{
					if (dispose)
					{
						titleFont.Dispose();
					}
				}
			}
		}

		public Rectangle TitleRectangle
		{
			get
			{
				if (string.IsNullOrEmpty(this.Text))
				{
					return Rectangle.Empty;
				}

				int pad = Math.Max(4, this.LogicalToDeviceUnits(Ui.CardInnerPadding));
				int padTop = Math.Max(2, this.LogicalToDeviceUnits(Ui.CardHeaderPadTop));
				Font titleFont = this.GetTitleFont(out bool dispose);
				try
				{
					Size titleSize = TextRenderer.MeasureText(this.Text, titleFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
					return new Rectangle(pad, padTop, Math.Max(1, this.ClientSize.Width - pad * 2), titleSize.Height);
				}
				finally
				{
					if (dispose)
					{
						titleFont.Dispose();
					}
				}
			}
		}

		public override Rectangle DisplayRectangle
		{
			get
			{
				int pad = Math.Max(4, this.LogicalToDeviceUnits(Ui.CardInnerPadding));
				int padTop = Math.Max(2, this.LogicalToDeviceUnits(Ui.CardHeaderPadTop));
				int headerHeight = 0;
				if (!string.IsNullOrEmpty(this.Text))
				{
					Font titleFont = this.GetTitleFont(out bool dispose);
					try
					{
						headerHeight = TextRenderer.MeasureText(this.Text, titleFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Height;
					}
					finally
					{
						if (dispose)
						{
							titleFont.Dispose();
						}
					}
				}

				int top = padTop + headerHeight + this.LogicalToDeviceUnits(Ui.RowGap);
				return new Rectangle(pad, top, Math.Max(1, this.ClientSize.Width - pad * 2), Math.Max(1, this.ClientSize.Height - top - pad));
			}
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
				Rectangle titleRect = this.TitleRectangle;
				Font titleFont = this.GetTitleFont(out bool dispose);
				try
				{
					Color headingColor = Ui.CurrentPalette.HeadingText;
					TextRenderer.DrawText(
						g,
						this.Text,
						titleFont,
						titleRect,
						headingColor,
						TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
				}
				finally
				{
					if (dispose)
					{
						titleFont.Dispose();
					}
				}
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
