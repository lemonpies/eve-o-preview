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

		// The positioned elements met in the pass, in document order, with the clip their ancestors set: its bounds, the region itself, a
		// rounded ancestor's corners included (the review), and the rounded clips it is inside, whose corners are blended
		// (PaintContext.ClipToKeep, drift A4)
		private List<(Element Element, Rectangle Clip, Region Region, RoundedClip[] Rounded)> _lifted;

		// The canvas's positioned elements in document order, until the tree or a flag changes (the review: each pointer move walked every
		// element)
		private List<Element> _positioned;

		// The lifted element being painted now (in the pass's end), painted in place
		private Element _liftedNow;

		private void PaintInFlowThenPositioned(PaintContext context, Rectangle clip)
		{
			this._liftContext = context;
			this._lifted = new List<(Element, Rectangle, Region, RoundedClip[])>();
			try
			{
				foreach (Element child in this.Root.Children)
				{
					this.PaintElement(context, child, clip);
				}

				// One lifted inside another waits for it: it is added while its owner is painted, after it
				for (int i = 0; i < this._lifted.Count; i++)
				{
					(Element element, Rectangle under, Region region, RoundedClip[] rounded) = this._lifted[i];
					System.Drawing.Drawing2D.GraphicsState state = context.Graphics.Save();
					context.Graphics.SetClip(region, System.Drawing.Drawing2D.CombineMode.Replace);
					this._liftedNow = element;
					context.Clipped(rounded, under, (c, where) => this.PaintElement(c, element, where));
					context.Graphics.Restore(state);
				}
			}
			finally
			{
				// Ends the pass's state whatever happened in it: a later pass or a part painted alone (PaintChild) paints in place
				foreach ((Element _, Rectangle _, Region region, RoundedClip[] _) in this._lifted)
				{
					region.Dispose();
				}

				this._liftContext = null;
				this._lifted = null;
				this._liftedNow = null;
			}
		}

		// Whether the element waits for the in-flow ones (it was taken into the list), or is painted now
		private bool Lifts(PaintContext context, Element element, Rectangle clip)
		{
			if (!element.Positioned || this._lifted == null || ReferenceEquals(element, this._liftedNow))
			{
				return false;
			}

			if (!ReferenceEquals(context, this._liftContext))
			{
				// A rounded clip's corner layer in the pass (PaintContext.Clipped) leaves it out: the pass paints it at its end, its corners with it
				return this._liftContext != null && ReferenceEquals(context.Root, this._liftContext);
			}

			// The Graphics' clip here is every ancestor's, rounded corners included (Canvas.PaintElement): a copy kept for the pass's end
			(Region region, RoundedClip[] rounded) = context.ClipToKeep();
			this._lifted.Add((element, clip, region, rounded));
			return true;
		}

		/// <summary>An element was added, removed or moved, or its Positioned flag changed: the positioned elements are found again.</summary>
		internal void PositionedChanged()
		{
			this._positioned = null;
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
		private Element HitPositioned(PointF point)
		{
			this._positioned ??= this.Root.Descendants().Where(e => e.Positioned).ToList();
			for (int i = this._positioned.Count - 1; i >= 0; i--)
			{
				Element lifted = this._positioned[i];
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
