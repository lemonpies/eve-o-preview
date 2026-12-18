using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.View.Windowless;

namespace EveOPreview.View
{
	// The setup wizard's Characters page screen shows this window's drawn Characters page, not a copy of it: the page's canvas goes to the
	// screen while it is shown and comes back when the screen is left or the wizard closes, as the Overlay screen takes the Previews page
	// (MainForm.OverlayLend.cs). Every control is wired as it is here, so a character added, labelled or given a key in the wizard is the
	// settings window's, by the same code; the page's dialogs opened from the wizard stand over the wizard
	public partial class MainForm
	{
		// The wizard the page is lent to and the panel of its screen the canvas is in, or null while it is here
		private WizardForm _charactersLentTo;
		private Panel _charactersLentHost;

		// The page's canvas is in the wizard now
		internal bool CharactersPageLent => this._charactersLentTo != null;

		// The wizard's screen is shown: the canvas goes into its host with the rows as they are now. false: the page is lent already, or there is
		// no page
		private bool LendCharactersPage(WizardForm wizard, Panel host)
		{
			if ((this._charactersLentTo != null) || (wizard == null) || (host == null) || (this.CharactersView == null))
			{
				return false;
			}

			this._charactersLentTo = wizard;
			this._charactersLentHost = host;
			this.Controls.Remove(this._charactersCanvas);
			host.Controls.Add(this._charactersCanvas);
			this._charactersCanvas.Visible = true;
			this.CharactersRefreshRequested?.Invoke();
			this.ShowCharactersPage();
			return true;
		}

		// The wizard's screen is left or the wizard closes: the canvas comes back here, and the window shows the item it shows
		private void ReturnCharactersPage()
		{
			if (this._charactersLentTo == null)
			{
				return;
			}

			this._charactersLentTo = null;
			this._charactersCanvas.Parent?.Controls.Remove(this._charactersCanvas);
			this.Controls.Add(this._charactersCanvas);
			this._charactersLentHost = null;
			this.ShowItemCanvas();
		}

		// What the page lacks on the wizard's screen: the size its window asks past the screen's (the wizard grows by it for this screen,
		// WizardForm.Layout.cs). Empty: nothing lacks, or the page is not lent
		private Size CharactersPageMissingSize()
		{
			Panel host = this._charactersLentHost;
			Canvas canvas = this._charactersCanvas;
			if ((host == null) || (canvas?.LayoutResult == null))
			{
				return Size.Empty;
			}

			Size needed = canvas.ToDevice(new RectangleF(PointF.Empty, canvas.LayoutResult.Size)).Size;
			return new Size(Math.Max(0, needed.Width - host.ClientSize.Width), Math.Max(0, needed.Height - host.ClientSize.Height));
		}
	}
}
