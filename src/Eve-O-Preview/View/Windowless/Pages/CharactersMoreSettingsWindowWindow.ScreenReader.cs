using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The More settings window's controls with no words of their own, named for a screen reader (README 6) by the rows page 02 names the same
	/// controls with: the size's two boxes by Size and its lock, the opacity slider, the zoom's factor and direction, the two colour swatches, the
	/// file's Clear, and the title bar's "×" (sweep 2, R5 and R6)
	/// </summary>
	internal sealed partial class CharactersMoreSettingsWindowWindow
	{
		// Page 02's Direction (PreviewsPage's row beside its direction drop-down)
		private const string DirectionNameRow = "fd8e45bac7";

		// Each control the view draws, named once it is found by its line's words (as WireControls finds it)
		private void NameControls()
		{
			this._closeXButton.ScreenReaderName = DialogWindow.CloseNameIn(this.Canvas.Language);
			ElementData sizeLine = this.LineOf(CustomSection, SizeRow);
			foreach (NumberBoxElement side in this.InLine<NumberBoxElement>(sizeLine))
			{
				side.ScreenReaderName = this.Row(SizeRow);
			}

			foreach (ButtonElement lockButton in this.InLine<ButtonElement>(sizeLine))
			{
				lockButton.ScreenReaderName = this.Row(PreviewsPage.RatioLockRow);
			}

			foreach (SliderElement slider in this.InLine<SliderElement>(this.LineOf(CustomSection, OpacityRow)))
			{
				slider.ScreenReaderName = this.Row(OpacityRow);
			}

			ElementData zoomLine = this.LineOf(CustomSection, ZoomRow);
			foreach (NumberBoxElement factor in this.InLine<NumberBoxElement>(zoomLine))
			{
				factor.ScreenReaderName = this.Row(ZoomRow);
			}

			foreach (DropDownElement direction in this.InLine<DropDownElement>(zoomLine))
			{
				direction.ScreenReaderName = this.Row(DirectionNameRow);
			}

			foreach (ColorTileElement swatch in this.InLine<ColorTileElement>(this.LineOf(PreviewModeSection, ColourRow)))
			{
				swatch.ScreenReaderName = this.Row(PreviewsPage.ColorRow);
			}

			foreach (ColorTileElement swatch in this.InLine<ColorTileElement>(this.LineOf(CustomSection, BorderRow)))
			{
				swatch.ScreenReaderName = this.Row(BorderRow);
			}

			ButtonElement clear = this.ControlOf<ButtonElement>(PreviewModeSection, ClearRow);
			if (clear != null)
			{
				clear.ScreenReaderName = this.Row(ClearRow);
			}
		}
	}
}
