using System.Drawing;

namespace EveOPreview.View
{
	// The status-effect bleed's own window (BleedGlowWindow), one per preview while a bleed is shown on it. It follows the overlay's
	// own code for each part of its life:
	// - made and placed at each refresh right after the overlay was (Refresh, after RefreshOverlay): over the overlay's bounds as
	//   RefreshOverlay set them, which are the preview's client area on the screen, so it moves and sizes with the overlay;
	// - shown right under the overlay (ShowGlow), owned by the preview as the overlay is, topmost when the overlay is (IsTopMost at its
	//   creation, then SetTopMost, RaiseUnderPointer and RetryTopMost move it between the preview and the overlay);
	// - closed where the overlay is hidden or closed (Hide, Close, Dispose, and HideOverlayWhenUnneeded through the next RefreshGlow), and
	//   as soon as no bleed is shown: the bleed's switch off, its effect over, or the overlay window not up. With the bleed off it never exists
	public abstract partial class ThumbnailView
	{
		private BleedGlowWindow _glow;

		// Test seam: the glow window now, null while none is shown
		internal BleedGlowWindow Glow => this._glow;

		// The one timer of the glow's pulse for all previews (BleedGlowPulse.Shared); a test gives its view one of its own
		internal BleedGlowPulse GlowPulse { get; set; } = BleedGlowPulse.Shared;

		// The glow as the overlay's top status effect, the overlay's place and opacity and the profile's pulse setting give it, or none
		private void RefreshGlow()
		{
			BleedLook? look = this._overlay.ShownBleedLook;
			Rectangle bounds = this._overlay.Bounds;
			if (!look.HasValue || !this._isOverlayVisible || !this._overlay.Visible || !this.Visible || (bounds.Width <= 0) || (bounds.Height <= 0))
			{
				this.CloseGlow();
				return;
			}

			bool made = this._glow == null;
			if (made)
			{
				this._glow = new BleedGlowWindow(this, this.GlowPulse) { IsTopMost = this._windowTopMost };
			}

			this._glow.Apply(bounds, look.Value, this._config.GameLogStatusBleedPulse, this._overlay.Opacity);
			if (made)
			{
				this.ShowGlow(this._glow);
			}
		}

		// Test seam: puts a new glow window on the screen right under the overlay. The unit tests' views keep it off the screen, as a test
		// shows nothing
		protected virtual void ShowGlow(BleedGlowWindow glow)
		{
			glow.ShowUnder(this._overlay.Handle);
		}

		private void CloseGlow()
		{
			BleedGlowWindow glow = this._glow;
			if (glow == null)
			{
				return;
			}

			this._glow = null;
			glow.Close();
			glow.Dispose();
		}

		// The glow's band follows the overlay's: the preview moves it between its own move and the overlay's, so it stays between the two
		private void SetGlowTopMost(bool topMost)
		{
			if (this._glow == null)
			{
				return;
			}

			this._glow.IsTopMost = topMost;
			ThumbnailView.SetTopMostAction(this._glow, topMost);
		}
	}
}
