using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless;

namespace EveOPreview.View
{
	// The setup wizard's Overlay screen shows this window's Previews page, not a copy of it: the drawn page's two tab canvases go to the
	// screen while it is shown and come back when the screen is left or the wizard closes, so every control is wired as it is here and the
	// wizard sets nothing the page does not set. The page's dialogs and its Dummy preview go with it: opened from the wizard they stand over
	// or beside the wizard (this window is disabled under the modal wizard), and an open Dummy closes when the page leaves or comes back
	public partial class MainForm
	{
		// The wizard the page is lent to and the panel of its screen the canvases are in, or null while it is here
		private WizardForm _overlayLentTo;
		private Panel _overlayLentHost;

		// The page's canvases are in the wizard now
		internal bool OverlayPageLent => this._overlayLentTo != null;

		private void WireWizardOverlay(WizardForm wizard)
		{
			wizard.OverlayPageShown = host => this.LendOverlayPage(wizard, host);
			wizard.OverlayPageLeft = this.ReturnOverlayPage;
			wizard.OverlayPageMissingSizeRequested = this.OverlayPageMissingSize;
		}

		// The wizard's screen is shown: the two tab canvases go into its host, the tab shown in front, with the profile's values. false: the
		// page is lent already, or there is no page
		private bool LendOverlayPage(WizardForm wizard, Panel host)
		{
			if ((this._overlayLentTo != null) || (wizard == null) || (host == null) || (this.PreviewsTabs == null))
			{
				return false;
			}

			this.CloseDummyPreviewWindow();
			this._overlayLentTo = wizard;
			this._overlayLentHost = host;
			this._previewsTabs.Owner = wizard;
			foreach (Canvas canvas in new[] { this._previewsSettingsCanvas, this._previewsMarkersCanvas })
			{
				this.Controls.Remove(canvas);
				host.Controls.Add(canvas);
			}

			this._previewsTabs.TabShown = tab => this.ShowLentTab();
			this.ShowLentTab();
			return true;
		}

		// While lent: the tab shown is the canvas in front on the wizard's screen
		private void ShowLentTab()
		{
			Canvas shown = this._previewsTabs.ShownCanvas;
			shown.Visible = true;
			foreach (Canvas left in new[] { this._previewsSettingsCanvas, this._previewsMarkersCanvas }.Where(canvas => canvas != shown))
			{
				left.Visible = false;
			}
		}

		// The wizard's screen is left or the wizard closes: the canvases come back here, and the window shows the item it shows
		private void ReturnOverlayPage()
		{
			if (this._overlayLentTo == null)
			{
				return;
			}

			this.CloseDummyPreviewWindow();
			this._overlayLentTo = null;
			foreach (Canvas canvas in new[] { this._previewsSettingsCanvas, this._previewsMarkersCanvas })
			{
				canvas.Parent?.Controls.Remove(canvas);
				this.Controls.Add(canvas);
			}

			this._overlayLentHost = null;
			this._previewsTabs.Owner = this;
			this._previewsTabs.TabShown = tab => this.ShowItemCanvas();
			this.ShowItemCanvas();
		}

		// What the page lacks on the wizard's screen: the size its tab's window asks past the screen's (the wizard grows by it for this screen,
		// WizardForm.OverlayPage.cs). Empty: nothing lacks, or the page is not lent
		private Size OverlayPageMissingSize()
		{
			Panel host = this._overlayLentHost;
			Canvas shown = this._previewsTabs?.ShownCanvas;
			if ((host == null) || (shown?.LayoutResult == null))
			{
				return Size.Empty;
			}

			Size needed = shown.ToDevice(new RectangleF(PointF.Empty, shown.LayoutResult.Size)).Size;
			return new Size(Math.Max(0, needed.Width - host.ClientSize.Width), Math.Max(0, needed.Height - host.ClientSize.Height));
		}
	}
}
