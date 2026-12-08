using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The cut name's tooltip (README section 6, the one tooltip allowed; 00-shared-states-and-pickers.html section 8, CSS 936-948, drawn at
	/// 4357, light 4368; the coordinator's rule fter v9, all-pages-cut-name-tooltip-and-colour-palette-states.html 52-57): a user-data name
	/// the layout cut with "…" shows its full text, on hover or keyboard focus, only while it is cut. The tip is in the body font (line height
	/// 1.2), 4 px above and below and 7 px at the sides inside a 1 px border, radius 2, as wide as the name up to 00's max-width of 320 px
	/// (its border and padding included); a longer name wraps onto more lines, between words and, where a word is wider than the line,
	/// anywhere in it (white-space normal, overflow-wrap anywhere). It stands 18 px right of its row's left and 4 px below the row (left 18,
	/// top 30 under the 26 px row), in a window of its own (TooltipWindow) above the canvas, and so above the focus ring it may cover; near
	/// the work area's right edge it moves left only as far as it must, near its bottom it stands 4 px above the row. It follows the pointer,
	/// the focus and the names (performance review W7), not the paint
	/// </summary>
	public partial class Canvas
	{
		public const float TooltipLeft = 18f;
		public const float TooltipGap = 4f;
		public const float TooltipPadX = 7f;
		public const float TooltipPadY = 4f;
		public const float TooltipRadius = 2f;
		public const float TooltipLineHeight = 1.2f;
		public const float TooltipMaxWidth = 320f;

		private TooltipWindow _tooltip;

		/// <summary>The cut name the tooltip shows: the one under the pointer, else the one inside the keyboard focus's mark (while it shows).</summary>
		internal LabelElement TooltipLabel => (this._hoverName != null && this._hoverName.IsShown && this._hoverName.IsCut ? this._hoverName : null) ?? this.FocusedCutLabel();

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

				// Where the drawing puts the name's own tip (LabelElement.TipOffset: 06's Source line), else 00's place under its row
				Element row = Canvas.RowOf(label);
				SizeF size = Canvas.TooltipSize(Canvas.TipTextOf(label), this.EngineScale, this._language, label.TipMaxWidth ?? TooltipMaxWidth);
				PointF offset = label.TipOffset ?? new PointF(TooltipLeft, TooltipGap);
				return new RectangleF(row.Bounds.Left + offset.X, row.Bounds.Bottom + offset.Y, size.Width, size.Height);
			}
		}

		/// <summary>
		/// A tip's size in logical px for a name: the name's width and the frame, up to a max-width (00's 320 px, or the name's own:
		/// LabelElement.TipMaxWidth); its lines as the name wraps in the room inside (Canvas.TooltipLines)
		/// </summary>
		internal static SizeF TooltipSize(string text, float scale, string language, float maxWidth = TooltipMaxWidth)
		{
			float name = MockupText.Width(text, EngineFonts.Get(FontRole.Body, scale, language)) / scale;
			float width = Math.Min(maxWidth, (float)Math.Ceiling(name + (2f * TooltipPadX) + 2f));
			int lines = Math.Max(1, Canvas.TooltipLines(text, width, scale, language).Count);
			float height = (lines * (float)Math.Round(EngineFonts.SizePx(FontRole.Body) * TooltipLineHeight)) + (2f * TooltipPadY) + 2f;
			return new SizeF(width, height);
		}

		/// <summary>The lines a name takes in a tip of a width (logical px): wrapped between words, and inside a word wider than the line.</summary>
		internal static System.Collections.Generic.IReadOnlyList<string> TooltipLines(string text, float width, float scale, string language)
		{
			float room = Math.Max(0f, width - 2f - (2f * TooltipPadX));
			return MockupText.Wrap(text, EngineFonts.Get(FontRole.Body, scale, language), (room * scale) + 0.01f, true);
		}

		// What the tip shows: a name inside a fixed text (a slot's user data) is the name alone, else the whole text
		private static string TipTextOf(LabelElement label) => label.NamePart ?? label.Text;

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

		// Brings the tooltip's window in step with the name the tooltip shows now, when the pointer, the focus, the keyboard's use, a name, the
		// palette or a layout changed: gone with no name, made anew for another name, palette, language or size, and shown at its place once
		// the canvas's window is shown (posted: a layout may run inside WM_PAINT, where no window is shown). While a layout is due it waits for
		// it (M1: the pass syncs at its end)
		private void SyncTooltip()
		{
			if (this._layoutDue && !this._layingOut)
			{
				return;
			}

			LabelElement label = this.TooltipLabel;
			RectangleF bounds = this.TooltipBounds;
			TooltipWindow tip = this._tooltip;
			if (tip != null && (label == null || tip.Tip.Text != Canvas.TipTextOf(label) || tip.TipCanvas.Palette != this.Palette || tip.TipCanvas.Language != this.Language || tip.Tip.Bounds.Size != bounds.Size))
			{
				this.DropTooltip();
				tip = null;
			}

			if (label == null)
			{
				return;
			}

			if (tip == null)
			{
				tip = new TooltipWindow(this, Canvas.TipTextOf(label), bounds.Size);
				this._tooltip = tip;
			}

			Form owner = this.FindForm();
			if (!this.IsHandleCreated || owner == null || !owner.Visible)
			{
				return;
			}

			Rectangle row = this.RectangleToScreen(this.ToDevice(Canvas.RowOf(label).Bounds));
			Rectangle wanted = this.RectangleToScreen(this.ToDevice(bounds));
			Rectangle place = TooltipWindow.Place(wanted, row, Screen.FromControl(this).WorkingArea, PaintContext.ToDevice(TooltipGap, this.EngineScale));
			// A tip on screen moves with its row (a scroll or a layout moved it: the review's note 6b)
			if (tip.Visible)
			{
				tip.Location = place.Location;
				return;
			}

			this.BeginInvoke((Action)(() =>
			{
				if (ReferenceEquals(tip, this._tooltip) && !tip.IsDisposed && !tip.Visible)
				{
					tip.ShowAt(place, owner);
				}
			}));
		}

		// The tip's window goes (no name wants one, it shows another, or the canvas hid)
		private void DropTooltip()
		{
			TooltipWindow tip = this._tooltip;
			this._tooltip = null;
			tip?.Dispose();
		}
	}
}
