using System.Linq;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Layout;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// the About item shows the drawn page 08 (08-about.layout.json, view page), on a canvas of its own as the Intel item shows 05
	// (MainForm.IntelCanvas.cs): the record draws the whole window, the shell round its page, and SettingsShell.Around binds the shell's parts
	// in it. The page shows the program's version, platform and runtime (AboutValues.Running), Copy version info writes them to the clipboard
	// and the footer says how it went (D14, D15), and the GitHub link goes to the presenter (AboutLinkActivated, which hands it to OpenLink)
	public partial class MainForm
	{
		private Canvas _aboutCanvas;
		private SettingsShell _aboutShell;
		private AboutPage _aboutView;

		/// <summary>The About item's canvas: page 08's whole window (test seam).</summary>
		internal Canvas AboutCanvas => this._aboutCanvas;

		/// <summary>The drawn About page, built on the window's first show (M2); a test of a window never shown has it built here (test seam).</summary>
		internal AboutPage AboutView
		{
			get
			{
				this.EnsureShell();
				return this._aboutView;
			}
		}

		/// <summary>The shell round the About page: its footer lines (test seam).</summary>
		internal SettingsShell AboutShell
		{
			get
			{
				this.EnsureShell();
				return this._aboutShell;
			}
		}

		// Builds the page with the shell round it, as BuildIntelCanvas builds 05, in the window's language
		private void BuildAboutCanvas()
		{
			Canvas canvas = this._aboutCanvas;
			foreach (Element child in canvas.Root.Children.ToList())
			{
				canvas.Root.Remove(child);
			}

			canvas.Language = LocalizationExtensions.CurrentLanguage;
			ViewData view = AboutPage.Data.View("page");
			canvas.WideForm = FormBlend.WideFormOf(AboutPage.Data, view);
			this._aboutShell = SettingsShell.Around(canvas, view, texts =>
			{
				this._aboutView = AboutPage.Build(canvas, view, texts);
				return this._aboutView.Built;
			});
			this._aboutShell.PageChosen = this.MenuItemChosen;
			this._aboutShell.MinimizeRequested = this.ClickMinimizeButton;
			this._aboutShell.CloseRequested = this.ClickCloseButton;
			this.BindSearch(this._aboutShell);
			if (this._shownMenuItem >= 0)
			{
				this._aboutShell.ShowItem(this._shownMenuItem);
			}

			this._aboutShell.ShowFooter(this._footer.Line, this._footer.Time, this._footer.Profile);
			this._aboutView.VersionInfoCopied = this._aboutShell.ShowCopyLine;
			this._aboutView.OpenLinkRequested = url => this.AboutLinkActivated?.Invoke(url);
			this.ShowItemCanvas();
		}
	}
}
