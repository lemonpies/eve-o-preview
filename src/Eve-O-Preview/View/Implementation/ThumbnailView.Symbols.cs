using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The status symbols' own window (MarkerSymbolWindow), one per preview while a symbol is shown on it. It follows the overlay's own code for
	// each part of its life, as the bleed's window does (ThumbnailView.Glow.cs):
	// - made, placed and drawn at each refresh right after the overlay was, as the game log hands its news (PaintGameLogNews), and at each step
	//   of a pulse or a fade (ThumbnailOverlay.SymbolsStepped): over the row's place on the overlay (ThumbnailOverlay.ShownSymbols);
	// - shown right over the overlay, topmost when the overlay is, and put back over it at each refresh: the manager's re-raise
	//   (ReapplyTopMost, at the switch back from another program) moves the preview and the overlay only, and the overlay is opaque where a
	//   label crosses the row, or everywhere on a fake preview (RaiseSymbolsOverOverlay);
	// - closed where the overlay is hidden or closed (Hide, Close, Dispose, and HideOverlayWhenUnneeded through the next refresh), and as soon
	//   as no symbol is shown
	public abstract partial class ThumbnailView
	{
		private MarkerSymbolWindow _symbols;

		// Test seam: the symbol window now, null while no symbol is shown
		internal MarkerSymbolWindow SymbolWindow => this._symbols;

		private void RefreshSymbols()
		{
			bool overlayShown = this._isOverlayVisible && this._overlay.Visible && this.Visible;
			SymbolRow row = overlayShown ? this._overlay.ShownSymbols() : null;
			if (row == null)
			{
				this.CloseSymbols();
				return;
			}

			if (this._symbols != null)
			{
				this._symbols.Apply(row, this._overlay.Location, this._overlay.Opacity);
				return;
			}

			this._symbols = new MarkerSymbolWindow(this) { IsTopMost = this._windowTopMost };
			this._symbols.Apply(row, this._overlay.Location, this._overlay.Opacity);
			this._overlay.SymbolsInOwnWindow = true;
			this.ShowSymbols(this._symbols);
		}

		// What the symbols lie right over: the overlay, or the glow while that lies over the overlay
		private Form BelowSymbols => (this._glowOverOverlay && (this._glow != null) && this._glow.IsHandleCreated) ? this._glow : this._overlay;

		// Test seam: puts a new symbol window on the screen. The unit tests' views keep it off the screen, as a test shows nothing
		protected virtual void ShowSymbols(MarkerSymbolWindow symbols)
		{
			symbols.ShowOver(this.BelowSymbols.Handle);
		}

		// Test seam: puts the symbols right over the window given, at each refresh
		internal static Action<MarkerSymbolWindow, Form> PlaceSymbolsOverAction = ThumbnailView.PlaceSymbolsOver;

		private static void PlaceSymbolsOver(MarkerSymbolWindow symbols, Form below)
		{
			if (symbols.IsHandleCreated && below.IsHandleCreated)
			{
				symbols.PlaceOver(below.Handle);
			}
		}

		// The topmost paths move the symbols after the overlay themselves (SetSymbolsTopMost); this is for the manager's re-raise, as
		// RaiseGlowOverOverlay is for a glow that lies over the overlay
		private void RaiseSymbolsOverOverlay()
		{
			if (this._symbols != null)
			{
				ThumbnailView.PlaceSymbolsOverAction(this._symbols, this.BelowSymbols);
			}
		}

		private void CloseSymbols()
		{
			MarkerSymbolWindow symbols = this._symbols;
			if (symbols == null)
			{
				return;
			}

			this._symbols = null;
			this._overlay.SymbolsInOwnWindow = false;
			symbols.Dispose();
		}

		// The symbols' band follows the overlay's: moved after it, so they stay over it
		private void SetSymbolsTopMost(bool topMost)
		{
			if (this._symbols == null)
			{
				return;
			}

			this._symbols.IsTopMost = topMost;
			ThumbnailView.SetTopMostAction(this._symbols, topMost);
		}
	}
}
