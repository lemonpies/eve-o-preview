using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The cut name's tooltip in a window of its own (point 3), so it can stand past its canvas's window: as wide as the name with no cap (00
	/// .tt-tip, drawn at 4357, light 4368), up to the screen's work area, and moved left, or above its row, where it would leave the work
	/// area (Place). Its own canvas draws the tip (TipElement) as the drawing does; it never takes the activation from its owner (the keys
	/// stay there), and it shows only while its canvas's window is shown, never in a test
	/// </summary>
	public sealed class TooltipWindow : Form
	{
		private const int WS_EX_TOOLWINDOW = 0x00000080;
		private const int WS_EX_NOACTIVATE = 0x08000000;

		private readonly Canvas _canvas;

		internal TooltipWindow(Canvas from, string text, SizeF size)
		{
			this.FormBorderStyle = FormBorderStyle.None;
			this.ShowInTaskbar = false;
			this.StartPosition = FormStartPosition.Manual;
			this.AutoScaleMode = AutoScaleMode.None;
			this.Text = text;
			this._canvas = new Canvas
			{
				Dock = DockStyle.Fill,
				TabStop = false,
				Language = from.Language,
				Palette = from.Palette,
				Background = Token.WindowBack,
			};
			if (from.TestScale is float test)
			{
				this._canvas.SetTestScale(test);
			}

			this.Controls.Add(this._canvas);
			this.Tip = this._canvas.Root.Add(new TipElement(text));
			this.SizeTo(size);
		}

		/// <summary>The tip's canvas (the test seam and the accessibility tree read it).</summary>
		public Canvas TipCanvas => this._canvas;

		public TipElement Tip { get; }

		protected override bool ShowWithoutActivation => true;

		// The pointer goes through the tip to what is under it (the batch 1 review's N1: a tip over the next row took its click)
		protected override void WndProc(ref Message m)
		{
			const int WM_NCHITTEST = 0x0084;
			const int HTTRANSPARENT = -1;
			if (m.Msg == WM_NCHITTEST)
			{
				m.Result = (IntPtr)HTTRANSPARENT;
				return;
			}

			base.WndProc(ref m);
		}

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams parameters = base.CreateParams;
				parameters.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
				return parameters;
			}
		}

		/// <summary>Shows the tip at its place (screen px, from Place) over its owner, without taking the activation.</summary>
		internal void ShowAt(Rectangle place, Form owner)
		{
			float scale = this._canvas.EngineScale;
			this.Location = place.Location;
			this.SizeTo(new SizeF(place.Width / scale, this.Tip.Bounds.Height));
			this.Show(owner);
		}

		// The tip's size in logical px: the window, its canvas's tip and the rounded shape the window shows
		private void SizeTo(SizeF size)
		{
			float scale = this._canvas.EngineScale;
			this.Tip.Bounds = new RectangleF(PointF.Empty, size);
			this.ClientSize = new Size(PaintContext.ToDevice(size.Width, scale), PaintContext.ToDevice(size.Height, scale));
			using (GraphicsPath shape = PaintContext.RoundedPath(new Rectangle(Point.Empty, this.ClientSize), PaintContext.ToDevice(Canvas.TooltipRadius, scale)))
			{
				this.Region = new Region(shape);
			}
		}

		/// <summary>
		/// Where a tip of a size stands (screen px): where the drawing puts it (wanted: 18 px right of its row's left, the gap below the row),
		/// moved left to end at the work area's right and kept from its left; above its row, the gap between, where below would leave the
		/// work area's bottom; never wider than the work area (a name wider than the screen is cut there)
		/// </summary>
		internal static Rectangle Place(Rectangle wanted, Rectangle row, Rectangle workArea, int gap)
		{
			int width = Math.Min(wanted.Width, workArea.Width);
			int left = Math.Max(workArea.Left, Math.Min(wanted.Left, workArea.Right - width));
			int top = wanted.Bottom > workArea.Bottom ? row.Top - gap - wanted.Height : wanted.Top;
			return new Rectangle(left, Math.Max(workArea.Top, top), width, wanted.Height);
		}

		/// <summary>The tip itself: its box and the name on one line, in 00's tooltip look.</summary>
		public sealed class TipElement : Element
		{
			public TipElement(string text)
				: base("Tooltip")
			{
				this.Text = text;
			}

			public override ElementKind Kind => ElementKind.Label;

			// Its name is the text (Element.AccessibleNameText)
			public override AccessibleRole Role => AccessibleRole.ToolTip;

			public override void Paint(PaintContext context)
			{
				StateLook look = Palette.Look(ElementKind.Label, "Tooltip", StateSlot.Tooltip);
				RectangleF tip = this.Bounds;
				context.Box(tip, Canvas.TooltipRadius, look.Fill, look.Border);
				RectangleF text = new RectangleF(tip.Left + 1f + Canvas.TooltipPadX, tip.Top + 1f + Canvas.TooltipPadY, Math.Max(0f, tip.Width - 2f - (2f * Canvas.TooltipPadX)), tip.Height - 2f - (2f * Canvas.TooltipPadY));
				// Cut only where the screen is narrower than the name (Place)
				context.Text(this.Text, FontRole.Body, look.Text.Value, text, true, Canvas.TooltipLineHeight);
			}
		}
	}
}
