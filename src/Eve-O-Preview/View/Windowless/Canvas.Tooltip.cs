using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The cut name's tooltip (README section 6, the one tooltip allowed; 00-shared-states-and-pickers.html section 8, CSS 936-948, drawn at
	/// 4357, light 4368): a user-data name the layout cut with "…" shows its full text, on hover or keyboard focus, only while it is cut. The
	/// tip is one line in the body font (line height 1.2), 4 px above and below and 7 px at the sides inside a 1 px border, radius 2, as wide
	/// as the name (no cap: the name is never cut, point 3); it stands 18 px right of its row's left and 4 px below the row (left 18, top 30
	/// under the 26 px row), in a window of its own (TooltipWindow) that stays inside the screen's work area
	/// </summary>
	public partial class Canvas
	{
		public const float TooltipLeft = 18f;
		public const float TooltipGap = 4f;
		public const float TooltipPadX = 7f;
		public const float TooltipPadY = 4f;
		public const float TooltipRadius = 2f;
		public const float TooltipLineHeight = 1.2f;

		private TooltipWindow _tooltip;

		/// <summary>The cut name the tooltip shows: the one under the pointer, else the one inside the keyboard focus's mark (while it shows).</summary>
		internal LabelElement TooltipLabel => this._tooltipLabel ?? this.FocusedCutLabel();

		/// <summary>The tooltip's window while a cut name shows one (the test seam: its canvas draws the tip), else null.</summary>
		public TooltipWindow Tooltip => this._tooltip;

		/// <summary>The tooltip's place in logical px in the canvas, where the drawing puts it (empty: no tooltip).</summary>
		public RectangleF TooltipBounds
		{
			get
			{
				LabelElement label = this.TooltipLabel;
				if (label == null)
				{
					return RectangleF.Empty;
				}

				Element row = Canvas.RowOf(label);
				float scale = this.EngineScale;
				float text = MockupText.Width(label.Text, EngineFonts.Get(FontRole.Body, scale, this._language)) / scale;
				float width = (float)Math.Ceiling(text + (2f * TooltipPadX) + 2f);
				float height = (float)Math.Round(EngineFonts.SizePx(FontRole.Body) * TooltipLineHeight) + (2f * TooltipPadY) + 2f;
				return new RectangleF(row.Bounds.Left + TooltipLeft, row.Bounds.Bottom + TooltipGap, width, height);
			}
		}

		// The name's row is its list row (the drawing's .tt-row), else the name itself
		private static Element RowOf(LabelElement label)
		{
			for (Element walk = label.Parent; walk != null; walk = walk.Parent)
			{
				if (walk is ListRowElement)
				{
					return walk;
				}
			}

			return label;
		}

		// A cut user-data name inside the focused element's mark, while the mark shows (the keyboard is in use)
		private LabelElement FocusedCutLabel()
		{
			if (!this.FocusVisible || this._focused?.FocusTarget is not (RectangleF Bounds, float _) target)
			{
				return null;
			}

			return this._focused.Descendants().OfType<LabelElement>().FirstOrDefault(l => l.IsShown && l.UserData && l.IsCut && target.Bounds.Contains(l.Bounds));
		}

		// Each paint brings the tooltip's window in step with the name the tooltip shows now (a hover, a focus, a cut that changed it
		// invalidates the canvas): gone with no name, made anew for another name, palette, language or size, and shown at its place once the
		// canvas's window is shown (after this paint: a window isn't shown from inside WM_PAINT)
		private void SyncTooltip()
		{
			LabelElement label = this.TooltipLabel;
			RectangleF bounds = this.TooltipBounds;
			TooltipWindow tip = this._tooltip;
			if (tip != null && (label == null || tip.Tip.Text != label.Text || tip.TipCanvas.Palette != this.Palette || tip.TipCanvas.Language != this.Language || tip.Tip.Bounds.Height != bounds.Height))
			{
				this._tooltip = null;
				tip.Dispose();
				tip = null;
			}

			if (label == null)
			{
				return;
			}

			if (tip == null)
			{
				tip = new TooltipWindow(this, label.Text, bounds.Size);
				this._tooltip = tip;
			}

			Form owner = this.FindForm();
			if (tip.Visible || !this.IsHandleCreated || owner == null || !owner.Visible)
			{
				return;
			}

			Rectangle row = this.RectangleToScreen(this.ToDevice(Canvas.RowOf(label).Bounds));
			Rectangle wanted = this.RectangleToScreen(this.ToDevice(bounds));
			Rectangle place = TooltipWindow.Place(wanted, row, Screen.FromControl(this).WorkingArea, PaintContext.ToDevice(TooltipGap, this.EngineScale));
			this.BeginInvoke((Action)(() =>
			{
				if (ReferenceEquals(tip, this._tooltip) && !tip.IsDisposed && !tip.Visible)
				{
					tip.ShowAt(place, owner);
				}
			}));
		}
	}
}
