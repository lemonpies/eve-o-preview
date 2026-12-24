namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// Tab 1's Wormhole class row under System name: its box, its Size slider and its font button, greyed while the box is unticked, and no
	/// colours (each class is drawn in its own). The row is there only while System name is ticked: unticked, it is hidden and gives its room up
	/// </summary>
	internal sealed partial class PreviewsPage
	{
		// The row's key in the record, and its label's
		internal const string WormholeRow = "wh-row";
		internal const string WormholeClassRow = "f076710cda";

		// A page built alone shows the row as it is drawn, until a box gets a value or is ticked
		private void ShowWormholeRow()
		{
			this.Built.Elements[PreviewsPage.WormholeRow].Visible = this._systemNameCheckBox.Checked;
		}

		// The Size slider and the font button, named for a screen reader by the row's box and their column, as the other rows' are
		private void NameWormholeRow()
		{
			this._wormholeSizeSlider.ScreenReaderName = this._wormholeClassCheckBox.Text + " " + this.Row("b7152342a2");
			this.NameFontButton(this._wormholeFontButton, this._wormholeFontButton.Text);
		}
	}
}
