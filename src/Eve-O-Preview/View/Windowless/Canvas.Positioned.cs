using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A positioned element (Element.Positioned: the record's position: absolute) is painted over the canvas's in-flow elements, after all of
	/// them, as the browser paints a positioned element over the in-flow content of its stacking context, and the pointer reaches it first.
	/// 06's import preview draws the source file's list (.dd-popup in .src-pick-row) over the profile name and the switch rows after its row;
	/// a positioned element raised over its own siblings only (PageFromData.InPaintOrder) lay under them. Inside a see-through layer or a part
	/// its owner paints (PaintChild) it is painted in place: that layer is its own, as an opacity's stacking context is
	/// </summary>
	public partial class Canvas
	{
		// The paint pass whose positioned elements wait for the in-flow ones: the context of the canvas's own pass, null outside it
		private PaintContext _liftContext;

		// The positioned elements met in the pass, in document order, with the clip their ancestors set
		private List<(Element Element, Rectangle Clip)> _lifted;

		// The lifted element being painted now (in the pass's end), painted in place
		private Element _liftedNow;

		private void PaintInFlowThenPositioned(PaintContext context, Rectangle clip)
		{
			this._liftContext = context;
			this._lifted = new List<(Element, Rectangle)>();
			try
			{
				foreach (Element child in this.Root.Children)
				{
					this.PaintElement(context, child, clip);
				}

				// One lifted inside another waits for it: it is added while its owner is painted, after it
				for (int i = 0; i < this._lifted.Count; i++)
				{
					(Element element, Rectangle under) = this._lifted[i];
					System.Drawing.Drawing2D.GraphicsState state = context.Graphics.Save();
					context.Graphics.SetClip(under);
					this._liftedNow = element;
					this.PaintElement(context, element, under);
					context.Graphics.Restore(state);
				}
			}
			finally
			{
				// Ends the pass's state whatever happened in it: a later pass or a part painted alone (PaintChild) paints in place
				this._liftContext = null;
				this._lifted = null;
				this._liftedNow = null;
			}
		}

		// Whether the element waits for the in-flow ones (it was taken into the list), or is painted now
		private bool Lifts(PaintContext context, Element element, Rectangle clip)
		{
			if (!element.Positioned || this._lifted == null || !ReferenceEquals(context, this._liftContext) || ReferenceEquals(element, this._liftedNow))
			{
				return false;
			}

			this._lifted.Add((element, clip));
			return true;
		}

		// A part its owner paints (NineCellElement's cells): in place, inside its owner's own paint
		private void PaintInPlace(PaintContext context, Element child, Rectangle clip)
		{
			PaintContext lift = this._liftContext;
			this._liftContext = null;
			try
			{
				this.PaintElement(context, child, clip);
			}
			finally
			{
				// The pass lifts again after the part, whatever happened in it
				this._liftContext = lift;
			}
		}

		// The positioned element on top at a point, the last painted first; null where none is
		private static Element HitPositioned(Element root, PointF point)
		{
			foreach (Element lifted in root.Descendants().Where(e => e.Positioned).Reverse())
			{
				if (Canvas.ShownAt(lifted, point) && Canvas.HitTest(lifted, point) is Element hit)
				{
					return hit;
				}
			}

			return null;
		}

		// Its ancestors are shown and those that clip hold the point
		private static bool ShownAt(Element element, PointF point)
		{
			for (Element walk = element.Parent; walk != null; walk = walk.Parent)
			{
				if (!walk.Visible || (walk.ClipsChildren && !walk.Bounds.Contains(point)))
				{
					return false;
				}
			}

			return true;
		}
	}
}
