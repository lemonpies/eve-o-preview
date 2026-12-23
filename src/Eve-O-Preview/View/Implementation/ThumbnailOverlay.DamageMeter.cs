using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The DPS meter on the overlay: one block at the player's place, the incoming line over the outgoing one, each there only while the
	// game log hands it a text
	public partial class ThumbnailOverlay
	{
		// Incoming damage in red, outgoing in cyan
		public static readonly Color DamageIncomingColour = Color.FromArgb(239, 68, 68);
		public static readonly Color DamageOutgoingColour = Color.FromArgb(34, 211, 238);

		private string _damageIncoming = string.Empty;
		private string _damageOutgoing = string.Empty;
		private PartPlace _damagePlace = PartPlace.FromAnchor(ThumbnailLimits.GameLogDamageAnchorDefault);
		private int _damageSizePercent = OverlayLayout.DefaultSizePercent;
		// The block for its inputs: the text is measured by building its path, and every paint and marker layout asks
		private ((string, string, PartPlace, int, Size, int) Key, Rectangle Box, float Em)? _damageLayout;

		public string DamageIncomingText => this._damageIncoming;

		public string DamageOutgoingText => this._damageOutgoing;

		public void SetDamageText(string incoming, string outgoing)
		{
			string inText = incoming ?? string.Empty;
			string outText = outgoing ?? string.Empty;
			if ((inText == this._damageIncoming) && (outText == this._damageOutgoing))
			{
				return;
			}

			this._damageIncoming = inText;
			this._damageOutgoing = outText;
			this.PaintVersion++;
		}

		// Where the block stands and the size percentage of the icon row, which its text follows (GameLogIconSizePercent)
		public void SetDamageStyle(PartPlace place, int sizePercent)
		{
			if ((place == this._damagePlace) && (sizePercent == this._damageSizePercent))
			{
				return;
			}

			this._damagePlace = place;
			this._damageSizePercent = sizePercent;
			if (this.HasDamageText)
			{
				this.PaintVersion++;
			}
		}

		private bool HasDamageText => (this._damageIncoming.Length > 0) || (this._damageOutgoing.Length > 0);

		// Where the block sits now, empty when none is painted. The icon row and the ISK counter's text keep off it
		public Rectangle GetDamageTextBox()
		{
			return this.DamageLayout().Box;
		}

		private List<(string Text, Color Colour)> DamageLines()
		{
			return new[] { (Text: this._damageIncoming, Colour: ThumbnailOverlay.DamageIncomingColour), (Text: this._damageOutgoing, Colour: ThumbnailOverlay.DamageOutgoingColour) }
				.Where(line => line.Text.Length > 0).ToList();
		}

		private (Rectangle Box, float Em) DamageLayout()
		{
			if (!this.HasDamageText)
			{
				return (Rectangle.Empty, 0f);
			}

			var key = (this._damageIncoming, this._damageOutgoing, this._damagePlace, this._damageSizePercent, this.ClientSize, this._showBorderWidth);
			if (this._damageLayout?.Key != key)
			{
				int margin = OverlayLayout.IconMargin(this._showBorderWidth);
				List<string> texts = this.DamageLines().Select(line => line.Text).ToList();
				(float em, Size size) = OverlayLayout.FitDamageText(OverlayLayout.IconSize(this.ClientSize.Height, this._damageSizePercent),
					this.ClientSize.Width - (2 * margin), this.ClientSize.Height - (2 * margin), at => MarkerIcon.MeasureDamage(texts, at));
				Rectangle box = OverlayLayout.DamageText(this._damagePlace, size, this.ClientSize.Width, this.ClientSize.Height, this._showBorderWidth);
				this._damageLayout = (key, box, em);
			}

			return (this._damageLayout.Value.Box, this._damageLayout.Value.Em);
		}

		private void ShowDamageMeter(PaintEventArgs e)
		{
			(Rectangle box, float em) = this.DamageLayout();
			if ((box.Width > 0) && Rectangle.Inflate(box, 2, 2).IntersectsWith(e.ClipRectangle))
			{
				MarkerIcon.DrawDamage(e.Graphics, this.DamageLines(), box, em);
			}
		}
	}
}
