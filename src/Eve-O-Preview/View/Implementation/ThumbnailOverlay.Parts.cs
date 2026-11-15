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
			Aggression = 64,
			OverlayLabel = 128,
			Markers = 256,
			IskCounter = 512,
			Bleed = 1024
		}

		// The overlay switch is off: the overlay window exists only to show the preview's label and the active client's
		// highlight border ("Highlight active client" works with names off too), so nothing else it was given (alert,
		// aggression, cycle group, system name, game log markers and their border, ISK counter) is painted
		private bool _labelOnly;

		public bool IsLabelOnly => this._labelOnly;

		public void SetLabelOnly(bool labelOnly)
		{
			if (this._labelOnly == labelOnly)
			{
				return;
			}

			this._labelOnly = labelOnly;
			this.PaintVersion++;
		}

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

			if (this._labelOnly)
			{
				return parts;
			}

			if (this._showFakeBackground) parts |= PaintedParts.FakeBackground;
			if (this.SystemNameLabel.Text != string.Empty) parts |= PaintedParts.SystemName;
			if (this._showAlert || this._markerBorderOn) parts |= PaintedParts.Alert;
			if (this._markerSlots.Length > 0) parts |= PaintedParts.Markers;
			if (this.TopBleedSlot().HasValue) parts |= PaintedParts.Bleed;
			if (this._iskText.Length > 0) parts |= PaintedParts.IskCounter;
			if (this._showCycleGroupIndicator) parts |= PaintedParts.CycleGroup;
			if (this._showAggression) parts |= PaintedParts.Aggression;
			if (this._showOverlayText) parts |= PaintedParts.OverlayLabel;
			return parts;
		}
	}
}