using System.Drawing;

namespace EveOPreview.View.Windowless
{
	public partial class LabelElement
	{
		/// <summary>
		/// The box another view of its record draws in this label's place (the setup wizard's bar: a passed step's number is a "\u2713" in its round
		/// badge), painted where the label stands in place of its own look; null: the label as its own record draws it
		/// </summary>
		internal BoxElement DrawnAs { get; set; }

		/// <summary>
		/// Whether its record clips it (overflow: hidden, 04's .stx): the boxes of its inline chips (the search's highlight, .mhl) show inside its
		/// bounds only. A chip's box is its font's content area, 16 px for Segoe UI at 11.67 px, on a 13.42 px line: the browser cuts it to the
		/// line, its rounded corners with it. Its texts are painted whole, as every text (MockupText)
		/// </summary>
		public bool ClipsChips { get; set; }

		internal override bool PaintChildren(PaintContext context, Rectangle clip)
		{
			Canvas canvas = this.Canvas;
			if (canvas == null || !this.ClipsChips)
			{
				return false;
			}

			Rectangle inside = Rectangle.Intersect(clip, context.Device(this.Bounds));
			PaintState state = context.Save();
			context.Clip(inside);
			foreach (Element child in this.Children)
			{
				canvas.PaintChild(context, child, inside);
			}

			context.Restore(state);
			return true;
		}
	}
}
