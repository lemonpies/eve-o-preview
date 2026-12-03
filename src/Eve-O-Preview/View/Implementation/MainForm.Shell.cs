using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private Panel _topBarPanel;
		private ListBox _navList;
		private Panel _pageHost;
		private UserControl _activePage;
		private Panel _footerPanel;
		private Label _saveStatusLabel;

		private readonly List<UserControl> _pages = new List<UserControl>();
		private readonly List<string> _pageLocaleKeys = new List<string>();
		private readonly List<string> _pageDefaultTitles = new List<string>();
		private bool _suppressNavEvents;
		private readonly HashSet<string> _buildingPages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		private readonly HashSet<UserControl> _styledPages = new HashSet<UserControl>();

		internal void ResetStyledPages()
		{
			this._styledPages.Clear();
		}

		// Code-built pages (formerly TabPages)
		private UserControl _profilesPage;
		public Label AboutIntroLabel { get; private set; }

		public int SelectedPageIndex
		{
			get => this._navList?.SelectedIndex ?? 0;
			set
			{
				if (this._navList != null && value >= 0 && value < this._navList.Items.Count)
				{
					if (this._navList.SelectedIndex == value)
					{
						this.ActivatePage(value);
					}
					else
					{
						this._navList.SelectedIndex = value;
					}
				}
			}
		}

		public int PageCount => this._pages.Count;
		public UserControl CurrentPage => (this.SelectedPageIndex >= 0 && this.SelectedPageIndex < this._pages.Count) ? this._pages[this.SelectedPageIndex] : null;
		public Panel PageHost => this._pageHost;
		public Panel TopBarPanel => this._topBarPanel;
		public ListBox NavList => this._navList;
		public IReadOnlyList<UserControl> Pages => this._pages;
		public Label SaveStatusLabel => this._saveStatusLabel;
		public void SendCtrlTab(bool forward) => this.SelectNextPage(forward);

		public Size CurrentWindowSize =>
			(this.WindowState == FormWindowState.Normal) ? this.Size : this.RestoreBounds.Size;

		public void SetSaveStatus(string status)
		{
			if (this._saveStatusLabel != null)
			{
				this._saveStatusLabel.Text = status;
			}
		}

		public new Size SizeFromClientSize(Size clientSize) => clientSize;

		internal void InitShell()
		{
			// Borderless window: CreateParams in MainForm.Chrome.cs sets WS_THICKFRAME | WS_MINIMIZEBOX | WS_SYSMENU
			// and clears WS_MAXIMIZEBOX, while WM_NCCALCSIZE keeps ClientSize == Size.
			this.FormBorderStyle = FormBorderStyle.None;

			// Top bar: Icon and title on left, Active profile and Minimize/Close buttons on right
			this._topBarPanel = new Panel
			{
				Name = "TopBarPanel",
				Dock = DockStyle.Top,
				Height = Ui.Px(this, Ui.TopBarHeight),
				Padding = new Padding(Ui.Px(this, Ui.Gap), Ui.Px(this, 4), Ui.Px(this, Ui.Gap), Ui.Px(this, 4))
			};

			this.InitProfileIconsRow();
			this._topBarPanel.Resize += (s, e) => this.UpdateTopBarLayout();
			this._topBarPanel.Layout += (s, e) => this.UpdateTopBarLayout();

			// Footer: "Saved hh:mm:ss" / "Saving paused"
			this._footerPanel = new Panel
			{
				Name = "FooterPanel",
				Dock = DockStyle.Bottom,
				Height = Ui.Px(this, Ui.FooterHeight),
				Padding = new Padding(Ui.Px(this, Ui.Gap), Ui.Px(this, 2), Ui.Px(this, Ui.Gap), Ui.Px(this, 2))
			};

			this._saveStatusLabel = new Label
			{
				Name = "SaveStatusLabel",
				Text = string.Empty,
				AutoSize = true,
				Location = new Point(Ui.Px(this, Ui.Gap), Ui.Px(this, 4))
			};
			this._footerPanel.Controls.Add(this._saveStatusLabel);

			// Left nav list: one-line items with page names from locale
			this._navList = new NavStripListBox
			{
				Name = "NavListBox",
				Dock = DockStyle.None,
				Width = Ui.Px(this, Ui.NavStripWidth),
				IntegralHeight = false,
				DrawMode = DrawMode.OwnerDrawFixed,
				ItemHeight = Ui.Px(this, Ui.NavItemHeight),
				BorderStyle = BorderStyle.None
			};
			this._navList.DrawItem += this.NavList_DrawItem;
			this._navList.SelectedIndexChanged += this.NavList_SelectedIndexChanged;
			this.InitNavStrip();

			// Page host: Dock = Fill, AutoScroll = true
			this._pageHost = new PageHostPanel
			{
				Name = "PageHostPanel",
				Dock = DockStyle.Fill,
				AutoScroll = true
			};
			this._pageHost.Resize += (s, e) => this.UpdatePageHostLayout();

			// Add controls in reverse dock order so Fill claims remaining client area
			this.Controls.Add(this._pageHost);
			this.Controls.Add(this._navSpacer);
			this.Controls.Add(this._footerPanel);
			this.Controls.Add(this._topBarPanel);
			// The strip is not docked: it lies over the page (and over the spacer that keeps its place) and slides out over the page
			this.Controls.Add(this._navList);
			this.Controls.Add(this._navPinToggle);
			this.RaiseNavStrip();

			this.InitChrome();
			this.UpdateTopBarLayout();
			this.ApplyV6ShellStyle();
		}

		private bool _updatingTopBarLayout;

		public void UpdateTopBarLayout()
		{
			if (this._updatingTopBarLayout || this._profileIconsRow == null || this._topBarPanel == null)
			{
				return;
			}

			this._updatingTopBarLayout = true;
			try
			{
				this.UpdateChromeTopBarLayout();
			}
			finally
			{
				this._updatingTopBarLayout = false;
			}
		}

		private void NavList_DrawItem(object sender, DrawItemEventArgs e)
		{
			this.DrawV6NavItem(e);
		}

		private void NavList_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (this._suppressNavEvents)
			{
				return;
			}

			this.ActivatePage(this._navList.SelectedIndex);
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
							this.RefreshActiveProfileLabel();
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

			int availW = fitsWithoutScroll ? this._pageHost.Width : this._pageHost.ClientSize.Width;
			int availH = fitsWithoutScroll ? this._pageHost.Height : this._pageHost.ClientSize.Height;
			int targetW = Math.Max(minW, availW);
			int targetH = Math.Max(minH, availH);

			Size targetSize = new Size(targetW, targetH);
			// the stacked cards are fitted to the width the page is about to get (the page's own width is one layout behind)
			bool stacked = this.FitStackedPageCards(page, targetW);
			if (page.Size != targetSize)
			{
				bool widthChanged = page.Width != targetSize.Width;
				this.WithoutPageLayout(() =>
				{
					page.Size = targetSize;
					page.PerformLayout();
				});
				if (widthChanged)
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

		private bool _updatingAboutLayout;

		public void UpdateAboutLayout()
		{
			if (this._updatingAboutLayout || this.AboutTabPage == null)
			{
				return;
			}

			Panel aboutPanel = this.AboutTabPage.Controls["AboutPanel"] as Panel;
			if (aboutPanel == null || aboutPanel.ClientSize.Width <= 0)
			{
				return;
			}

			this._updatingAboutLayout = true;
			Size minBeforePass = this.AboutTabPage.MinimumSize;
			try
			{
				int padRight = Ui.Px(this, 24);
				int maxRight = Math.Min(
					Ui.Px(this, 460),
					Math.Max(Ui.Px(this, 100), aboutPanel.ClientSize.Width - padRight));
				int noticeRight = Math.Max(maxRight, aboutPanel.ClientSize.Width - padRight);
				int gap = Ui.Px(this, 4);

				// the name and the lines under it start where the cards of the other pages do (the name stood 5 px in from the lines)
				int left = Ui.Px(this, Ui.PageContentInset);
				foreach (string leftName in new[] { "NameLabel", "DescriptionLabel", "CreditMaintLabel", "DocumentationLinkLabel", "DocumentationLink", "RuntimeRequirementLabel", CcpNoticeLabelName })
				{
					Control aligned = aboutPanel.Controls[leftName];
					// The text starts at the control's left plus its padding: the lines under the name carry a 9 px left padding
					if (aligned != null && aligned.Left != left - aligned.Padding.Left)
					{
						aligned.Left = left - aligned.Padding.Left;
					}
				}

				Control nameLabel = aboutPanel.Controls["NameLabel"];
				Control versionLabel = aboutPanel.Controls["VersionLabel"];
				if (nameLabel is Label nl)
				{
					if (!nl.AutoSize) nl.AutoSize = true;
					Size nlMax = new Size(Math.Max(1, maxRight - nl.Left), 0);
					if (nl.MaximumSize != nlMax) nl.MaximumSize = nlMax;
				}
				if (versionLabel is Label vl)
				{
					if (nameLabel != null)
					{
						int minVersionLeft = Ui.Px(this, 155);
						Point vlLoc = new Point(Math.Max(minVersionLeft, nameLabel.Right + Ui.Px(this, 12)), vl.Top);
						if (vl.Location != vlLoc) vl.Location = vlLoc;
					}
					if (!vl.AutoSize) vl.AutoSize = true;
					Size vlMax = new Size(Math.Max(1, maxRight - vl.Left), 0);
					if (vl.MaximumSize != vlMax) vl.MaximumSize = vlMax;
				}

				int y = Ui.Px(this, 34);
				if (nameLabel != null)
				{
					y = Math.Max(y, nameLabel.Bottom + gap);
				}
				if (versionLabel != null)
				{
					y = Math.Max(y, versionLabel.Bottom + gap);
				}

				string[] stackedNames = new string[]
				{
					"DescriptionLabel",
					"CreditMaintLabel",
					"DocumentationLinkLabel",
					"DocumentationLink",
					"RuntimeRequirementLabel",
					CcpNoticeLabelName
				};

				foreach (string controlName in stackedNames)
				{
					if (aboutPanel.Controls[controlName] is Label label)
					{
						if (!label.AutoSize) label.AutoSize = true;
						// The notice is a long block of legal text: it takes the panel's width, not the 460 px the short lines keep, so that it
						// is the fewest lines and the page fits the host at the default size without a scroll bar
						int labelRight = controlName == CcpNoticeLabelName ? noticeRight : maxRight;
						Size maxSz = new Size(Math.Max(1, labelRight - label.Left), 0);
						if (label.MaximumSize != maxSz) label.MaximumSize = maxSz;
						Point loc = new Point(label.Left, y);
						if (label.Location != loc) label.Location = loc;
						y = label.Bottom + gap;
					}
				}

				// The labels the layout just placed, never Visible (an unshown form reports false for every control): the page asks for the
				// lowest label bottom, so the host scrolls instead of clipping the notice that the stack puts last
				int maxBottom = 0;
				foreach (Control placed in aboutPanel.Controls)
				{
					if (placed is Label)
					{
						maxBottom = Math.Max(maxBottom, placed.Bottom);
					}
				}

				Control aboutTopPanel = this.AboutTabPage.Controls["AboutTopFlowPanel"];
				int panelChrome = aboutPanel.Height - aboutPanel.ClientSize.Height;
				int requiredPageHeight = (aboutTopPanel?.Height ?? 0) + panelChrome + maxBottom + gap + this.AboutTabPage.Padding.Vertical;
				this.AboutTabPage.MinimumSize = new Size(Ui.Px(this, 515), Math.Max(Ui.Px(this, 345), requiredPageHeight));
			}
			finally
			{
				this._updatingAboutLayout = false;
			}

			// The host sizes the page in front and decides its scroll bar from this minimum: when what the page asks changes without the
			// host being resized (a language change), it is told, so a bar the old minimum asked for goes away with it
			if (!this._syncingAboutHost && minBeforePass != this.AboutTabPage.MinimumSize && this.HostedPage() == this.AboutTabPage)
			{
				this.SyncAboutHost(this.AboutTabPage);
			}
		}

		// One host pass may follow a changed minimum; the pass it starts neither asks for another nor repeats itself, so the two layouts
		// never call each other more than once, even at a width where the wrap flips the minimum each time
		private bool _syncingAboutHost;

		private void SyncAboutHost(UserControl page)
		{
			this._syncingAboutHost = true;
			try
			{
				this.LayoutPageInHost(page);
			}
			finally
			{
				this._syncingAboutHost = false;
			}
		}

		private void RegisterAllPages()
		{
			this._pages.Clear();
			this._pageLocaleKeys.Clear();
			this._pageDefaultTitles.Clear();

			// Page 1: General (what is per profile: switching, performance, EVE windows)
			this.RegisterProfileGeneralPage();

			// Page 2: Characters
			this.RegisterCharactersPage();

			// Page 3: Previews
			this.RegisterPage(this.ThumbnailTabPage, "ThumbnailTabPage", "Previews");
			if (this.ThumbnailTabPage != null)
			{
				this.ThumbnailTabPage.Resize += (s, e) => this.UpdatePreviewsLayout();
				if (this.ThumbnailTabPage.Controls["ThumbnailSettingsPanel"] is Panel thumbnailPanel)
				{
					thumbnailPanel.Resize += (s, e) => this.UpdatePreviewsLayout();
				}
			}

			// Page 4: Overlay
			this.RegisterPage(this.OverlayTabPage, "OverlayTabPage", "Overlay");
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

			// Page 6: Profiles
			this._profilesPage ??= new UserControl { Name = "ProfilesTabPage" };
			this.RegisterPage(this._profilesPage, "ProfilesTabPage", "Profiles");

			// Page 7: Setup (what is app-wide; the page key is still GeneralTabPage)
			this.RegisterPage(this.GeneralTabPage, "GeneralTabPage", "Setup");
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

			this.RegisterPage(this.AboutTabPage, "AboutTabPage", "About");
			if (this.AboutTabPage?.Controls["AboutPanel"] is Panel aboutPanel)
			{
				aboutPanel.Controls.Add(this.CreateCcpNoticeLabel());
				aboutPanel.BringToFront();
				aboutPanel.Resize += (s, e) => this.UpdateAboutLayout();
				this.UpdateAboutLayout();
			}

			// The window starts on Setup, the one page built at start-up (plan 9.2 rule 1); the presenter moves it to General when it is first shown
			this.AttachPagesHitTest();
			this.RefreshNavListTitles();
			if (this._navList.Items.Count > 0)
			{
				this._navList.SelectedIndex = this._pageLocaleKeys.IndexOf("GeneralTabPage");
			}
			if (this._pages.Count > 0)
			{
				this.ActivatePage(this._pageLocaleKeys.IndexOf("GeneralTabPage"));
			}
		}

		private void RegisterPage(UserControl page, string keySuffix, string defaultTitle)
		{
			if (page == null)
			{
				return;
			}
			this._pages.Add(page);
			this._pageLocaleKeys.Add(keySuffix);
			this._pageDefaultTitles.Add(defaultTitle ?? keySuffix);
		}

		public void RefreshNavListTitles()
		{
			this._suppressNavEvents = true;
			this._navList.BeginUpdate();
			this._navList.Items.Clear();

			for (int i = 0; i < this._pages.Count; i++)
			{
				string key = $"MainForm.ContentTabControl.{this._pageLocaleKeys[i]}";
				string defaultTitle = (i < this._pageDefaultTitles.Count) ? this._pageDefaultTitles[i] : this._pageLocaleKeys[i];
				string title = LocalizationExtensions.GetString(key, defaultTitle);
				this._navList.Items.Add(title);
			}

			// The list names the page the window shows, and none while it shows none. Not the index it had: with nothing selected
			// that was page 0, highlighted while the window showed another page, and a pick of it then changed no index and showed
			// nothing (earlier it ended EVE-O). The events are off, so this switches no page
			this._navList.SelectedIndex = this.HostedPageIndex();
			this._navList.EndUpdate();
			this.ApplyNavMetrics();
			this.RefreshNavPinText();
			this._suppressNavEvents = false;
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

		private void SelectNextPage(bool forward)
		{
			if (this._navList == null || this._navList.Items.Count == 0)
			{
				return;
			}

			int current = this._navList.SelectedIndex;
			int count = this._navList.Items.Count;
			int next = forward ? ((current + 1) % count) : ((current - 1 + count) % count);
			this._navList.SelectedIndex = next;
		}

		public void RestoreWindowPlacement(Point location, Size size, bool minimized)
		{
			// Restore size if valid, clamped to minimums and screen bounds
			if (size.Width > 0 && size.Height > 0)
			{
				Size wanted = this.WithoutOldAutomaticSize(size);
				int targetWidth = Math.Max(this.MinimumSize.Width, wanted.Width);
				int targetHeight = Math.Max(this.MinimumSize.Height, wanted.Height);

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
