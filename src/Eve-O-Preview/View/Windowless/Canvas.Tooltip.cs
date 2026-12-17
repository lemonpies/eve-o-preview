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

		/// <summary>
		/// The cut text the tooltip shows, a user-data name or a key box's key (KeyBoxElement.IsCut): the one under the pointer, else the one the
		/// keyboard focus's mark shows (while it shows)
		/// </summary>
		internal Element TooltipSource => (this._hoverName != null && this._hoverName.IsShown && Canvas.TipTextOf(this._hoverName) != null ? this._hoverName : null) ?? this.FocusedCutText();

		/// <summary>The tooltip's window while a cut name shows one (the test seam: its canvas draws the tip), else null.</summary>
		public TooltipWindow Tooltip => this._tooltip;

		/// <summary>The tooltip's place in logical px in the canvas, where the drawing puts it (empty: no tooltip).</summary>
		public RectangleF TooltipBounds
		{
			get
			{
				Element source = this.TooltipSource;
				if (source == null)
				{
					return RectangleF.Empty;
				}

				// Where the drawing puts the name's own tip (LabelElement.TipOffset: 06's Source line), else 00's place under its row
				LabelElement label = source as LabelElement;
				Element row = Canvas.RowOf(source);
				SizeF size = Canvas.TooltipSize(Canvas.TipTextOf(source), this.EngineScale, this._language, label?.TipMaxWidth ?? TooltipMaxWidth);
				PointF offset = label?.TipOffset ?? new PointF(TooltipLeft, TooltipGap);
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

		// What the tip shows while the text is cut, else null: a name inside a fixed text (a slot's user data) is the name alone, another
		// name its whole text, a key box its key
		private static string TipTextOf(Element element) => element switch
		{
			LabelElement label when label.CutName() != null => label.CutName(),
			LabelElement label when label.IsCut => label.NamePart ?? label.Text,
			KeyBoxElement key when key.IsCut => key.Value,
			DropDownElement drop when drop.IsCut => drop.Value,
			BoxElement box => box.CutText(),
			_ => null,
		};

		// A name's row is its list row or table row (the drawing's .tt-row), else the name itself (a label, or a table cell's box with a cut
		// name); a key box's is the box itself: no drawing puts a key's tip, so it takes 00's place under the box as under a row
		private static Element RowOf(Element element)
		{
			if (element is not LabelElement && element is not BoxElement)
			{
				return element;
			}

			for (Element walk = element.Parent; walk != null; walk = walk.Parent)
			{
				if (walk is ListRowElement || walk is TableRowElement)
				{
					return walk;
				}
			}

			return element;
		}

		// A cut text the keyboard focus shows, while the keyboard is in use (README section 2's cut-name rule: the full text on hover or keyboard
		// focus, while it is cut): a focused key box's own key (also while it captures, when it draws no ring: its key stays drawn, README
		// section 6), else a cut name inside the focused element's mark: a user-data label, a label whose name run is cut (01's title, CutRun),
		// or a table cell's box whose name is cut (TextCutInset)
		private Element FocusedCutText()
		{
			if (this.FocusVisible && this._focused is KeyBoxElement key)
			{
				return key.IsCut ? key : null;
			}

			if (this.FocusVisible && this._focused is DropDownElement drop)
			{
				return drop.IsCut ? drop : null;
			}

			if (!this.FocusVisible || this._focused?.FocusTarget is not (RectangleF Bounds, float _) target)
			{
				return null;
			}

			return this._focused.Descendants().FirstOrDefault(e => e.IsShown && target.Bounds.Contains(e.Bounds) && e switch
			{
				LabelElement l => (l.UserData || l.CutRun != null) && l.IsCut,
				BoxElement b => b.IsCut,
				_ => false,
			});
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

			Element source = this.TooltipSource;
			RectangleF bounds = this.TooltipBounds;
			TooltipWindow tip = this._tooltip;
			if (tip != null && (source == null || tip.Tip.Text != Canvas.TipTextOf(source) || tip.TipCanvas.Palette != this.Palette || tip.TipCanvas.Language != this.Language || tip.Tip.Bounds.Size != bounds.Size))
			{
				this.DropTooltip();
				tip = null;
			}

			if (source == null)
			{
				return;
			}

			if (tip == null)
			{
				tip = new TooltipWindow(this, Canvas.TipTextOf(source), bounds.Size);
				this._tooltip = tip;
			}

			Form owner = this.FindForm();
			if (!this.IsHandleCreated || owner == null || !owner.Visible)
			{
				return;
			}

			Rectangle row = this.RectangleToScreen(this.ToDevice(Canvas.RowOf(source).Bounds));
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
