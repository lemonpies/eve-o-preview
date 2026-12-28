using System;
using System.Drawing;

namespace EveOPreview.View.Windowless
{
	// A Dummy preview label's text in its live look, and at the scale its canvas draws a preview larger than its stage at (NineCellElement)
	public partial class LabelElement
	{
		// Where an outline's copies stand round the text: the recorded one's four (CSS text-shadow), and the live look's eight
		private static readonly Point[] FourSides = { new Point(-1, 0), new Point(1, 0), new Point(0, -1), new Point(0, 1) };
		private static readonly Point[] AllRound = { new Point(-1, 0), new Point(1, 0), new Point(0, -1), new Point(0, 1), new Point(-1, -1), new Point(1, -1), new Point(-1, 1), new Point(1, 1) };

		/// <summary>
		/// The scale the text and its outline are drawn at (1: as laid out). The Dummy canvas sets it with the label's bounds, already scaled,
		/// after each layout pass (NineCellElement.PreviewSize); the text then stands in the middle of its box
		/// </summary>
		internal float DrawnScale { get; set; } = 1f;

		/// <summary>
		/// The share of its recorded font size a label's text is drawn at, before DrawnScale (1: as recorded): the DPS meter's lines at a live
		/// preview's size (NineCellElement.SetOwnScale). Its outline keeps its thickness, as a live preview's does
		/// </summary>
		internal float TextScale { get; set; } = 1f;

		// A Dummy preview label painted in its live overlay font, colour and outline thickness (centred in its box so it scales cleanly)
		private void PaintOverlayLook(PaintContext context, LabelOverlayLook live, Ink? over)
		{
			float sizePx = Math.Max(1f, live.Font.SizeInPoints * (96f / 72f) * context.Scale * this.DrawnScale);
			using (Font font = new Font(live.Font.FontFamily, sizePx, live.Font.Style, GraphicsUnit.Pixel))
			{
				Color? outline = !over.HasValue && live.OutlineSize > 0 ? live.Outline : (Color?)null;
				this.PaintCentred(context, font, over.HasValue ? context.Palette[over.Value] : live.Fore, outline, live.OutlineSize, LabelElement.AllRound);
			}
		}

		// A label in its recorded font at the drawn scale (the DPS meter's lines, the empty symbol block's text), its 1 px outline with it
		private void PaintScaled(PaintContext context, Ink text, Ink? outline)
		{
			Font own = context.Font(this.Font);
			using (Font font = new Font(own.FontFamily, Math.Max(1f, own.Size * this.DrawnScale * this.TextScale), own.Style, own.Unit))
			{
				this.PaintCentred(context, font, context.Palette[text], outline.HasValue ? context.Palette[outline.Value] : (Color?)null, 1f, LabelElement.FourSides);
			}
		}

		// The text on one line in the middle of its box, over its outline (null: none), whose copies stand its thickness away, at least 1 device px
		private void PaintCentred(PaintContext context, Font font, Color color, Color? outline, float thickness, Point[] around)
		{
			float line = Math.Max(font.Size * this.LineFactor, font.GetHeight(96f));
			float width = MockupText.Width(this.Text, font);
			float left = (this.Bounds.Left * context.Scale) + Math.Max(0f, ((this.Bounds.Width * context.Scale) - width) / 2f);
			float top = (this.Bounds.Top * context.Scale) + (((this.Bounds.Height * context.Scale) - line) / 2f);
			if (outline.HasValue)
			{
				int px = Math.Max(1, context.Px(thickness * this.DrawnScale));
				foreach (Point offset in around)
				{
					MockupText.DrawLine(context.Graphics, this.Text, font, outline.Value, left + (offset.X * px), top + (offset.Y * px), line, 0f);
				}
			}

			MockupText.DrawLine(context.Graphics, this.Text, font, color, left, top, line, 0f);
		}
	}
}
