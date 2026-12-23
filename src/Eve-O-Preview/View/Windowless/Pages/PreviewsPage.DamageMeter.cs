using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// Tab 1's DPS meter row, the bottom left's second row under Status markers: its box, and its In and Out colour tiles with their labels,
	/// greyed while the box is unticked. Not greyed with Status markers: the meter has its own switch
	/// </summary>
	internal sealed partial class PreviewsPage
	{
		// The In and Out labels beside the tiles
		internal const string DamageInRow = "aef36502d6";
		internal const string DamageOutRow = "220e06ba2f";

		private LabelElement[] _damageLabels = Array.Empty<LabelElement>();

		// The controls the DPS meter's box greys: its two tiles and their labels
		private Element[] DamageMeterControls()
		{
			return new Element[] { this._damageInColorColorTile, this._damageOutColorColorTile }.Concat(this._damageLabels).ToArray();
		}

		// The labels are drawn greyed, as the row is with its box unticked by default (their drawn grey is their disabled look,
		// PageFromData.TakeDisabledLook); ticked, they take the look of the Active client row's Color label, the same label beside the same
		// kind of tile. The tiles are named for a screen reader by the row's box and their label
		private void BindDamageMeter()
		{
			LabelElement live = PreviewsPage.LabelBeside(this._activeColorColorTile);
			this._damageLabels = new[] { PreviewsPage.LabelBeside(this._damageInColorColorTile), PreviewsPage.LabelBeside(this._damageOutColorColorTile) };
			foreach (LabelElement label in this._damageLabels)
			{
				label.DisabledInk ??= label.Color;
				label.Color = live.Color;
			}

			this._damageInColorColorTile.ScreenReaderName = this._damageMeterCheckBox.Text + " " + this.Row(PreviewsPage.DamageInRow);
			this._damageOutColorColorTile.ScreenReaderName = this._damageMeterCheckBox.Text + " " + this.Row(PreviewsPage.DamageOutRow);
		}

		// The label drawn last before a colour tile in its row (.ov-hl-pair: the label, then the tile)
		private static LabelElement LabelBeside(ColorTileElement tile)
		{
			List<Element> row = tile.Parent.Children.ToList();
			return row.Take(row.IndexOf(tile)).OfType<LabelElement>().Last();
		}
	}
}
