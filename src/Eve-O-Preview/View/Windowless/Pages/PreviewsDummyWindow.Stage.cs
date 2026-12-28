using System;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View.Windowless.Pages
{
	// The Dummy window grown for previews larger than the box the record draws the canvas: that box, the canvas's stage, takes the preview's
	// size, so the preview shows at its own size, and the window grows by as much; the hint over the canvas is as wide as the stage, as
	// 02-previews-dummy-preview-and-picked-file-states.html draws it, and what stands under the canvas moves down
	internal sealed partial class PreviewsDummyWindow
	{
		/// <summary>The most of its screen's work area the window grows to, across and down.</summary>
		internal const float MostOfWorkArea = 0.9f;

		// The hint over the canvas (.dprev-hint), whose recorded max width is the drawn stage's width
		private const string HintClass = "dprev-hint";

		// The stage for the preview's size now: the drawn one where it holds the preview, where no size is set and while the window is on no
		// screen; else as large as the preview, or as the window may grow on its screen, the canvas then scaled down to it with its ratio kept
		private void FitStage()
		{
			if (this._canvas == null)
			{
				return;
			}

			SizeF drawn = this.View.Find(this._canvas.Name).Box.Size;
			(string Canvas, string Hint, SizeF Stage, SizeF Window)? grown = this.GrownStage(drawn);
			this._canvas.GrownFrom = grown.HasValue ? drawn : (SizeF?)null;
			this.Canvas.GrowBox(grown);
		}

		// The stage larger than the drawn one the preview needs, and the most the window may take, in logical px, with the names of the canvas and
		// of the hint; null: the drawn one
		private (string Canvas, string Hint, SizeF Stage, SizeF Window)? GrownStage(SizeF drawn)
		{
			if (!(this._canvas.ShownPreview is Size preview) || (preview.Width <= drawn.Width && preview.Height <= drawn.Height)
				|| !((this.Canvas.FindForm() as DialogWindow)?.WorkArea is Rectangle area))
			{
				return null;
			}

			string hint = this.View.Elements.First(e => PreviewsDummyWindow.HasClass(e, PreviewsDummyWindow.HintClass)).Name;
			float share = MostOfWorkArea / this.Canvas.EngineScale;
			SizeF window = new SizeF(area.Width * share, area.Height * share);
			float mostWidth = Math.Max(drawn.Width, (float)Math.Floor(window.Width - (this.View.Root.Box.Width - drawn.Width)));

			// From the widest stage the preview may need: the height round it is measured at its width, and a stage that height makes narrower is
			// measured again, since its texts may take more lines there. Each round is narrower, so it ends, at the largest stage that fits
			SizeF stage = new SizeF(Math.Max(drawn.Width, Math.Min(mostWidth, preview.Width)), drawn.Height);
			float measured;
			do
			{
				measured = stage.Width;
				float round = this.Canvas.HeightRoundBox((this._canvas.Name, hint, new SizeF(measured, drawn.Height), window));
				float mostHeight = Math.Max(drawn.Height, (float)Math.Floor(window.Height - round));
				float scale = Math.Min(1f, Math.Min(mostWidth / preview.Width, mostHeight / preview.Height));
				stage = new SizeF(Math.Max(drawn.Width, Math.Min(mostWidth, (float)Math.Ceiling(preview.Width * scale))),
					Math.Max(drawn.Height, Math.Min(mostHeight, (float)Math.Ceiling(preview.Height * scale))));
			}
			while (stage.Width < measured);

			return stage == drawn ? ((string, string, SizeF, SizeF)?)null : (this._canvas.Name, hint, stage, window);
		}
	}
}
