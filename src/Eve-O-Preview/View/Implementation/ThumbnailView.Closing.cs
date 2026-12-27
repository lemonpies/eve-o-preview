using System.Windows.Forms;

namespace EveOPreview.View
{
	// A preview closes only when EVE-O closes it (or Windows or the application ends): one closed from outside was disposed while the
	// manager still listed it, and the next refresh ended EVE-O
	public abstract partial class ThumbnailView
	{
		// Set by EVE-O's own Close, which WinForms reports as UserClosing, as it does the title bar's
		private bool _isClosingByApp;

		public new virtual void Close()
		{
			this.SuppressResizeEvent();
			this.ZoomOut();
			this.DropThumbnail();

			this.IsActive = false;
			this.StopFlash();
			this.CloseGlow();
			this.CloseSymbols();
			this._overlay.Close();
			this._isClosingByApp = true;
			base.Close();
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			if (!this._isClosingByApp && ThumbnailOverlay.IsOutsideClose(e.CloseReason))
			{
				e.Cancel = true;
			}

			base.OnFormClosing(e);
		}
	}
}
