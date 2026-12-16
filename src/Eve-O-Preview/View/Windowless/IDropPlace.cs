using System.Drawing;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// What takes a drop on an element that isn't a drop place of its own kind (Element.DropPlace: a table's frame where its table reorders
	/// its rows by drag or takes rows from a list, .1)
	/// </summary>
	internal interface IDropPlace
	{
		/// <summary>Whether a drag of an element may be dropped on the element at a point.</summary>
		bool Accepts(Element dragged, PointF point);

		/// <summary>The drag dropped there.</summary>
		void Drop(Element dragged, PointF point);
	}
}
