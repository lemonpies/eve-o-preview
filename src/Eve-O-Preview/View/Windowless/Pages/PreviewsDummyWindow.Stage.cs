using System;
using System.Drawing;

namespace EveOPreview.View.Windowless.Pages
{
	// The Dummy window grown for previews larger than the box the record draws the canvas: that box, the canvas's stage, takes the preview's
	// size, so the preview shows at its own size, and the window grows by as much; what stands under the canvas moves down
	internal sealed partial class PreviewsDummyWindow
	{
		/// <summary>The most of its screen's work area the window grows to, across and down.</summary>
		internal const float MostOfWorkArea = 0.9f;

		// The window's height round the stage in its language, read once, while the stage is the drawn one: a wider window may take fewer second
		// lines, never more, so the height left for the stage is never too much
		private float? _heightRoundStage;

		// The stage for the preview's size now: the drawn one where it holds the preview, where no size is set and while the window is on no
		// screen; else as large as the preview, or as the window may grow on its screen, the canvas then scaled down to it with its ratio kept
		private void FitStage()
		{
			if (this._canvas == null)
			{
				return;
			}

			SizeF drawn = this.View.Find(this._canvas.Name).Box.Size;
			(SizeF Stage, SizeF Window)? grown = this.GrownStage(drawn);
			this._canvas.GrownFrom = grown.HasValue ? drawn : (SizeF?)null;
			this.Canvas.GrowBox(this._canvas.Name, grown);
		}

		// The stage larger than the drawn one the preview needs, and the most the window may take, in logical px; null: the drawn one
		private (SizeF Stage, SizeF Window)? GrownStage(SizeF drawn)
		{
			if (!(this._canvas.ShownPreview is Size preview) || (preview.Width <= drawn.Width && preview.Height <= drawn.Height)
				|| !((this.Canvas.FindForm() as DialogWindow)?.WorkArea is Rectangle area))
			{
				return null;
			}

			if (this._heightRoundStage == null)
			{
				Layout.LayoutResult laidOut = this.Canvas.LayoutResult;
				this._heightRoundStage = laidOut.Size.Height - laidOut.Bounds[this._canvas.Name].Height;
			}

			float share = MostOfWorkArea / this.Canvas.EngineScale;
			SizeF window = new SizeF(area.Width * share, area.Height * share);
			float mostWidth = Math.Max(drawn.Width, (float)Math.Floor(window.Width - (this.View.Root.Box.Width - drawn.Width)));
			float mostHeight = Math.Max(drawn.Height, (float)Math.Floor(window.Height - this._heightRoundStage.Value));
			float scale = Math.Min(1f, Math.Min(mostWidth / preview.Width, mostHeight / preview.Height));
			SizeF stage = new SizeF(Math.Max(drawn.Width, Math.Min(mostWidth, (float)Math.Ceiling(preview.Width * scale))),
				Math.Max(drawn.Height, Math.Min(mostHeight, (float)Math.Ceiling(preview.Height * scale))));
			return stage == drawn ? ((SizeF, SizeF)?)null : (stage, window);
		}
	}
}
