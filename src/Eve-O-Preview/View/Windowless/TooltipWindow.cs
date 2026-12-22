using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using InteropConstants = EveOPreview.Services.InteropConstants;
using MonitorClamping = EveOPreview.Services.MonitorClamping;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The cut name's tooltip in a window of its own (point 3), so it can stand past its canvas's window: as wide as the name up to 00's
	/// 320 px, wrapped below that (00 .tt-tip, drawn at 4357, light 4368), and moved left, or above its row, where it would leave the work
	/// area (Place). Its own canvas draws the tip (TipElement) as the drawing does; it never takes the activation from its owner (the keys
	/// stay there), and it shows only while its canvas's window is shown, never in a test
	/// </summary>
	public sealed class TooltipWindow : Form
	{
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
			// Its owner window's scale, whether its window gave it or its monitor's DPI did: the tip is sized before its window exists (a canvas with
			// no window answers the system DPI, not the monitor's) and drawn beside its owner window's row at that size (OnDpiChanged)
			this._canvas.UseScale(from.EngineScale);

			this.Controls.Add(this._canvas);
			this.Tip = this._canvas.Root.Add(new TipElement(text));
			this.SizeTo(size);
		}

		/// <summary>The tip's canvas (the test seam and the accessibility tree read it).</summary>
		public Canvas TipCanvas => this._canvas;

		public TipElement Tip { get; }

		protected override bool ShowWithoutActivation => true;

		// The tip keeps its owner window's scale and its size on a monitor of another DPI (a row that straddles two monitors): Windows' suggested
		// size would draw it larger or smaller than window's text it names, as a preview's overlay keeps its size (ThumbnailOverlay)
		protected override void OnDpiChanged(DpiChangedEventArgs e)
		{
			e.Cancel = true;
			base.OnDpiChanged(e);
		}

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
				parameters.ExStyle |= (int)(InteropConstants.WS_EX_TOOLWINDOW | InteropConstants.WS_EX_NOACTIVATE);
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
		/// moved left only as far as it must to end at the work area's right, and kept from its left; above its row, the gap between, where
		/// below would leave the work area's bottom; never wider than the work area
		/// </summary>
		internal static Rectangle Place(Rectangle wanted, Rectangle row, Rectangle workArea, int gap)
		{
			int width = Math.Min(wanted.Width, workArea.Width);
			int left = MonitorClamping.Within(wanted.Left, width, workArea.Left, workArea.Right);
			int top = wanted.Bottom > workArea.Bottom ? row.Top - gap - wanted.Height : wanted.Top;
			return new Rectangle(left, Math.Max(workArea.Top, top), width, wanted.Height);
		}

		/// <summary>The tip itself: its box and the name's lines, in 00's tooltip look.</summary>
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
				// The name wrapped as the tip's size was measured (Canvas.TooltipSize), each line one 1.2 line box
				float line = (float)Math.Round(EngineFonts.SizePx(FontRole.Body) * Canvas.TooltipLineHeight);
				System.Collections.Generic.IReadOnlyList<string> lines = Canvas.TooltipLines(this.Text, tip.Width, context.Scale, context.Language);
				for (int i = 0; i < lines.Count; i++)
				{
					context.Text(lines[i], FontRole.Body, look.Text.Value, new RectangleF(text.Left, text.Top + (i * line), text.Width, line), false, Canvas.TooltipLineHeight);
				}
			}
		}
	}
}
