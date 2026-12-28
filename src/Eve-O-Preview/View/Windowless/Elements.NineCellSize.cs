using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View.Windowless
{
	// The Dummy canvas at the size of the player's previews. The box the layout gives the canvas is its stage, which never changes, so the
	// window and what stands under the canvas stay where they are; after each pass the canvas takes the preview's size in the middle of it,
	// and what it holds follows
	public sealed partial class NineCellElement
	{
		private Size? _previewSize;
		private float _contentScale = 1f;
		// The parts drawn at a scale of their own on top of the canvas's (SetOwnScale)
		private readonly Dictionary<Element, float> _ownScales = new Dictionary<Element, float>();

		/// <summary>
		/// The size of the preview the canvas stands for (the profile's ThumbnailSize), or null: the canvas fills its stage, as the record draws
		/// it. A preview the stage holds shows at its own size, one logical px to a px; a larger one is scaled down to the stage with its ratio
		/// kept, and its parts, their insets and the active client border with it (ContentScale)
		/// </summary>
		public Size? PreviewSize
		{
			get => this._previewSize;
			set
			{
				if (this._previewSize != value)
				{
					this._previewSize = value;
					this.Canvas?.LayOut();
				}
			}
		}

		/// <summary>The size of the preview the canvas shows: PreviewSize, or null where that is none or has no width or height.</summary>
		internal Size? ShownPreview => this._previewSize is Size size && size.Width > 0 && size.Height > 0 ? size : (Size?)null;

		/// <summary>
		/// Draws a part and its texts at a scale of its recorded size, before the canvas's own (ContentScale): the DPS meter's block at the size
		/// a live preview gives it; 1: as recorded
		/// </summary>
		internal void SetOwnScale(Element part, float scale)
		{
			if (this._ownScales.TryGetValue(part, out float now) ? now != scale : scale != 1f)
			{
				this._ownScales[part] = scale;
				this.Canvas?.LayOut();
			}
		}

		/// <summary>The scale the preview is shown at: 1, or less where it is larger than the stage.</summary>
		public float ContentScale
		{
			get
			{
				this.Canvas?.FlushLayout();
				return this._contentScale;
			}
		}

		// The parts' least distances from the edge, and the gap of a pair, at the scale
		private float SideRoom => SideInset * this._contentScale;

		private float EndRoom => EndInset * this._contentScale;

		private float PairRoom => PairGap * this._contentScale;

		// The canvas from its stage (its bounds as the pass gave them) to the preview's size in the middle of it, whole px from the stage's top
		// left so a preview at its own size keeps its whole px
		private void FitPreview()
		{
			RectangleF stage = this.Bounds;
			RectangleF fitted = stage;
			this._contentScale = 1f;
			if (this.ShownPreview is Size size && stage.Width > 0f && stage.Height > 0f)
			{
				this._contentScale = Math.Min(1f, Math.Min(stage.Width / size.Width, stage.Height / size.Height));
				float width = Math.Min(stage.Width, size.Width * this._contentScale);
				float height = Math.Min(stage.Height, size.Height * this._contentScale);
				fitted = new RectangleF(stage.X + (float)Math.Round((stage.Width - width) / 2f), stage.Y + (float)Math.Round((stage.Height - height) / 2f), width, height);
			}

			if (fitted != stage)
			{
				this.Bounds = fitted;
				foreach (Element drawing in this.Children.Where(c => !this._kinds.ContainsKey(c)))
				{
					NineCellElement.FitDrawing(drawing, stage, fitted);
				}
			}

			foreach (Element part in this._order)
			{
				NineCellElement.ScalePart(part, this._contentScale, this._ownScales.TryGetValue(part, out float own) ? own : 1f, this.ShownPreview.HasValue);
			}
		}

		// One of the canvas's own drawings at the same share of the canvas as of the stage: a grid line as long as the canvas, a star at its size
		private static void FitDrawing(Element drawing, RectangleF stage, RectangleF fitted)
		{
			RectangleF b = drawing.Bounds;
			float across = fitted.Width / stage.Width;
			float down = fitted.Height / stage.Height;
			bool guide = drawing.Name.StartsWith(GuidePrefix, StringComparison.Ordinal);
			bool upright = b.Height > b.Width;
			drawing.MoveTo(new RectangleF(fitted.X + ((b.X - stage.X) * across), fitted.Y + ((b.Y - stage.Y) * down),
				guide && !upright ? b.Width * across : b.Width, guide && upright ? b.Height * down : b.Height));
		}

		// A part and what it holds at the canvas's scale and its own (SetOwnScale), about its top left (Arrange puts it at its place after), its
		// texts drawn at them too, a symbol's corner marks as thin as a live preview's (live: the canvas shows a preview's size). A hidden
		// element is left alone: the pass gave it no new bounds, so it would shrink again each time (shown, it gets a pass of its own)
		private static void ScalePart(Element part, float canvasScale, float ownScale, bool live)
		{
			float scale = canvasScale * ownScale;
			PointF at = part.Bounds.Location;
			foreach (Element element in part.Descendants().Where(e => e.IsShown))
			{
				if (element is LabelElement label)
				{
					label.DrawnScale = canvasScale;
					label.TextScale = ownScale;
				}
				else if (element is MarkerSlotElement slot)
				{
					slot.ThinsBelowDrawn = live;
				}

				if (scale != 1f)
				{
					RectangleF b = element.Bounds;
					element.Bounds = new RectangleF(at.X + ((b.X - at.X) * scale), at.Y + ((b.Y - at.Y) * scale), b.Width * scale, b.Height * scale);
				}
			}
		}
	}
}
