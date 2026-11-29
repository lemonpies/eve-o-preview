using EveOPreview.Services;
using System;
using System.Collections.Generic;

namespace EveOPreview.View
{
	// The colour bleed over the preview (status-effects design 3.2): the colour of the top status effect on the client, in that effect's own
	// reach, strength and colour (MarkerStyle.BleedLooks), under the labels, the system name and the icon row. The overlay chooses it and
	// paints none of it by design: the preview's own glow window shows it, a smooth glow under this window (BleedGlowWindow,
	// ThumbnailView.Glow.cs), which a colour-keyed window could only dither. Off (MarkerStyle.StatusBleed): nothing is looked at or shown
	public partial class ThumbnailOverlay
	{
		// The status effect whose colour tints the preview now, null for none (the bleed is off, no effect is on, or only an outgoing
		// neutralizer or nosferatu is). The order is the player's (GameLogStatusEffectOrder, MarkerStyle.EffectOrder), the one highest in
		// it wins, and it holds every kind once, so there is no tie. The icon row's and the border's order is not the player's: it stays
		// GameLogRanking's
		public GameLogMarkerKind? BleedKind => this.TopBleedSlot()?.Kind;

		// That effect's look as the profile sets it, which the glow window draws; null for none
		public BleedLook? ShownBleedLook
		{
			get
			{
				MarkerSlot? top = this.TopBleedSlot();
				return top.HasValue ? this._markerStyle.BleedLooks.Of(top.Value.Kind) : null;
			}
		}

		private MarkerSlot? TopBleedSlot()
		{
			MarkerSlot[] slots = this._markerSlots;
			if (!this._markerStyle.StatusBleed || (slots.Length == 0))
			{
				return null;
			}

			// A marker past its end is no bleed even before the refresh drops it, so the two end together. The kinds with a bleed are the
			// order's seven (BleedLooks.Kinds), so every slot that has one has a place in it
			DateTime now = this.Clock();
			IReadOnlyList<GameLogMarkerKind> order = this._markerStyle.EffectOrder;
			MarkerSlot? best = null;
			int bestPlace = int.MaxValue;
			foreach (MarkerSlot slot in slots)
			{
				if ((slot.End <= now) || !MarkerIcon.BleedColour(slot.Kind).HasValue)
				{
					continue;
				}

				int place = ThumbnailOverlay.PlaceIn(order, slot.Kind);
				if (place < bestPlace)
				{
					best = slot;
					bestPlace = place;
				}
			}

			return best;
		}

		private static int PlaceIn(IReadOnlyList<GameLogMarkerKind> order, GameLogMarkerKind kind)
		{
			for (int i = 0; i < order.Count; i++)
			{
				if (order[i] == kind)
				{
					return i;
				}
			}

			return int.MaxValue;
		}
	}
}
