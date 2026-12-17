using EveOPreview.Services;
using System;

namespace EveOPreview.View
{
	// The colour bleed over the preview (status-effects design 3.2): the bleed of the top status on the client whose Bleed box is ticked, in
	// the two Strength sliders' reach and strength and the status's bleed colour (MarkerStyle.Looks), under the labels, the system name and
	// the icon row. The overlay chooses it and paints none of it by design: the preview's own glow window shows it, a smooth glow under
	// this window (BleedGlowWindow, ThumbnailView.Glow.cs), which a colour-keyed window could only dither
	public partial class ThumbnailOverlay
	{
		// The marker whose bleed tints the preview now, null for none (no status with a ticked Bleed box is on). The order is the player's
		// one priority order (GameLogStatusOrder, StatusLooks.RankOf), the icons' too; the one highest in it wins. A status's two markers
		// (the neutralizer and the nosferatu) share its place, and the first of them on the list wins
		public GameLogMarkerKind? BleedKind => this.TopBleedSlot()?.Kind;

		// That marker's bleed look, which the glow window draws; null for none
		public BleedLook? ShownBleedLook
		{
			get
			{
				MarkerSlot? top = this.TopBleedSlot();
				return top.HasValue ? this._markerStyle.Looks.BleedOf(top.Value.Kind) : null;
			}
		}

		private MarkerSlot? TopBleedSlot()
		{
			// None while the Status markers switch is off; a marker past its end is no bleed even before the refresh drops it, so the two
			// end together
			if (!this._statusEvents)
			{
				return null;
			}

			DateTime now = this.Clock();
			StatusLooks looks = this._markerStyle.Looks;
			MarkerSlot? best = null;
			int bestPlace = int.MaxValue;
			foreach (MarkerSlot slot in this._markerSlots)
			{
				if ((slot.End <= now) || !looks.BleedOf(slot.Kind).HasValue)
				{
					continue;
				}

				int place = looks.RankOf(slot.Kind);
				if (place < bestPlace)
				{
					best = slot;
					bestPlace = place;
				}
			}

			return best;
		}
	}
}
