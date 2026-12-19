using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Overlay screen ("Currently there is a preview page for setup wizard but no overlay page"): the settings window's own Overlay page,
	// lent to the screen while it is shown and given back when it is left or the wizard closes (MainForm.OverlayLend.cs), as the Characters
	// page screen has the Characters page (WizardForm.CycleGroups.cs). So the Dummy preview with its drag into the cells, the status events
	// and effects with their glow and every setting of the page are there, by the page's own code, and the wizard sets nothing the page does
	// not. The wizard keeps a title and one line above the page. Where the page needs more room than the window has, the window grows for
	// this screen only and takes back its size when the screen is left
	public sealed partial class WizardForm
	{
		private Label _overlayIntroLabel;
		// Whether the page is in the host now (OverlayPageShown answered with one)
		private bool _overlayPageLent;
		// The window's client size before it grew for a lent page, this one or the Characters page (null: it has not grown), and the screen
		// it grew for, taken back when that screen is left, and whether it is being taken back now (GrowToScreen waits)
		private Size? _sizeBeforeLentPage;
		private WizardScreenId _grownForScreen;
		private bool _takingBackSize;

		// Where the lent page goes: the screen's last row, which takes the height the line above it leaves and scrolls the page past that
		public Panel OverlayPageHost { get; private set; }

		// The screen is shown: the window puts its Overlay page into the host and says whether it did (false: no page, a wizard without a
		// window). OverlayPageLeft: the screen is left or the wizard closes, the page goes back
		public Func<Panel, bool> OverlayPageShown { get; set; }
		public Action OverlayPageLeft { get; set; }
		// What the lent page lacks in the host as it is laid out now, in width and height (empty: nothing); the window grows by it
		public Func<Size> OverlayPageMissingSizeRequested { get; set; }

		private void BuildOverlayPageScreen()
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.OverlayPage, "OverlayPageScreen");
			this._overlayIntroLabel = this.NewWrappingLabel("OverlayPageIntroLabel");
			this.OverlayPageHost = new Panel { Name = "OverlayPageHost", Dock = DockStyle.Fill, Margin = new Padding(0), AutoScroll = true };

			WizardForm.AddRow(screen, this._overlayIntroLabel);
			WizardForm.AddRow(screen, this.OverlayPageHost, true);
		}

		// The screen is shown: the page comes in
		private void PrimeOverlayPage()
		{
			if (!this._overlayPageLent)
			{
				this._overlayPageLent = this.OverlayPageShown?.Invoke(this.OverlayPageHost) ?? false;
			}
		}

		// The page goes back to the settings window (the screen is left, or the wizard closes); nothing when it is not here
		private void ReturnOverlayPage()
		{
			if (!this._overlayPageLent)
			{
				return;
			}

			this._overlayPageLent = false;
			this.OverlayPageLeft?.Invoke();
		}

		// The screen a lent page grew the window for is left for another (the page went back before it, ReturnOverlayPage or
		// ReturnGroupsPage): the window takes back the size it had before it grew for the page. Once the other screen is shown, so a growth
		// for its own rows (GrowToScreen) measures that screen laid out
		private void TakeBackSizeBeforeLentPage()
		{
			if (!this._sizeBeforeLentPage.HasValue || (this.CurrentScreen == this._grownForScreen))
			{
				return;
			}

			Size size = this._sizeBeforeLentPage.Value;
			this._sizeBeforeLentPage = null;
			// The rows are docked at the smaller size first, with GrowToScreen held: it runs before the docking in OnLayout, so it would
			// measure the screen still laid out at the grown size, whose last row takes the height the window had, and grow the window back.
			// Then the layout again, where it measures the screen as it is laid out now
			this._takingBackSize = true;
			try
			{
				this.ClientSize = size;
				this.PerformLayout();
			}
			finally
			{
				this._takingBackSize = false;
			}

			this.PerformLayout();
		}

		// The window grows by what the lent page lacks, measured after the window's own layout placed the host (WizardForm.Layout.cs's
		// OnLayout): wider where the page's table does not fit after every wrap it takes, taller where its rows ask more than the host has.
		// Once it is shown only, never past the work area; the screen scrolls the page for what is left. true: it grew
		private bool GrowToOverlayPage()
		{
			if (!this.IsHandleCreated || !this._overlayPageLent || (this.CurrentScreen != WizardScreenId.OverlayPage))
			{
				return false;
			}

			return this.GrowByLentPage(this.OverlayPageMissingSizeRequested?.Invoke() ?? Size.Empty);
		}

		// The window grows by what a lent page lacks (the Overlay page here, the Characters page in WizardForm.Layout.cs), never past the
		// work area, and keeps the size it had before for when the screen is left (TakeBackSizeBeforeLentPage). true: it grew
		private bool GrowByLentPage(Size missing)
		{
			Rectangle workArea = System.Windows.Forms.Screen.FromControl(this).WorkingArea;
			int width = missing.Width;
			int height = missing.Height;
			if ((workArea.Width > 0) && (workArea.Height > 0))
			{
				width = Math.Min(width, workArea.Width - this.Width);
				height = Math.Min(height, workArea.Height - this.Height);
			}

			width = Math.Max(0, width);
			height = Math.Max(0, height);
			if ((width == 0) && (height == 0))
			{
				return false;
			}

			if (!this._sizeBeforeLentPage.HasValue)
			{
				this._sizeBeforeLentPage = this.ClientSize;
				this._grownForScreen = this.CurrentScreen;
			}

			this.ClientSize = new Size(this.ClientSize.Width + width, this.ClientSize.Height + height);
			if ((workArea.Width > 0) && (this.Right > workArea.Right))
			{
				this.Left = Math.Max(workArea.Left, workArea.Right - this.Width);
			}

			if ((workArea.Height > 0) && (this.Bottom > workArea.Bottom))
			{
				this.Top = Math.Max(workArea.Top, workArea.Bottom - this.Height);
			}

			return true;
		}

		private void RefreshOverlayPageTexts()
		{
			this._overlayIntroLabel.Text = WizardForm.WizardText("OverlayPageIntro",
				"This is the Overlay page of the settings window, where you find it again later. Open the dummy preview and drag a component to another cell to move it.");
		}
	}
}
