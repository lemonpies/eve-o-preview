using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private Panel _pageHost;
		private UserControl _activePage;

		private readonly List<UserControl> _pages = new List<UserControl>();
		private readonly List<string> _pageLocaleKeys = new List<string>();
		private readonly HashSet<string> _buildingPages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		private readonly HashSet<UserControl> _styledPages = new HashSet<UserControl>();

		internal void ResetStyledPages()
		{
			this._styledPages.Clear();
		}

		// Code-built pages (formerly TabPages). The old Profiles page stays until page 06 is built (deletes it): no side-menu item hosts it
		// (the Profiles item shows an empty page)
		private UserControl _profilesPage;
		public Label AboutIntroLabel { get; private set; }

		// The page the window shows: an index in Pages, or -1 while it shows none (an item that hosts no page yet). Set, the side menu shows
		// the item that hosts it (SettingsShell.HostedBy)
		public int SelectedPageIndex
		{
			get => this._selectedPage;
			set
			{
				if (value >= 0 && value < this._pages.Count)
				{
					this.ShowMenuItem(this.MenuItemOfPage(value), value);
				}
			}
		}

		public int PageCount => this._pages.Count;
		public UserControl CurrentPage => (this.SelectedPageIndex >= 0 && this.SelectedPageIndex < this._pages.Count) ? this._pages[this.SelectedPageIndex] : null;
		public Panel PageHost => this._pageHost;
		public IReadOnlyList<UserControl> Pages => this._pages;
		public void SendCtrlTab(bool forward) => this.SelectNextPage(forward);

		public Size CurrentWindowSize =>
			(this.WindowState == FormWindowState.Normal) ? this.Size : this.RestoreBounds.Size;

		// The footer's line (the presenter's): kept for the shell built on the window's first show (M2), shown at once once it is
		public void ShowFooter(FooterLine line, DateTime time = default, string profile = null)
		{
			this._footer = (line, time, profile);
			this._shell?.ShowFooter(line, time, profile);
		}

		public new Size SizeFromClientSize(Size clientSize) => clientSize;

		internal void InitShell()
		{
			// Borderless window: CreateParams in MainForm.Chrome.cs sets WS_THICKFRAME | WS_MINIMIZEBOX | WS_SYSMENU
			// and clears WS_MAXIMIZEBOX, while WM_NCCALCSIZE keeps ClientSize == Size.
			this.FormBorderStyle = FormBorderStyle.None;

			// The old pages' host, laid over the shell's host box (MainForm.WindowlessShell.cs): it scrolls a page that doesn't fit
			this._pageHost = new PageHostPanel
			{
				Name = "PageHostPanel",
				AutoScroll = true
			};
			this._pageHost.Resize += (s, e) => this.UpdatePageHostLayout();

			// The page host stands in front of the shell's canvas, which fills the window
			this.InitWindowlessShell();
			this.Controls.Add(this._pageHost);
			this.Controls.Add(this._shellCanvas);

			this.InitChrome();
			this.ApplyV6ShellStyle();
		}

		// Selects the page with this key, building it if it is lazy; does nothing for a key no page has
		public bool ShowPage(string pageName)
		{
			int index = this._pageLocaleKeys.FindIndex(k => string.Equals(k, pageName, StringComparison.OrdinalIgnoreCase));
			if (index >= 0)
			{
				this.SelectedPageIndex = index;
				return true;
			}

			return false;
		}

		public void EnsurePageBuilt(string pageName)
		{
			int index = this._pageLocaleKeys.FindIndex(k => string.Equals(k, pageName, StringComparison.OrdinalIgnoreCase));
			if (index >= 0)
			{
				this.EnsurePageBuilt(index);
			}
		}

		private void BuildPage(string pageName)
		{
			int index = this._pageLocaleKeys.FindIndex(k => string.Equals(k, pageName, StringComparison.OrdinalIgnoreCase));
			if (index < 0)
			{
				return;
			}

			UserControl page = this._pages[index];
			HashSet<Control> suspended = new HashSet<Control>();
			MainForm.SuspendEveryLayout(page, suspended);
			try
			{
				page.Font = MainForm.BodyFont;
				this.WithoutPageLayout(() =>
				{
					switch (pageName)
					{
						case "GeneralTabPage":
							this.InitStartPage();
							break;
						case "CharactersTabPage":
							this.InitCharactersPage();
							this._pages[index] = this._charactersPage;
							break;
						case "ThumbnailTabPage":
							this.InitPreviewsPage();
							this.UpdatePreviewsAdvancedOptions();
							break;
						case "OverlayTabPage":
							this.InitOverlayPage();
							this.UpdateOverlayAdvancedOptions();
							break;
						case MainForm.IntelPage:
							this.InitIntelPage();
							break;
						case MainForm.ProfileGeneralTab:
							this.InitProfileGeneralPage();
							this._pages[index] = this._profileGeneralPage;
							this.UpdateProfileGeneralAdvancedOptions();
							this.RefreshHotkeyListButtons();
							break;
						case "AboutTabPage":
							this.UpdateAboutLayout();
							break;
						case "ProfilesTabPage":
							this.InitProfilesTab();
							this._pages[index] = this._profilesPage;
							this.RefreshProfilesCardTexts();
							break;
					}

					page = this._pages[index];
					MainForm.SuspendEveryLayout(page, suspended);
					this.ApplyPageLocalizationAndStyle(page, $"{this.Name}.ContentTabControl.{pageName}");
				});
			}
			finally
			{
				MainForm.ResumeEveryLayoutWithoutLayingOut(suspended);
			}
		}

		public void UpdatePageHostLayout()
		{
			if (this.BatchingPageLayout || this._pageHost == null)
			{
				return;
			}

			UserControl page = this.HostedPage();
			if (page == null)
			{
				return;
			}

			this.LayoutPageInHost(page);
		}

		private void LayoutPageInHost(UserControl page)
		{
			if (this.BatchingPageLayout || this._pageHost == null || page == null)
			{
				return;
			}

			if (this._companionPage != null && page == this._activePage)
			{
				this.LayoutStackInHost(page, this._companionPage);
				return;
			}

			// (S5): a page with a layout of its own gets the size the host gives it first, and its layout runs once, at that width. It ran
			// before the page was sized and again after it, when the width changed; now it runs again only when its own layout changed the
			// minimum so far that the page's width changes with it
			bool ownLayout = this.HasOwnPageLayout(page);
			if (ownLayout)
			{
				this.SizePageInHost(page);
				this.RunOwnPageLayout(page);
			}

			int minW = page.MinimumSize.Width > 0 ? page.MinimumSize.Width : Ui.Px(this, 560);
			int minH = page.MinimumSize.Height > 0 ? page.MinimumSize.Height : Ui.Px(this, 380);

			bool fitsWithoutScroll = (minW <= this._pageHost.Width) && (minH <= this._pageHost.Height);
			Size minScrollSize = fitsWithoutScroll ? Size.Empty : new Size(minW, minH);
			if (this._pageHost.AutoScrollMinSize != minScrollSize)
			{
				this.WithoutPageLayout(() =>
				{
					if (!fitsWithoutScroll && page.Width > minW)
					{
						page.Width = minW;
					}
					this._pageHost.AutoScrollMinSize = minScrollSize;
				});
			}

			Size room = this.HostRoom(minW, minH);
			int targetW = Math.Max(minW, room.Width);
			int targetH = Math.Max(minH, room.Height);

			Size targetSize = new Size(targetW, targetH);
			if (page.Size != targetSize)
			{
				bool widthChanged = page.Width != targetSize.Width;
				this.WithoutPageLayout(() =>
				{
					page.Size = targetSize;
					page.PerformLayout();
				});
				if (widthChanged && ownLayout)
				{
					this.RunOwnPageLayout(page);
				}
			}
			else
			{
				this.WithoutPageLayout(page.PerformLayout);
			}

			this.ClearUnusedHostScrollBars(page);

			if (page == this.AboutTabPage)
			{
				this.UpdateAboutLayout();
				// A pass nested in the resize above (the host is batching then) wrote a new minimum the host did not tell itself of: lay out again with it
				if (!this._syncingAboutHost && (page.MinimumSize.Width != minW || page.MinimumSize.Height != minH))
				{
					this.SyncAboutHost(page);
				}
			}
		}

		// The Previews item's two old pages one under the other (02: "Overlay merged into Previews"; 2026-12-07 09:22Z): each as wide as the host
		// and at least its own minimum, as tall as its own minimum, the second under the first; the host scrolls the two
		private bool _restackingPages;

		private void LayoutStackInHost(UserControl page, UserControl under)
		{
			int MinW(UserControl p) => p.MinimumSize.Width > 0 ? p.MinimumSize.Width : Ui.Px(this, 560);
			int MinH(UserControl p) => p.MinimumSize.Height > 0 ? p.MinimumSize.Height : Ui.Px(this, 380);

			// Each runs its own layout at the stack's width first, which sets the minimum height it asks. The width is what the host's vertical
			// scroll bar leaves when the two ask more height than the host has (the heights they asked last), whatever bar the host shows now,
			// so nothing stands under the bar, the host never scrolls sideways and the width doesn't follow a bar left from before (review
			// R8-1)
			int Room() => this._pageHost.Width - ((MinH(page) + MinH(under) > this._pageHost.Height) ? SystemInformation.GetVerticalScrollBarWidthForDpi(this._pageHost.DeviceDpi) : 0);
			int width = Math.Max(Math.Max(MinW(page), MinW(under)), Room());
			foreach (UserControl part in new[] { page, under })
			{
				if (part.Width != width)
				{
					this.WithoutPageLayout(() =>
					{
						part.Width = width;
						part.PerformLayout();
					});
				}

				if (this.HasOwnPageLayout(part))
				{
					this.RunOwnPageLayout(part);
				}
			}

			Point origin = this._pageHost.AutoScrollPosition;
			Size total = new Size(Math.Max(MinW(page), MinW(under)), MinH(page) + MinH(under));
			this.WithoutPageLayout(() =>
			{
				page.Bounds = new Rectangle(origin.X, origin.Y, width, MinH(page));
				under.Bounds = new Rectangle(origin.X, origin.Y + page.Height, width, MinH(under));
				this._pageHost.AutoScrollMinSize = total;
				page.PerformLayout();
				under.PerformLayout();
			});

			// Their layouts at this width asked heights that change whether the bar is there: laid out once more at the width that leaves
			if (Math.Max(Math.Max(MinW(page), MinW(under)), Room()) != width && !this._restackingPages)
			{
				this._restackingPages = true;
				try
				{
					this.LayoutStackInHost(page, under);
				}
				finally
				{
					this._restackingPages = false;
				}
			}
		}

		// The pages whose layout the host runs itself (RunOwnPageLayout)
		private bool HasOwnPageLayout(UserControl page)
		{
			return page == this.GeneralTabPage || page == this.ThumbnailTabPage || page == this.OverlayTabPage
				|| page == this._profileGeneralPage || page == this._intelPage || page == this._profilesPage;
		}

		private void RunOwnPageLayout(UserControl page)
		{
			if (page == this.GeneralTabPage)
			{
				this.UpdateGeneralLayout();
			}
			else if (page == this.ThumbnailTabPage)
			{
				this.UpdatePreviewsLayout();
			}
			else if (page == this.OverlayTabPage)
			{
				this.UpdateOverlayLayout();
			}
			else if (page == this._profileGeneralPage)
			{
				this.UpdateProfileGeneralLayout();
			}
			else if (page == this._intelPage)
			{
				this.UpdateIntelLayout();
			}
			else if (page == this._profilesPage)
			{
				this.UpdateProfilesLayout();
			}
		}

		// The page at the size the host gives it with the minimum it asked last
		private void SizePageInHost(UserControl page)
		{
			Size size = this.HostedPageSize(page);
			if (page.Size != size)
			{
				this.WithoutPageLayout(() =>
				{
					page.Size = size;
					page.PerformLayout();
				});
			}
		}

		// The size the host gives a page: the room it has for that page, and at least the minimum the page asked last
		private Size HostedPageSize(UserControl page)
		{
			int minW = page.MinimumSize.Width > 0 ? page.MinimumSize.Width : Ui.Px(this, 560);
			int minH = page.MinimumSize.Height > 0 ? page.MinimumSize.Height : Ui.Px(this, 380);
			Size room = this.HostRoom(minW, minH);
			return new Size(Math.Max(minW, room.Width), Math.Max(minH, room.Height));
		}

		// The room the host has for a page that asks minW x minH: the host's bounds less the scroll bars that page itself needs, never the client
		// size the page shown before left (a size taken from that made a page's size depend on the page before it)
		private Size HostRoom(int minW, int minH)
		{
			int barW = SystemInformation.GetVerticalScrollBarWidthForDpi(this._pageHost.DeviceDpi);
			int barH = SystemInformation.GetHorizontalScrollBarHeightForDpi(this._pageHost.DeviceDpi);
			bool vertical = minH > this._pageHost.Height;
			bool horizontal = minW > this._pageHost.Width - (vertical ? barW : 0);
			// a sideways bar takes height, which can make the page need the upright bar after all, and that one width
			vertical = vertical || (minH > this._pageHost.Height - (horizontal ? barH : 0));
			horizontal = horizontal || (minW > this._pageHost.Width - (vertical ? barW : 0));
			return new Size(this._pageHost.Width - (vertical ? barW : 0), this._pageHost.Height - (horizontal ? barH : 0));
		}

		private void ClearUnusedHostScrollBars(UserControl page)
		{
			if (this._pageHost == null || page == null)
			{
				return;
			}

			int minW = page.MinimumSize.Width > 0 ? page.MinimumSize.Width : Ui.Px(this, 560);
			int minH = page.MinimumSize.Height > 0 ? page.MinimumSize.Height : Ui.Px(this, 380);
			bool fitsWithoutScroll = (minW <= this._pageHost.Width) && (minH <= this._pageHost.Height);
			Size minScrollSize = fitsWithoutScroll ? Size.Empty : new Size(minW, minH);

			if (page == this.OverlayTabPage && !fitsWithoutScroll && this._pageHost.HorizontalScroll.Visible && minW <= this._pageHost.ClientSize.Width && page.Width <= this._pageHost.ClientSize.Width)
			{
				this._pageHost.AutoScroll = false;
				this._pageHost.AutoScroll = true;
				this._pageHost.AutoScrollMinSize = minScrollSize;
				this._pageHost.PerformLayout();
			}

			if (fitsWithoutScroll && (this._pageHost.VerticalScroll.Visible || this._pageHost.HorizontalScroll.Visible))
			{
				this._pageHost.AutoScroll = false;
				this._pageHost.AutoScroll = true;
			}
		}

		private bool _updatingGeneralLayout;

		public void UpdateGeneralLayout()
		{
			if (this._updatingGeneralLayout || this.GeneralTabPage == null)
			{
				return;
			}

			Panel generalPanel = this.GeneralTabPage.Controls["GeneralSettingsPanel"] as Panel;
			if (generalPanel == null)
			{
				return;
			}

			if (generalPanel.Controls["StartColumnsPanel"] is Control startCols)
			{
				this._updatingGeneralLayout = true;
				try
				{
					this.UpdateStartPageLayout(generalPanel, startCols);
					generalPanel.PerformLayout();

					int maxBottom = 0;
					foreach (Control g in this.StartPageItems())
					{
						// Every item of the page is placed by the layout; Visible is false on a form never shown, so it cannot tell
						if (g != null)
						{
							int b = GetControlBottomIn(g, generalPanel);
							if (b > maxBottom)
							{
								maxBottom = b;
							}
						}
					}
					if (this._advancedSettingsDiffLabel != null && this._advancedSettingsDiffLabel.Visible && !string.IsNullOrEmpty(this._advancedSettingsDiffLabel?.Text))
					{
						int b = GetControlBottomIn(this._advancedSettingsDiffLabel, generalPanel);
						if (b > maxBottom)
						{
							maxBottom = b;
						}
					}

					int borderHeight = Math.Max(2, generalPanel.Height - generalPanel.ClientSize.Height);
					int frameAndPaddingH = this.GeneralTabPage.Padding.Vertical + borderHeight;
					int innerPad = Ui.Px(this, 4);

					int requiredPageHeight = maxBottom + innerPad + frameAndPaddingH;

					int baseMinW = Ui.Px(this, 495);
					int baseMinH = Ui.Px(this, 345);
					int minW = baseMinW;
					int minH = Math.Max(baseMinH, requiredPageHeight);

					Size newMinSize = new Size(minW, minH);
					if (this.GeneralTabPage.MinimumSize != newMinSize)
					{
						this.GeneralTabPage.MinimumSize = newMinSize;
					}
				}
				finally
				{
					this._updatingGeneralLayout = false;
				}
			}
		}

		private void RegisterAllPages()
		{
			this._pages.Clear();
			this._pageLocaleKeys.Clear();

			// Page 1: General (what is per profile: switching, performance, EVE windows)
			this.RegisterProfileGeneralPage();

			// Page 2: Characters
			this.RegisterCharactersPage();

			// Page 3: Previews
			this.RegisterPage(this.ThumbnailTabPage, "ThumbnailTabPage");
			if (this.ThumbnailTabPage != null)
			{
				this.ThumbnailTabPage.Resize += (s, e) => this.UpdatePreviewsLayout();
				if (this.ThumbnailTabPage.Controls["ThumbnailSettingsPanel"] is Panel thumbnailPanel)
				{
					thumbnailPanel.Resize += (s, e) => this.UpdatePreviewsLayout();
				}
			}

			// Page 4: Overlay
			this.RegisterPage(this.OverlayTabPage, "OverlayTabPage");
			if (this.OverlayTabPage != null)
			{
				this.OverlayTabPage.Resize += (s, e) => this.UpdateOverlayLayout();
				if (this.OverlayTabPage.Controls["OverlaySettingsPanel"] is Panel overlayPanel)
				{
					overlayPanel.Resize += (s, e) => this.UpdateOverlayLayout();
				}
			}

			// Page 5: Intel, intel things only
			this.RegisterIntelPage();

			// Other programs have no page of their own (GUI G7 step 3): their windows are rows of the Characters page, and an application
			// row's Other… window holds their settings

			// Page 6: Profiles (the old page, hosted by no side-menu item until page 06 is built; deletes it)
			this._profilesPage ??= new UserControl { Name = "ProfilesTabPage" };
			this.RegisterPage(this._profilesPage, "ProfilesTabPage");

			// Page 7: Setup (what is app-wide; the page key is still GeneralTabPage)
			this.RegisterPage(this.GeneralTabPage, "GeneralTabPage");
			if (this.GeneralTabPage != null)
			{
				this.GeneralTabPage.Resize += (s, e) => this.UpdateGeneralLayout();
				if (this.GeneralTabPage.Controls["GeneralSettingsPanel"] is Panel generalPanel)
				{
					generalPanel.Resize += (s, e) => this.UpdateGeneralLayout();
				}
			}

			// Page 8: About
			if (this.AboutTabPage != null)
			{
				FlowLayoutPanel aboutTopPanel = new FlowLayoutPanel
				{
					Name = "AboutTopFlowPanel",
					Dock = DockStyle.Top,
					Height = Ui.Px(this, 20),
					AutoSize = false,
					WrapContents = false,
					Padding = new Padding(2, 2, 2, 0),
					Margin = new Padding(0)
				};

				this.AboutIntroLabel = new Label
				{
					Name = "AboutIntroLabel",
					Text = this.AboutIntroText(),
					AutoSize = true,
					Margin = new Padding(2, 2, 2, 0)
				};
				aboutTopPanel.Controls.Add(this.AboutIntroLabel);
				this.AboutTabPage.Controls.Add(aboutTopPanel);
				aboutTopPanel.SendToBack();
			}

			this.RegisterPage(this.AboutTabPage, "AboutTabPage");
			if (this.AboutTabPage?.Controls["AboutPanel"] is Panel aboutPanel)
			{
				aboutPanel.Controls.Add(this.CreateCcpNoticeLabel());
				aboutPanel.BringToFront();
				aboutPanel.Resize += (s, e) => this.UpdateAboutLayout();
				// A new language puts the whole description back in its label: it is split into its parts again (MainForm.About.cs)
				if (aboutPanel.Controls["DescriptionLabel"] is Label description)
				{
					description.TextChanged += (s, e) => this.UpdateAboutLayout();
				}

				this.UpdateAboutLayout();
			}

			// The window starts on Setup, the one page built at start-up (plan 9.2 rule 1); the presenter moves it to General when it is first shown
			this.AttachPagesHitTest();
			if (this._pages.Count > 0)
			{
				this.SelectedPageIndex = this._pageLocaleKeys.IndexOf("GeneralTabPage");
			}
		}

		private void RegisterPage(UserControl page, string keySuffix)
		{
			if (page == null)
			{
				return;
			}
			this._pages.Add(page);
			this._pageLocaleKeys.Add(keySuffix);
		}

		// The page currently shown in the page host (built pages stay in the host hidden), or null when none is shown
		internal UserControl HostedPage()
		{
			if (this._pageHost == null || this._activePage == null || this._activePage.Parent != this._pageHost)
			{
				return null;
			}

			return this._activePage;
		}

		// The index of the page currently shown in the page host, -1 when it holds none
		private int HostedPageIndex()
		{
			UserControl page = this.HostedPage();
			return (page == null) ? -1 : this._pages.IndexOf(page);
		}

		// Keyboard navigation: Ctrl+Tab and Ctrl+Shift+Tab move between pages (SHOULD-10);
		// Alt+Space opens the borderless window menu and Alt+F4 closes the window.
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if (keyData == (Keys.Control | Keys.Tab))
			{
				this.SelectNextPage(forward: true);
				return true;
			}
			if (keyData == (Keys.Control | Keys.Shift | Keys.Tab))
			{
				this.SelectNextPage(forward: false);
				return true;
			}
			if (keyData == (Keys.Alt | Keys.Space))
			{
				this.OpenWindowSystemMenu();
				return true;
			}
			if (keyData == (Keys.Alt | Keys.F4))
			{
				this.Close();
				return true;
			}
			return base.ProcessCmdKey(ref msg, keyData);
		}

		// Ctrl+Tab and Ctrl+Shift+Tab: the side menu's next or previous item, round
		private void SelectNextPage(bool forward)
		{
			int count = SettingsShell.ItemCount;
			int current = Math.Max(0, this._shownMenuItem);
			this.MenuItemChosen(forward ? ((current + 1) % count) : ((current - 1 + count) % count));
		}

		public void RestoreWindowPlacement(Point location, Size size, bool minimized)
		{
			// Restore size if valid, clamped to minimums and screen bounds
			if (size.Width > 0 && size.Height > 0)
			{
				int targetWidth = Math.Max(this.MinimumSize.Width, size.Width);
				int targetHeight = Math.Max(this.MinimumSize.Height, size.Height);

				Screen currentScreen = Screen.FromPoint(location);
				if (currentScreen != null)
				{
					targetWidth = Math.Min(targetWidth, currentScreen.WorkingArea.Width);
					targetHeight = Math.Min(targetHeight, currentScreen.WorkingArea.Height);
				}

				this.Size = new Size(targetWidth, targetHeight);
			}

			if (IsLocationVisible(location))
			{
				this.StartPosition = FormStartPosition.Manual;
				this.Location = location;
			}

			if (minimized)
			{
				this.WindowState = FormWindowState.Minimized;
			}
		}

		// Closes and recreates the window on the same page on theme change (T2)
		public void RecreateWindow()
		{
			// The Preferences and look window is owned by this window, and Windows destroys an owned window with its owner's handle: the
			// recreation waits until the window is closed (the setup wizard does the same for a theme chosen in it)
			if (this.DeferRecreateWhilePreferencesOpen())
			{
				return;
			}

			// Null unless debug mode is on: then nothing is timed
			PageSwitchTiming timing = this.TakeThemeTiming();
			int page = this.SelectedPageIndex;
			Point loc = this.CurrentWindowLocation;
			Size sz = this.CurrentWindowSize;
			bool minimized = this.IsCurrentlyMinimized;

			this.SuspendLayout();
			// The shell and the page in front; the other built pages are detached before RecreateHandle so their handles stay untouched
			// until their next visit (MainForm.ThemingHandles.cs)
			int laterPages = this.LeavePagesForTheirNextVisit();
			int handles = MainForm.RemakeHandles(this);
			this.RestoreWindowPlacement(loc, sz, minimized);
			this.SelectedPageIndex = page;
			if (MainForm.NeedsDarkThemeFallback())
			{
				if (this.IsEffectiveDarkTheme())
				{
					this.ApplyDarkFallbackTheme(this);
				}
				else
				{
					// The reset takes the dark fallback's colours off the shell too; a window opened in the light theme has the shell in the
					// palette, and the pages, reset, take its colours from the page host
					this.ApplyLightFallbackTheme(this);
					this.ApplyV6ShellStyle();
				}
			}
			else
			{
				MainForm.ApplyGridsSystemColorsIn(this);
			}
			// The shell's buttons and those of the page in front draw in the new colour mode (MainForm.ThemingButtons.cs)
			MainForm.RenewButtonLooks(this);
			this.ResumeLayout(true);
			this.EndThemeTiming(timing, handles, laterPages);
		}

		internal static int GetControlBottomIn(Control control, Control container)
		{
			if (control == null || container == null)
			{
				return 0;
			}

			int y = control.Bottom;
			Control cur = control.Parent;
			while (cur != null && cur != container)
			{
				y += cur.Top;
				cur = cur.Parent;
			}
			return y;
		}
	}
}
