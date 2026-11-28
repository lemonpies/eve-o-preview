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
			Alert = 16,
			CycleGroup = 32,
			OverlayLabel = 128,
			Markers = 256,
			IskCounter = 512,
			Bleed = 1024
		}

		// each component of the Overlay page follows its own switch. The Status events switch (GameLogEnabled) owns the icon row, the
		// alert border and the ISK counter: off, none of them is painted, whatever the game log handed. The status effects' icons are
		// on that row too, so with Status events off an effect shows as its bleed alone (MarkerStyle.StatusBleed, the Status effects
		// switch). The character name (EnableOverlayLabel), the system name and the custom label are the view's to give
		private bool _statusEvents = true;

		public bool ShowsStatusEvents => this._statusEvents;

		public void ShowStatusEvents(bool on)
		{
			if (this._statusEvents == on)
			{
				return;
			}

			this._statusEvents = on;
			this.PaintVersion++;
		}

		// The cycle group mark has no switch of its own: it is painted whenever the preview is left out of cycling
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
			if (this._statusEvents && this._markerBorderOn) parts |= PaintedParts.Alert;
			if (this._statusEvents && (this._markerSlots.Length > 0)) parts |= PaintedParts.Markers;
			// The bleed is shown by the preview's glow window, not by this paint; it is a part of what the preview shows all the same
			if (this.TopBleedSlot().HasValue) parts |= PaintedParts.Bleed;
			if (this._statusEvents && (this._iskText.Length > 0)) parts |= PaintedParts.IskCounter;
			if (this._showCycleGroupIndicator) parts |= PaintedParts.CycleGroup;
			if (this._showOverlayText) parts |= PaintedParts.OverlayLabel;
			return parts;
		}
	}
}