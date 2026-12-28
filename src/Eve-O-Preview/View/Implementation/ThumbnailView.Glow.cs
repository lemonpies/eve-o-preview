using EveOPreview.Services.Interop;
using System;
using System.Drawing;

namespace EveOPreview.View
{
	// The status-effect bleed's own window (BleedGlowWindow), one per preview while a bleed is shown on it. It follows the overlay's
	// own code for each part of its life:
	// - made and placed at each refresh right after the overlay was (Refresh, after RefreshOverlay): over the overlay's bounds as
	//   RefreshOverlay set them, which are the preview's client area on the screen, so it moves and sizes with the overlay;
	// - shown right under the overlay (ShowGlow; over it on a fake preview, whose opaque fill would hide it), owned by the preview as the overlay is, topmost when the overlay is (IsTopMost at its
	//   creation, then SetTopMost, ReapplyTopMost and RetryTopMost move it between the preview and the overlay);
	// - closed where the overlay is hidden or closed (Hide, Close, Dispose, and HideOverlayWhenUnneeded through the next RefreshGlow), and
	//   as soon as no bleed is shown: the bleed's switch off, its effect over, or the overlay window not up. With the bleed off it never exists.
	//   The bleed of a status that waited for its client dims first, step by step (FadeGlow, ThumbnailOverlay.BleedFade)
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
			// A status past its end that no step or refresh has dropped yet gives no bleed: its fade starts here, or a text of the game log
			// painted just then would close the glow, and the next refresh would make a dimmer one
			this._overlay.DropEndedMarkers();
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

			this._glow.Apply(bounds, look.Value, this._config.GameLogStatusBleedPulse, this.GlowOpacity());
			if (made)
			{
				this._glowOverOverlay = this.IsPreventPreviews();
				this.ShowGlow(this._glow);
			}
			else if (this._glowOverOverlay != this.IsPreventPreviews())
			{
				// The fake preview was switched on or off with the glow up: it changes sides of the overlay
				this._glowOverOverlay = !this._glowOverOverlay;
				this.RestackGlow();
			}
			else
			{
				this.RaiseGlowOverOverlay();
			}
		}

		private double GlowOpacity()
		{
			return this._overlay.Opacity * (1.0 - this._overlay.BleedFade);
		}

		// Each step of the overlay's fade timer while a bleed ends: the glow dims, and goes with the last step, not at the next refresh
		private void FadeGlow()
		{
			if (!this._overlay.ShownBleedLook.HasValue)
			{
				this.CloseGlow();
				return;
			}

			this._glow?.Fade(this.GlowOpacity());
		}

		// The fake preview's opaque fill is the overlay's (ThumbnailOverlay.ShowFakeBackground), so under the overlay the glow would be
		// hidden by it. With a fake preview the glow lies over the overlay: it is click-through and see-through, so the labels are only tinted
		private bool _glowOverOverlay;

		internal bool GlowOverOverlay => this._glowOverOverlay;

		// Test seam: puts a new glow window on the screen right under the overlay (over it for a fake preview). The unit tests' views keep
		// it off the screen, as a test shows nothing
		protected virtual void ShowGlow(BleedGlowWindow glow)
		{
			glow.ShowUnder(this._overlay.Handle, this._glowOverOverlay);
		}

		// Puts an open glow on its side of the overlay again: over it at the top of its band, or right under it
		private void RestackGlow()
		{
			if (this._glow == null)
			{
				return;
			}

			if (this._glowOverOverlay)
			{
				this.RaiseGlowOverOverlay();
			}
			else if (this._glow.IsHandleCreated && this._overlay.IsHandleCreated)
			{
				User32NativeMethods.PlaceGlowUnder(this._glow.Handle, this._overlay.Handle);
			}
		}

		// Test seam: puts the glow right over the overlay, as the view does at its creation, after each re-raise of the overlay (the
		// topmost paths) and at each refresh while the preview is a fake one
		internal static Action<BleedGlowWindow, ThumbnailOverlay> PlaceOverAction = ThumbnailView.PlaceGlowOverOverlay;

		private static void PlaceGlowOverOverlay(BleedGlowWindow glow, ThumbnailOverlay overlay)
		{
			if (glow.IsHandleCreated && overlay.IsHandleCreated)
			{
				glow.PlaceOver(overlay.Handle);
			}
		}

		// A glow over the overlay is put back over it whenever the overlay was raised by the topmost paths, and at each refresh
		private void RaiseGlowOverOverlay()
		{
			if ((this._glow != null) && this._glowOverOverlay)
			{
				ThumbnailView.PlaceOverAction(this._glow, this._overlay);
			}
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
