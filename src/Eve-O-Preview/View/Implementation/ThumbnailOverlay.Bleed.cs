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

		// How far that bleed has faded, 0 (all of it) to 1: above 0 only for an ending one, by its kind's linger and fade (FadeOf), the times
		// of its symbol, and for one renewed while it ended, on its way back. The glow window's pulse goes on through all, as the symbol's does
		internal double BleedFade
		{
			get
			{
				MarkerSlot? top = this.TopBleedSlot();
				return top.HasValue ? this.BleedFadeOf(top.Value, this.Clock()) : 0.0;
			}
		}

		private double BleedFadeOf(MarkerSlot bleed, DateTime now)
		{
			double back = (bleed.Kind == this._returningBleed) ? this._bleedReturn.FadeAt(now) : 0.0;
			return bleed.IsEnding ? 1.0 - ((1.0 - back) * (1.0 - ThumbnailOverlay.FadeOf(bleed.Kind, bleed.EndedAt, now))) : back;
		}

		// Called at each step of the fade timer while a bleed ends or comes back, its last step included: the preview dims its glow window or closes it
		internal Action BleedFaded { get; set; }

		// The bleed that ends with a fade, only of the kinds that have the focus or the combat ending (HasFocusEnding, HasCombatEnding); every
		// other bleed ends at once, and so does this one when a live bleed of another kind takes its place
		private MarkerSlot? _endingBleed;

		// The bleed renewed while it ended, and its way back. Its own and not its slot's: the symbol fades also where another bleed hid this one
		private GameLogMarkerKind _returningBleed;
		private FadeReturn _bleedReturn;

		// None while the Status markers switch is off; the live bleed first, then the one that ends, while its Bleed box is ticked
		private MarkerSlot? TopBleedSlot()
		{
			if (!this._statusEvents)
			{
				return null;
			}

			DateTime now = this.Clock();
			MarkerSlot? live = this.LiveBleedSlot(now);
			if (live.HasValue || !this._endingBleed.HasValue)
			{
				return live;
			}

			MarkerSlot ending = this._endingBleed.Value;
			return ((now < ending.RemoveAt) && this._markerStyle.Looks.BleedOf(ending.Kind).HasValue) ? ending : (MarkerSlot?)null;
		}

		// After the slots changed: what becomes of the bleed they showed before
		private void EndBleed(MarkerSlot? before, DateTime now)
		{
			MarkerSlot? live = this.LiveBleedSlot(now);
			if (live.HasValue)
			{
				if (this._endingBleed.HasValue && (this._endingBleed.Value.Kind == live.Value.Kind))
				{
					this._bleedReturn = this.StartReturn(this.BleedFadeOf(this._endingBleed.Value, now), now);
					this._returningBleed = live.Value.Kind;
				}

				this._endingBleed = null;
			}
			else if (before.HasValue)
			{
				MarkerSlot ended = before.Value;
				this._endingBleed = (ThumbnailOverlay.HasFocusEnding(ended.Kind) || ThumbnailOverlay.HasCombatEnding(ended.Kind)) ? ended.AsEnding((ended.End <= now) ? ended.End : now) : (MarkerSlot?)null;
			}

			this.DropEndedBleed(now);
		}

		private void DropEndedBleed(DateTime now)
		{
			if (this._endingBleed.HasValue && (now >= this._endingBleed.Value.RemoveAt))
			{
				this._endingBleed = null;
			}
		}

		// A marker past its end is no live bleed even before the refresh drops it, so the two end together. With DateTime.MinValue: the
		// bleed of the slots as they are, those past their end too
		private MarkerSlot? LiveBleedSlot(DateTime now)
		{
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
