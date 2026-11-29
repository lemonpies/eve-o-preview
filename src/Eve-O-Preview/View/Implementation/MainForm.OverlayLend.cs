using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// ("we need to add an overlay page for setup wizard"): the setup wizard's Overlay screen shows this window's Overlay page, not a copy of
	// it, lent the way the window lends the Characters page (MainForm.CharactersLend.cs; what both do alike is in MainForm.PageLend.cs). Its
	// content (the components table with the Dummy preview's button, the lists of the status events and effects with their glow, the logs
	// location) goes to the screen while it is shown and comes back when the screen is left or the wizard closes, so every control is wired
	// as it is here and the wizard sets nothing the page does not set. While it is lent, the page in this window holds a line that says where
	// it is. The Dummy preview window goes with the page: it closes when the page leaves or comes back, and opened from the wizard it stands
	// beside the wizard and belongs to it (this window is disabled under the modal wizard)
	public partial class MainForm
	{
		// The page's content, wherever it is (found by InitOverlayPage)
		private Panel _overlaySettingsPanel;
		// The wizard the page is lent to and the panel of its screen the content is in, or null while it is here
		private WizardForm _overlayLentTo;
		private Panel _overlayLentHost;
		private Label _overlayLentLabel;

		// The page's content is in the wizard now
		internal bool OverlayPageLent => this._overlayLentTo != null;

		// The page, the line it holds while its content is in the wizard, and the content (test seam: the page is the designer's private field)
		internal UserControl OverlayTabPageControl => this.OverlayTabPage;
		internal Label OverlayLentLabel => this._overlayLentLabel;
		internal Panel OverlayPageContent => this._overlaySettingsPanel;

		// The window the Dummy preview window belongs to and stands beside: the wizard while the page is lent to it, else this window
		internal Form DummyPreviewOwner => (Form)this._overlayLentTo ?? this;

		private void WireWizardOverlay(WizardForm wizard)
		{
			wizard.OverlayPageShown = host => this.LendOverlayPage(wizard, host);
			wizard.OverlayPageLeft = this.ReturnOverlayPage;
			wizard.OverlayPageMissingSizeRequested = this.OverlayPageMissingSize;
		}

		// The wizard's screen is shown: the page's content goes into its host, built and styled as this window would show it, with the
		// profile's values (the presenter pushes them when the page is built). false: it is lent already, or there is no page
		private bool LendOverlayPage(WizardForm wizard, Panel host)
		{
			if ((this._overlayLentTo != null) || (wizard == null) || (host == null))
			{
				return false;
			}

			this.EnsurePageBuilt(MainForm.OverlayPage);
			this.EnsurePageStyled(this.OverlayTabPage);
			Panel content = this._overlaySettingsPanel;
			if (content == null)
			{
				return false;
			}

			// A Dummy preview window opened here before the wizard belongs to this window, which the modal wizard disables: it closes, and the
			// page's button opens it again beside the wizard
			this.CloseDummyPreviewWindow();
			this._overlayLentTo = wizard;
			this._overlayLentHost = host;
			// The content takes the font it has here: in the wizard it would take the wizard's, and its table was measured in this one
			Font font = this.OverlayTabPage.Font;
			this._overlayLentLabel = MainForm.BuildLentLabel("OverlayLentLabel",
				MainForm.GameLogText("LentToWizardLabel", "This page is open in the setup wizard, on its Overlay step. It comes back here when you leave that step."));
			MainForm.SwapPageContent(this.OverlayTabPage, content, this._overlayLentLabel);

			// Placed, not docked: the screen scrolls it where its rows ask more height than the screen has, and it is as wide as the screen
			// beside the scroll bar then (FitLentOverlayPage)
			content.Dock = DockStyle.None;
			content.Location = Point.Empty;
			content.Font = font;
			host.Controls.Add(content);
			this.MoveOverlayToolTips(FormToolTips.For(wizard));
			host.Resize += this.LentOverlayHostResized;
			this.FitLentOverlayPage();
			return true;
		}

		// The wizard's screen is left or the wizard closes: the content comes back here, docked as it was, and the page lays it out again
		// when it is in front
		private void ReturnOverlayPage()
		{
			if (this._overlayLentTo == null)
			{
				return;
			}

			this.CloseDummyPreviewWindow();
			this._overlayLentTo = null;
			this._overlayLentHost.Resize -= this.LentOverlayHostResized;
			this._overlayLentHost.AutoScrollMinSize = Size.Empty;
			this._overlayLentHost = null;
			Panel content = this._overlaySettingsPanel;
			this.MoveOverlayToolTips(FormToolTips.For(this));
			content.Parent?.Controls.Remove(content);
			content.ResetFont();
			content.Dock = DockStyle.Fill;
			MainForm.SwapPageContent(this.OverlayTabPage, this._overlayLentLabel, content);
			this._overlayLentLabel?.Dispose();
			this._overlayLentLabel = null;
			if (this.CurrentPage == this.OverlayTabPage)
			{
				this.UpdatePageHostLayout();
			}
		}

		private void LentOverlayHostResized(object sender, EventArgs e)
		{
			this.FitLentOverlayPage();
		}

		// The content as wide as the wizard's screen and laid out at that width as the page lays itself out (UpdateOverlayLayout, which
		// makes it as high as its rows ask, FitLentOverlayPanel); where that is higher than the screen, again at the width beside the
		// vertical scroll bar. The host's own size is read, never its client size, which the scroll bar changes
		private void FitLentOverlayPage()
		{
			Panel host = this._overlayLentHost;
			Panel content = this._overlaySettingsPanel;
			if ((host == null) || (content == null) || (host.Width <= 0) || (host.Height <= 0))
			{
				return;
			}

			this.SetLentOverlayWidth(host.Width);
			this.UpdateOverlayLayout();
			if (content.Height > host.Height)
			{
				this.SetLentOverlayWidth(host.Width - SystemInformation.VerticalScrollBarWidth);
				this.UpdateOverlayLayout();
			}
		}

		private void SetLentOverlayWidth(int width)
		{
			Panel content = this._overlaySettingsPanel;
			width = Math.Max(1, width);
			if (content.Width != width)
			{
				content.Width = width;
			}
		}

		// While lent (UpdateOverlayLayout): the content is as high as its rows ask, without the page's padding, which it has not in the wizard;
		// the screen scrolls it from there
		private void FitLentOverlayPanel(Panel content)
		{
			int height = Math.Max(1, this.OverlayPageAsk(content) - this.OverlayTabPage.Padding.Vertical);
			if (content.Height != height)
			{
				content.Height = height;
			}

			Size scroll = new Size(0, height);
			if ((this._overlayLentHost != null) && (this._overlayLentHost.AutoScrollMinSize != scroll))
			{
				this._overlayLentHost.AutoScrollMinSize = scroll;
			}
		}

		// The height the page's rows are weighed against while it is lent (FitComponentsTable): the wizard's screen, with the page's padding
		// that OverlayPageAsk counts. null: the page is here
		private int? OverlayLentHostHeight()
		{
			if (this._overlayLentHost == null)
			{
				return null;
			}

			return this._overlayLentHost.Height + this.OverlayTabPage.Padding.Vertical;
		}

		// What the content lacks on the wizard's screen as it is laid out now: the width its two tables ask past the screen's after every wrap
		// the page takes, and the height its rows ask past the screen's (the wizard grows by it for this screen, WizardForm.OverlayPage.cs).
		// Empty: nothing lacks, or the page is not lent
		private Size OverlayPageMissingSize()
		{
			Panel host = this._overlayLentHost;
			Panel content = this._overlaySettingsPanel;
			if ((host == null) || (content == null) || (this.OverlayComponentsTable == null) || (this.OverlayListsTable == null))
			{
				return Size.Empty;
			}

			this.FitLentOverlayPage();
			int needed = content.Padding.Horizontal + Math.Max(
				this.OverlayComponentsTable.GetPreferredSize(Size.Empty).Width + this.OverlayComponentsTable.Margin.Horizontal,
				this.OverlayListsTable.GetPreferredSize(Size.Empty).Width + this.OverlayListsTable.Margin.Horizontal);
			return new Size(Math.Max(0, needed - content.ClientSize.Width), Math.Max(0, content.Height - host.Height));
		}

		// The page's tooltips go with it, as the Characters page's do (MoveCharactersToolTips): the tips set while it is lent go to the
		// ToolTip it holds (_overlayToolTip: SetOverlayTip, the font buttons' tips)
		private void MoveOverlayToolTips(ToolTip to)
		{
			MainForm.MoveToolTips(this._overlaySettingsPanel, this._overlayToolTip ?? FormToolTips.For(this), to);
			this._overlayToolTip = to;
		}
	}
}
