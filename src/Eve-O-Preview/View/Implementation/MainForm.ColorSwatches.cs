using System;
using System.Drawing;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The four colour pickers that were plain panels (plain-preview colour, name colour, name outline colour, highlight colour) are
	// ColorSwatch like the other eight: focus, keyboard, tooltip, and the pick itself, which the swatch runs through the window's
	// common dialog host (UX, PO-05)
	public partial class MainForm
	{
		// True while a value is being put into a swatch from code (the presenter's push, a reset): that is not a pick
		private bool _swatchFromCode;

		private void WireColorSwatches()
		{
			foreach (ColorSwatch swatch in new[] { this.PreventPreviewColorButton, this.OverlayLabelColorButton, this.OverlayLabelOutlineColorButton, this.ActiveClientHighlightColorButton })
			{
				// The window's tooltips say what the swatch is for; the swatch's own default text (about #000001) is not shown on top
				swatch.ToolTipText = null;
				swatch.ColorChanged += (sender, e) => this.PickedSwatchColor((ColorSwatch)sender);
			}
		}

		// A pick by the user: the new colour is the setting, and the options are saved
		private void PickedSwatchColor(ColorSwatch swatch)
		{
			if (this._swatchFromCode)
			{
				return;
			}

			if (ReferenceEquals(swatch, this.PreventPreviewColorButton))
			{
				this._preventPreviewColor = swatch.Value;
			}
			else if (ReferenceEquals(swatch, this.OverlayLabelColorButton))
			{
				this._OverlayLabelColor = swatch.Value;
			}
			else if (ReferenceEquals(swatch, this.OverlayLabelOutlineColorButton))
			{
				this._OverlayLabelOutlineColor = swatch.Value;
			}
			else
			{
				this._activeClientHighlightColor = swatch.Value;
			}

			this.OptionChanged_Handler(swatch, EventArgs.Empty);
		}

		private void SetSwatchFromCode(ColorSwatch swatch, Color value)
		{
			if (swatch == null)
			{
				return;
			}

			bool was = this._swatchFromCode;
			this._swatchFromCode = true;
			try
			{
				swatch.Value = value;
			}
			finally
			{
				this._swatchFromCode = was;
			}
		}
	}
}
