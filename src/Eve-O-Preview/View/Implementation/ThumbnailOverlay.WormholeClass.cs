using System.Drawing;
using EveOPreview.Configuration;
using EveOPreview.Services.Implementation.Intel;

namespace EveOPreview.View
{
	// The wormhole class on the overlay (C5): a label of its own, at the player's place and in the player's font, in the class's fixed colour
	// (WormholeClasses). It has no colour or edge setting: its edge is the thin black one every label starts with
	public partial class ThumbnailOverlay
	{
		private static readonly Color WormholeClassEdge = Color.Black;
		private const int WormholeClassEdgeSize = 1;

		private (Font Font, Color Fore, PartPlace Place, Size Overlay)? _wormholeClassSetup;
		private Color _wormholeClassColour = Color.White;

		// What the label shows, empty when nothing
		public string WormholeClassText => this.WormholeClassLabel.Text ?? string.Empty;

		// The class of the system shown, or null for none
		public void SetWormholeClass(int? number)
		{
			string text = number.HasValue ? WormholeClasses.TextOf(number.Value) : string.Empty;
			if (this.WormholeClassText == text)
			{
				return;
			}

			if (number.HasValue)
			{
				this._wormholeClassColour = WormholeClasses.ColourOf(number.Value);
			}

			this.WormholeClassLabel.Text = text;
			// The label's place follows its width, and its colour the class
			this._wormholeClassSetup = null;
			this.PaintVersion++;
		}

		public void SetPropertiesWormholeClassLabel(Font font, PartPlace place)
		{
			var setup = (font, this._wormholeClassColour, place, this.Size);
			if (this._wormholeClassSetup == setup)
			{
				return;
			}

			this.SetPropertiesLabel(this.WormholeClassLabel, font, this._wormholeClassColour, WormholeClassEdge, WormholeClassEdgeSize, place);
			this._wormholeClassSetup = setup;
			this.PaintVersion++;
		}
	}
}
