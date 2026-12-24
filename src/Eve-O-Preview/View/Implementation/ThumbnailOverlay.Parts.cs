using EveOPreview.Configuration;
using System;

namespace EveOPreview.View
{
	// What the overlay paints, worked out in one place so the paint and the tests agree
	public partial class ThumbnailOverlay
	{
		[Flags]
		public enum PaintedParts
		{
			None = 0,
			FakeBackground = 1,
			SystemName = 2,
			ClientLabel = 4,
			Border = 8,
			OverlayLabel = 128,
			Markers = 256,
			IskCounter = 512,
			Bleed = 1024,
			DamageMeter = 2048,
			WormholeClass = 4096
		}

		// each component of the Previews page follows its own switch. The Status markers switch (GameLogEnabled) owns the icon row's game log
		// symbols, the bleeds and the ISK counter: off, none is painted, whatever the game log handed (nor does the hub read any status then);
		// the cycle group mark, the row's one other symbol, is painted all the same. The character name
		// (EnableOverlayLabel), the system name, its wormhole class, the custom label and the DPS meter are the view's to give
		private bool _statusEvents = true;

		public void ShowStatusEvents(bool on)
		{
			if (this._statusEvents == on)
			{
				return;
			}

			this._statusEvents = on;
			// the game log's markers join the row or leave it at once, with no linger (the cycle group mark stays), and so does an ending bleed
			this._endingBleed = null;
			this.TakeSlots(new MarkerSlot[0]);
			this.SetMarkersAgain(this._markerStyle);
			this.PaintVersion++;
		}

		// The cycle group mark is a symbol of the status markers' row but has no switch of Status markers' to follow: it is there whenever the
		// preview is left out of cycling, Status markers on or off (with it off the row holds this symbol alone)
		public bool ShowsCycleGroupIndicator => this._showCycleGroupIndicator;

		public PaintedParts GetPaintedParts()
		{
			PaintedParts parts = PaintedParts.None;
			if (this.ClientLabel.Text != string.Empty)
			{
				parts |= PaintedParts.ClientLabel;
			}

			if (this._showBorder)
			{
				parts |= PaintedParts.Border;
			}

			if (this._showFakeBackground) parts |= PaintedParts.FakeBackground;
			if (this.SystemNameLabel.Text != string.Empty) parts |= PaintedParts.SystemName;
			if (this.WormholeClassLabel.Text != string.Empty) parts |= PaintedParts.WormholeClass;
			if (this._markerSlots.Length > 0) parts |= PaintedParts.Markers;
			// The bleed is shown by the preview's glow window, not by this paint; it is a part of what the preview shows all the same
			if (this.TopBleedSlot().HasValue) parts |= PaintedParts.Bleed;
			if (this._statusEvents && (this._iskText.Length > 0)) parts |= PaintedParts.IskCounter;
			if (this.HasDamageText) parts |= PaintedParts.DamageMeter;
			if (this._showOverlayText) parts |= PaintedParts.OverlayLabel;
			return parts;
		}
	}
}