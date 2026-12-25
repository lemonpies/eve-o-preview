using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A drag that takes several selected rows along: each one's place is its ghost, the row it was taken by is lifted at the pointer, and a
	/// small count in the primary button's colours stands on the lifted row's top right corner. No mock-up draws one
	/// </summary>
	public partial class Canvas
	{
		public const float DragCountHeight = 16f;
		public const float DragCountPadding = 5f;
		public const float DragCountRadius = 8f;

		/// <summary>The rows the drag under way moves, in their order: the dragged one alone or every selected one; none without a row's drag.</summary>
		internal IReadOnlyList<Element> DraggedRows => (this._drag as IDraggableRow)?.DraggedRows ?? Array.Empty<Element>();

		// Whether the drag under way takes an element along: the dragged one, or a row selected with it
		private bool IsDragged(Element element)
		{
			return this._drag != null && (ReferenceEquals(element, this._drag)
				|| (element is IDraggableRow && ReferenceEquals(element.Parent, this._drag.Parent) && this.DraggedRows.Contains(element)));
		}

		private string DragCountText => this.DraggedRows.Count.ToString(CultureInfo.InvariantCulture);

		private float DragCountTextWidth => MockupText.Width(this.DragCountText, EngineFonts.Get(FontRole.TagBold, this.EngineScale, this._language)) / this.EngineScale;

		/// <summary>Where the count of the rows dragged stands (logical px; empty: one row or none is dragged).</summary>
		internal RectangleF DragCountBounds
		{
			get
			{
				if (this.DraggedRows.Count < 2)
				{
					return RectangleF.Empty;
				}

				RectangleF lifted = this.FloatBounds;
				float width = Math.Max(DragCountHeight, this.DragCountTextWidth + (2f * DragCountPadding));
				return new RectangleF(lifted.Right - (width / 2f), lifted.Top - (DragCountHeight / 2f), width, DragCountHeight);
			}
		}

		private void PaintDragCount(PaintContext context)
		{
			RectangleF at = this.DragCountBounds;
			if (at.IsEmpty)
			{
				return;
			}

			context.Box(at, DragCountRadius, Token.PrimaryBack, Token.PrimaryBorder);
			float text = this.DragCountTextWidth;
			context.Text(this.DragCountText, FontRole.TagBold, Token.PrimaryText, new RectangleF(at.Left + ((at.Width - text) / 2f), at.Top, text, at.Height));
		}
	}
}
