using EveOPreview.Services;
using EveOPreview.Services.Implementation;
using System;

namespace EveOPreview.View
{
	// The colour bleed over the preview (status-effects design 3.2): the colour of the top status effect on the client, in that effect's own
	// reach, strength and colour (MarkerStyle.BleedLooks), under the labels, the system name and the icon row. The overlay chooses it and
	// paints none of it by design: the preview's own glow window shows it, a smooth glow under this window (BleedGlowWindow,
	// ThumbnailView.Glow.cs), which a colour-keyed window could only dither. Off (MarkerStyle.StatusBleed): nothing is looked at or shown
	public partial class ThumbnailOverlay
	{
		// The status effect whose colour tints the preview now, null for none (the bleed is off, no effect is on, or only an outgoing
		// neutralizer or nosferatu is). The ranking is the icon row's (GameLogRanking), and of two of one rank the newest wins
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

			// A marker past its end is no bleed even before the refresh drops it, so the two end together
			DateTime now = this.Clock();
			MarkerSlot? best = null;
			foreach (MarkerSlot slot in slots)
			{
				if ((slot.End > now) && MarkerIcon.BleedColour(slot.Kind).HasValue && (!best.HasValue || ThumbnailOverlay.BleedBeats(slot, best.Value)))
				{
					best = slot;
				}
			}

			return best;
		}

		// The better rank first, then the newer line (the later start of the timer), then the kind's place in the enum, so the choice is
		// stable
		private static bool BleedBeats(MarkerSlot slot, MarkerSlot other)
		{
			int rank = GameLogRanking.OfMarker(slot.Kind);
			int otherRank = GameLogRanking.OfMarker(other.Kind);
			if (rank != otherRank)
			{
				return rank < otherRank;
			}

			DateTime start = slot.End - slot.Life;
			DateTime otherStart = other.End - other.Life;
			if (start != otherStart)
			{
				return start > otherStart;
			}

			return slot.Kind < other.Kind;
		}
	}
}
