using System.Drawing;
using System.Linq;

namespace EveOPreview.View.Windowless
{
	public sealed partial class TableRows
	{
		// A name a row's cell holds in its own box (a text node of the class tx: 03's Character cell, 04's Members name) is as wide as the sample name
		// the record draws, the layout never growing a sample text that cuts with "…"; a longer name takes the room up to the end of the box it stands in
		// (the cell's name box, the Online badge beside it) before it is cut, as the table's own column would show it. A box that holds a part after the
		// name (the "also in" tag) shares its room as the pass gave it
		private void WidenNames()
		{
			foreach (Made made in this._made.Values)
			{
				foreach ((LabelElement label, float inset) in made.Names)
				{
					Element parent = label.Parent;
					if (!made.Row.Visible || !label.Visible || parent == null || !label.IsCut)
					{
						continue;
					}

					RectangleF bounds = label.Bounds;
					bool shared = parent.Children.Any(other => !ReferenceEquals(other, label) && other.Visible && other.Bounds.Left >= bounds.Right - 0.5f
						&& other.Bounds.Top < bounds.Bottom && other.Bounds.Bottom > bounds.Top);
					float room = parent.Bounds.Right - inset - bounds.X;
					if (!shared && room > bounds.Width)
					{
						label.Bounds = new RectangleF(bounds.X, bounds.Y, room, bounds.Height);
					}
				}
			}
		}
	}
}
