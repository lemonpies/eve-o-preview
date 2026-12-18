using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// the settings window's shell is one windowless canvas built from its recorded data (shell-top-bar-search.html, README sections 5 and 6,
	// SettingsShell): the top bar (the original icon, the title, the search, minimize and close), the side menu's 8 drawn items, the footer, and
	// the borderless window's move by its background. Each item hosts its old pages in the page host panel laid over the shell's 802 x 498 host
	// (SettingsShell.HostedBy, the transition rule of README section 6); Cycle groups shows an empty page until it is rebuilt. Profiles shows the
	// drawn page 06 on a canvas of its own (MainForm.ProfilesPage.cs): 06's record draws the whole window, the shell round its page. The window's
	// size is the shell's for its language (window-sizes.tsv), its default and its minimum (README section 3). The shell is built, and its data
	// read, on the window's first show (M2); the page host is placed before that, from the shell's host insets, so the old pages are laid out in
	// their place from the start (lesson E-r9-8)
	public partial class MainForm
	{
		private Canvas _shellCanvas;
		private SettingsShell _shell;
		// The old page stood under the hosted one (the Overlay page under the Previews page on the Previews item), or null
		private UserControl _companionPage;
		// The page the window shows: an index in _pages, or -1 for none (an item that hosts no page yet)
		private int _selectedPage = -1;
		// The side-menu item the window shows (-1: none yet)
		private int _shownMenuItem = -1;
		// The scale ScaleControl gave the window (and its old pages) since it was made: the window's DPI over 96 (1.5 at 150 %)
		private float _windowScale = 1f;
		// The footer's line the presenter gave last, for the shell built later (M2) or again (a language change)
		private (FooterLine Line, DateTime Time, string Profile) _footer;

		/// <summary>The settings window's canvas: the shell round the page host.</summary>
		public Canvas ShellCanvas => this._shellCanvas;

		/// <summary>
		/// The settings window's shell (its side menu, its buttons, the footer). The window builds it on its first show (M2); a test of a window
		/// never shown has it built here (test seam)
		/// </summary>
		public SettingsShell Shell
		{
			get
			{
				this.EnsureShell();
				return this._shell;
			}
		}

		/// <summary>The side-menu item the window shows (-1: none yet).</summary>
		public int ShownMenuItem => this._shownMenuItem;

		// The canvas, made with the window: empty until the first show. The window takes the language's size and the page host its place now
		private void InitWindowlessShell()
		{
			this._shellCanvas = this.NewWindowCanvas("ShellCanvas");
			this._generalCanvas = this.NewWindowCanvas("GeneralCanvas");
			this._generalCanvas.Visible = false;
			this._profilesCanvas = this.NewWindowCanvas("ProfilesCanvas");
			this._profilesCanvas.Visible = false;
			this._intelCanvas = this.NewWindowCanvas("IntelCanvas");
			this._intelCanvas.Visible = false;
			// Subscribed once with the canvas: a language change builds the page again on it (MainForm.IntelCanvas.cs)
			this._intelCanvas.LayoutDone += (sender, e) => this.IntelCanvasLaidOut();
			this._cycleGroupsCanvas = this.NewWindowCanvas("CycleGroupsCanvas");
			this._cycleGroupsCanvas.Visible = false;
			this._aboutCanvas = this.NewWindowCanvas("AboutCanvas");
			this._aboutCanvas.Visible = false;
			this.InitPreviewsCanvases();
			// The Intel page's spawn slots move on the screen with the window (05 D13, D26)
			this.Move += (sender, e) => this.TellIntelSlots();
			this.CloseSearchWhenHidden();
			this.SizeWindowForShell();
		}

		// A canvas that fills the window and draws a record's whole window (the shell's, or a rebuilt page's with the shell round it)
		private Canvas NewWindowCanvas(string name)
		{
			Canvas canvas = new Canvas
			{
				Name = name,
				Dock = DockStyle.Fill,
				Language = LocalizationExtensions.CurrentLanguage,
				Palette = this.ShellPalette(),
			};
			canvas.Resize += (sender, e) => this.ShellCanvasResized(canvas);
			canvas.MouseUp += this.ShellCanvasMouseUp;
			return canvas;
		}

		// The window's canvases: the shell's, the General page's, the Previews page's two tabs', the Cycle groups page's, the Profiles page's, the
		// Intel page's and the About page's
		private IEnumerable<Canvas> WindowCanvases => new[] { this._shellCanvas, this._generalCanvas, this._previewsSettingsCanvas, this._previewsMarkersCanvas, this._cycleGroupsCanvas, this._profilesCanvas, this._intelCanvas, this._aboutCanvas };

		// The shell the window shows: a drawn page's round it on its item (General, Cycle groups, Profiles, Intel, About), the shell record's on every other
		private SettingsShell ShownShell =>
			(this._shownMenuItem == SettingsShell.GeneralItem && this._generalShell != null) ? this._generalShell
			: (this._shownMenuItem == SettingsShell.PreviewsItem && this._previewsTabs != null) ? this._previewsTabs.ShownShell
			: (this._shownMenuItem == SettingsShell.CycleGroupsItem && this._cycleGroupsShell != null) ? this._cycleGroupsShell
			: (this._shownMenuItem == SettingsShell.ProfilesItem && this._profilesShell != null) ? this._profilesShell
			: (this._shownMenuItem == SettingsShell.IntelItem && this._intelShell != null) ? this._intelShell
			: (this._shownMenuItem == SettingsShell.AboutItem && this._aboutShell != null) ? this._aboutShell
			: this._shell;

		// The canvas that draws an item: a drawn page's own on its item, the shell record's on every other
		private Canvas CanvasOfItem(int item)
		{
			return (item == SettingsShell.GeneralItem) ? this._generalCanvas
				: (item == SettingsShell.PreviewsItem) ? this.PreviewsCanvas
				: (item == SettingsShell.CycleGroupsItem) ? this._cycleGroupsCanvas
				: (item == SettingsShell.ProfilesItem) ? this._profilesCanvas
				: (item == SettingsShell.IntelItem) ? this._intelCanvas
				: (item == SettingsShell.AboutItem) ? this._aboutCanvas
				: this._shellCanvas;
		}

		// The shell's palette: the window's theme (the canvas draws in it, and each dialog of the engine in Palette.Current)
		private Palette ShellPalette()
		{
			Palette palette = this.IsEffectiveDarkTheme() ? Palette.Dark : Palette.Light;
			Palette.Current = palette;
			return palette;
		}

		// The shell built on the window's first show (M2), its data read then
		private void EnsureShell()
		{
			if (this._shell == null && this._shellCanvas != null)
			{
				this.BuildShell();
			}
		}

		// Builds the shell on the canvas in the window's language, the item shown and the footer's line as they were (a language change builds
		// it again: its texts are the language's)
		private void BuildShell()
		{
			foreach (Element child in this._shellCanvas.Root.Children.ToList())
			{
				this._shellCanvas.Root.Remove(child);
			}

			this.SyncShellScale();
			this._shellCanvas.Language = LocalizationExtensions.CurrentLanguage;
			this._shell = SettingsShell.Create(this._shellCanvas);
			this._shell.PageChosen = this.MenuItemChosen;
			this._shell.MinimizeRequested = this.ClickMinimizeButton;
			this._shell.CloseRequested = this.ClickCloseButton;
			this.BindSearch(this._shell);
			if (this._shownMenuItem >= 0)
			{
				this._shell.ShowItem(this._shownMenuItem);
			}

			this._shell.ShowFooter(this._footer.Line, this._footer.Time, this._footer.Profile);
			this.BuildGeneralCanvas();
			this.BuildPreviewsCanvas();
			this.BuildProfilesCanvas();
			this.BuildIntelCanvas();
			this.BuildCycleGroupsCanvas();
			this.BuildAboutCanvas();
			this.PlacePageHost();
		}

		// The window's size in its language from the shell (the size solver's, README section 3): its default and its minimum. A width the
		// Characters page widened the window to stays while it is at least the language's (a language change keeps it)
		private void SizeWindowForShell()
		{
			Size size = this.ShellWindowSize();
			this.MinimumSize = size;
			Size target = this._charactersFitWidened ? new Size(Math.Max(size.Width, this.ClientSize.Width), size.Height) : size;
			if (!this._userResizedWindow && this.ClientSize != target)
			{
				this._updatingAutomaticWindowSize = true;
				try
				{
					this.ClientSize = target;
				}
				finally
				{
					this._updatingAutomaticWindowSize = false;
				}
			}

			this.PlacePageHost();
		}

		// The window's size for its language (the shell's), in device px: the one size it opens at (README section 3)
		internal Size ShellWindowSize()
		{
			this.SyncShellScale();
			return this._shellCanvas.ToDevice(SettingsShell.WindowSizeIn(LocalizationExtensions.CurrentLanguage));
		}

		// The page host's height at the window's default size for its language, in device px: the drawn page area (498 at the English 930 x 560)
		internal int DefaultPageHostHeight()
		{
			SizeF window = SettingsShell.WindowSizeIn(LocalizationExtensions.CurrentLanguage);
			return this._shellCanvas.ToDevice(SettingsShell.HostIn(window)).Height;
		}

		// The canvas draws at the scale the window and its old pages were scaled to (ScaleControl: the start at the screen's DPI, each move to
		// a monitor of another scale; equal to the window's DPI over 96), so a scale given to the window as a whole (a test's Scale) is the
		// canvas's too; a test that gives the window another DPI (Ui.SetTestDpi) gives it to the canvas
		private void SyncShellScale()
		{
			int dpi = Ui.Dpi(this);
			float scale = (dpi != this.DeviceDpi) ? dpi / 96f : this._windowScale;
			foreach (Canvas canvas in this.WindowCanvases.Where(c => Math.Abs(scale - c.EngineScale) > 0.001f))
			{
				canvas.UseScale(scale);
			}
		}

		// After the window was scaled: the canvas follows, and the page host stands over the shell's host again
		private void FollowWindowScale()
		{
			if (this._shellCanvas == null)
			{
				return;
			}

			this.SyncShellScale();
			this.MinimumSize = this.ShellWindowSize();
			this.PlacePageHost();
		}

		// A canvas lays its view out again at the window's new size, and the page host follows the shell's host
		private void ShellCanvasResized(Canvas canvas)
		{
			canvas.LayOut();
			canvas.LayoutHiddenControls();
			canvas.Invalidate();
			this.PlacePageHost();
		}

		// The page host panel stands over the shell's host (device px): its insets in the window, the same before the shell's first layout as
		// after it, so the old pages are laid out at their place from the start (lesson E-r9-8). It shows while the item shown hosts a page
		private void PlacePageHost()
		{
			if (this._pageHost == null || this._shellCanvas == null)
			{
				return;
			}

			float scale = this._shellCanvas.EngineScale;
			SizeF window = new SizeF(this.ClientSize.Width / scale, this.ClientSize.Height / scale);
			Rectangle bounds = this._shellCanvas.ToDevice(SettingsShell.HostIn(window));
			if (this._pageHost.Bounds != bounds)
			{
				this._pageHost.Bounds = bounds;
			}

			this._pageHost.Visible = this._shownMenuItem < 0 || this._selectedPage >= 0;
		}

		// A side-menu item was chosen (a click, Enter, Space or a screen reader): its page is shown
		private void MenuItemChosen(int item)
		{
			this.ShowMenuItem(item, null);
		}

		// Shows a side-menu item: the old pages it hosts (the page asked for among them, or its first; the Characters page on the tab it last
		// showed), or an empty page for an item whose page isn't rebuilt yet (Cycle groups, Profiles: the brief)
		private void ShowMenuItem(int item, int? page)
		{
			if (item < 0 || item >= SettingsShell.ItemCount)
			{
				return;
			}

			this.CloseSearch();
			this._shownMenuItem = item;
			this._shell?.ShowItem(item);
			this._generalShell?.ShowItem(item);
			this._previewsTabs?.SettingsShell.ShowItem(item);
			this._previewsTabs?.MarkersShell.ShowItem(item);
			this._profilesShell?.ShowItem(item);
			this._intelShell?.ShowItem(item);
			this._cycleGroupsShell?.ShowItem(item);
			this._aboutShell?.ShowItem(item);
			this.ShowItemCanvas();
			IReadOnlyList<string> hosted = SettingsShell.HostedBy(item);
			if (hosted.Count == 0 && page == null)
			{
				this.LeaveHostedPages();
				this._selectedPage = -1;
				this.PlacePageHost();
				this._shellCanvas.Invalidate();
				return;
			}

			int first = hosted.Count == 0 ? -1 : this._pageLocaleKeys.FindIndex(k => string.Equals(k, hosted[0], StringComparison.OrdinalIgnoreCase));
			this._selectedPage = page ?? first;
			this.PlacePageHost();
			this.ActivatePage(page ?? first);
		}

		// The side-menu item that shows a page of _pages: the one that hosts it
		private int MenuItemOfPage(int index)
		{
			return index < 0 || index >= this._pages.Count ? -1 : SettingsShell.ItemOf(this._pageLocaleKeys[index]);
		}

		// The page host's own page and the one under it are hidden (built pages stay in the host), as ActivatePage hides the page it leaves
		private void LeaveHostedPages()
		{
			UserControl page = this.HostedPage();
			if (page != null)
			{
				page.Visible = false;
				this.LeftPage(page);
			}

			this.HideCompanionPage();
			this._activePage = null;
		}

		// The Characters page hides its import notice when the window leaves it
		private void LeftPage(UserControl page)
		{
			if (page == this._charactersPage)
			{
				this.HideCharactersImportedNoticeOnLeaving();
			}
		}

		// The old page a hosted page has under it on its item (the Overlay page under the Previews page), or null
		private UserControl CompanionOf(UserControl page)
		{
			int item = this.MenuItemOfPage(this._pages.IndexOf(page));
			IReadOnlyList<string> hosted = item < 0 ? Array.Empty<string>() : SettingsShell.HostedBy(item);
			if (hosted.Count < 2 || !string.Equals(hosted[0], page.Name, StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}

			int index = this._pageLocaleKeys.FindIndex(k => string.Equals(k, hosted[1], StringComparison.OrdinalIgnoreCase));
			return index < 0 ? null : this._pages[index];
		}

		// The first page an item hosts for a page asked for: the Overlay page is shown under the Previews page, so the Previews page is put in
		// front and the Overlay page under it
		private int HostIndexFor(int index)
		{
			int item = this.MenuItemOfPage(index);
			IReadOnlyList<string> hosted = item < 0 ? Array.Empty<string>() : SettingsShell.HostedBy(item);
			if (hosted.Count == 0)
			{
				return index;
			}

			int firstIndex = this._pageLocaleKeys.FindIndex(k => string.Equals(k, hosted[0], StringComparison.OrdinalIgnoreCase));
			return firstIndex < 0 ? index : firstIndex;
		}

		private void HideCompanionPage()
		{
			UserControl companion = this._companionPage;
			this._companionPage = null;
			if (companion != null)
			{
				companion.Visible = false;
				this.LeftPage(companion);
			}
		}

		// A click on the top-left icon opens the window's menu, as a right-click on the top bar's background does (the system menu of a window
		// with a frame)
		private void ShellCanvasMouseUp(object sender, MouseEventArgs e)
		{
			Canvas canvas = (Canvas)sender;
			Element hit = canvas.HitTest(canvas.ToLogical(e.Location));
			bool onIcon = false;
			bool onBackground = false;
			for (Element walk = hit; walk != null; walk = walk.Parent)
			{
				onIcon |= walk.Name == SettingsShell.AppIconName;
				onBackground |= walk.MovesWindow;
			}

			if (onIcon && (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right))
			{
				this.OpenWindowSystemMenu();
			}
			else if (onBackground && e.Button == MouseButtons.Right && !(hit is ButtonElement))
			{
				this.OpenWindowSystemMenu();
			}
		}

		// The language changed: the canvas takes it, the shell is built again in it (once built) and the window takes the language's size
		private void RefreshShellLanguage()
		{
			if (this._shellCanvas == null)
			{
				return;
			}

			foreach (Canvas canvas in this.WindowCanvases)
			{
				canvas.Language = LocalizationExtensions.CurrentLanguage;
			}

			if (this._shell != null)
			{
				this.BuildShell();
			}

			this.SizeWindowForShell();
		}

		// The theme changed: the canvas and the engine's dialogs draw in it
		private void RefreshShellTheme()
		{
			if (this._shellCanvas != null)
			{
				Palette palette = this.ShellPalette();
				foreach (Canvas canvas in this.WindowCanvases)
				{
					canvas.Palette = palette;
				}
			}
		}
	}
}
