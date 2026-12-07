using System;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The cut name's tooltip (README section 6, the one tooltip allowed; 00-shared-states-and-pickers.html section 8, CSS 936-948, drawn at
	/// 4357, light 4368): a user-data name the layout cut with "…" shows its full text, on hover or keyboard focus, only while it is cut. The
	/// tip is one line in the body font (line height 1.2), 4 px above and below and 7 px at the sides inside a 1 px border, radius 2, at most
	/// 320 px wide; it stands 18 px right of its row's left and 4 px below the row (left 18, top 30 under the 26 px row)
	/// </summary>
	public partial class Canvas
	{
		public const float TooltipLeft = 18f;
		public const float TooltipGap = 4f;
		public const float TooltipPadX = 7f;
		public const float TooltipPadY = 4f;
		public const float TooltipRadius = 2f;
		public const float TooltipMaxWidth = 320f;
		public const float TooltipLineHeight = 1.2f;

		/// <summary>The cut name the tooltip shows: the one under the pointer, else the one inside the keyboard focus's mark (while it shows).</summary>
		internal LabelElement TooltipLabel => this._tooltipLabel ?? this.FocusedCutLabel();

		/// <summary>The tooltip's place in logical px (empty: no tooltip).</summary>
		public RectangleF TooltipBounds
		{
			get
			{
				LabelElement label = this.TooltipLabel;
				if (label == null)
				{
					return RectangleF.Empty;
				}

				// Its row is the name's list row (the drawing's .tt-row), else the name itself
				Element row = label;
				for (Element walk = label.Parent; walk != null; walk = walk.Parent)
				{
					if (walk is ListRowElement)
					{
						row = walk;
						break;
					}
				}

				float scale = this.EngineScale;
				float text = MockupText.Width(label.Text, EngineFonts.Get(FontRole.Body, scale, this._language)) / scale;
				float width = Math.Min(TooltipMaxWidth, text + (2f * TooltipPadX) + 2f);
				float height = (float)Math.Round(EngineFonts.SizePx(FontRole.Body) * TooltipLineHeight) + (2f * TooltipPadY) + 2f;
				return new RectangleF(row.Bounds.Left + TooltipLeft, row.Bounds.Bottom + TooltipGap, width, height);
			}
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

		private void PaintTooltip(PaintContext context)
		{
			LabelElement label = this.TooltipLabel;
			if (label == null)
			{
				return;
			}

			StateLook look = Palette.Look(ElementKind.Label, "Tooltip", StateSlot.Tooltip);
			RectangleF tip = this.TooltipBounds;
			context.Box(tip, TooltipRadius, look.Fill, look.Border);
			RectangleF text = new RectangleF(tip.Left + 1f + TooltipPadX, tip.Top + 1f + TooltipPadY, Math.Max(0f, tip.Width - 2f - (2f * TooltipPadX)), tip.Height - 2f - (2f * TooltipPadY));
			context.Text(label.Text, FontRole.Body, look.Text.Value, text, false, TooltipLineHeight);
		}
	}
}
