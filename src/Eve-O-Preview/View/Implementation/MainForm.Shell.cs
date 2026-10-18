using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private Panel _topBarPanel;
		private Label _activeProfileTopLabel;
		private ComboBox _activeProfileComboBox;
		private ListBox _navList;
		private Panel _pageHost;
		private Panel _footerPanel;
		private Label _saveStatusLabel;

		private readonly List<UserControl> _pages = new List<UserControl>();
		private readonly List<string> _pageLocaleKeys = new List<string>();
		private readonly List<string> _pageDefaultTitles = new List<string>();
		private bool _suppressNavEvents;
		private bool _suppressProfileComboEvents;

		// Code-built pages (formerly TabPages)
		private UserControl _hotkeysPage;
		private UserControl _otherProgramsPage;
		private UserControl _profilesPage;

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
		public ComboBox ActiveProfileComboBox => this._activeProfileComboBox;
		public IReadOnlyList<UserControl> Pages => this._pages;
		public Label ActiveProfileTopLabel => this._activeProfileTopLabel;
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
				Height = this.LogicalToDeviceUnits(Ui.TopBarHeight),
				Padding = new Padding(this.LogicalToDeviceUnits(Ui.Gap), this.LogicalToDeviceUnits(4), this.LogicalToDeviceUnits(Ui.Gap), this.LogicalToDeviceUnits(4))
			};

			this._activeProfileTopLabel = new Label
			{
				Name = "ActiveProfileTopLabel",
				Text = LocalizationExtensions.GetString("MainForm.ActiveProfileLabel", "Active profile:"),
				AutoSize = true
			};

			this._activeProfileComboBox = new ComboBox
			{
				Name = "ActiveProfileComboBox",
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = this.LogicalToDeviceUnits(160)
			};

			this._activeProfileComboBox.SelectedIndexChanged += (s, e) =>
			{
				if (!this._suppressProfileComboEvents && this._activeProfileComboBox.SelectedItem != null)
				{
					this.ProfileActivateRequested?.Invoke(this._activeProfileComboBox.SelectedItem.ToString());
				}
			};

			this._topBarPanel.Controls.Add(this._activeProfileTopLabel);
			this._topBarPanel.Controls.Add(this._activeProfileComboBox);
			this._topBarPanel.Resize += (s, e) => this.UpdateTopBarLayout();
			this._topBarPanel.Layout += (s, e) => this.UpdateTopBarLayout();

			// Footer: "Saved hh:mm:ss" / "Saving paused"
			this._footerPanel = new Panel
			{
				Name = "FooterPanel",
				Dock = DockStyle.Bottom,
				Height = this.LogicalToDeviceUnits(Ui.FooterHeight),
				Padding = new Padding(this.LogicalToDeviceUnits(Ui.Gap), this.LogicalToDeviceUnits(2), this.LogicalToDeviceUnits(Ui.Gap), this.LogicalToDeviceUnits(2))
			};

			this._saveStatusLabel = new Label
			{
				Name = "SaveStatusLabel",
				Text = string.Empty,
				AutoSize = true,
				Location = new Point(this.LogicalToDeviceUnits(Ui.Gap), this.LogicalToDeviceUnits(4))
			};
			this._footerPanel.Controls.Add(this._saveStatusLabel);

			// Left nav list: one-line items with page names from locale
			this._navList = new ListBox
			{
				Name = "NavListBox",
				Dock = DockStyle.Left,
				Width = this.LogicalToDeviceUnits(Ui.NavListWidth),
				IntegralHeight = false,
				DrawMode = DrawMode.OwnerDrawFixed,
				ItemHeight = this.LogicalToDeviceUnits(28),
				BorderStyle = BorderStyle.None
			};
			this._navList.DrawItem += this.NavList_DrawItem;
			this._navList.SelectedIndexChanged += this.NavList_SelectedIndexChanged;

			// Page host: Dock = Fill, AutoScroll = true
			this._pageHost = new Panel
			{
				Name = "PageHostPanel",
				Dock = DockStyle.Fill,
				AutoScroll = true
			};
			this._pageHost.Resize += (s, e) => this.UpdatePageHostLayout();

			// Add controls in reverse dock order so Fill claims remaining client area
			this.Controls.Add(this._pageHost);
			this.Controls.Add(this._navList);
			this.Controls.Add(this._footerPanel);
			this.Controls.Add(this._topBarPanel);

			this.InitChrome();
			this.UpdateTopBarLayout();
		}

		private bool _updatingTopBarLayout;

		public void UpdateTopBarLayout()
		{
			if (this._updatingTopBarLayout || this._activeProfileComboBox == null || this._activeProfileTopLabel == null || this._topBarPanel == null)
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
			if (e.Index < 0 || e.Index >= this._navList.Items.Count)
			{
				return;
			}

			e.DrawBackground();

			string text = this._navList.Items[e.Index].ToString();
			Rectangle textRect = new Rectangle(
				e.Bounds.X + this.LogicalToDeviceUnits(8),
				e.Bounds.Y,
				e.Bounds.Width - this.LogicalToDeviceUnits(12),
				e.Bounds.Height);

			TextRenderer.DrawText(
				e.Graphics,
				text,
				e.Font,
				textRect,
				e.ForeColor,
				TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

			e.DrawFocusRectangle();
		}

		private void NavList_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (this._suppressNavEvents)
			{
				return;
			}

			this.ActivatePage(this._navList.SelectedIndex);
		}

		private void ActivatePage(int index)
		{
			if (index < 0 || index >= this._pages.Count)
			{
				return;
			}

			UserControl page = this._pages[index];
			if (this._pageHost.Controls.Count == 1 && this._pageHost.Controls[0] == page)
			{
				return;
			}

			this._pageHost.SuspendLayout();
			this._pageHost.Controls.Clear();
			page.Dock = DockStyle.None;
			page.Location = Point.Empty;
			this._pageHost.Controls.Add(page);
			this.UpdatePageHostLayout();
			this._pageHost.ResumeLayout(true);

			if (MainForm.NeedsDarkThemeFallback())
			{
				if (this.IsEffectiveDarkTheme())
				{
					this.ApplyDarkFallbackTheme(page);
				}
				else
				{
					this.ApplyLightFallbackTheme(page);
				}
			}
			else
			{
				MainForm.ApplyGridsSystemColorsIn(page);
			}

			if (page.Name == "HotkeysTabPage" && this._hotkeyRowsPanel != null)
			{
				this.PushSelectedCycleGroupDetailRequested?.Invoke();
			}
		}

		public void UpdatePageHostLayout()
		{
			if (this._pageHost == null || this._pageHost.Controls.Count == 0)
			{
				return;
			}

			UserControl page = this._pageHost.Controls[0] as UserControl;
			if (page == null)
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

			int minW = page.MinimumSize.Width > 0 ? page.MinimumSize.Width : this.LogicalToDeviceUnits(560);
			int minH = page.MinimumSize.Height > 0 ? page.MinimumSize.Height : this.LogicalToDeviceUnits(380);

			bool fitsWithoutScroll = (minW <= this._pageHost.Width) && (minH <= this._pageHost.Height);
			Size minScrollSize = fitsWithoutScroll ? Size.Empty : new Size(minW, minH);
			if (this._pageHost.AutoScrollMinSize != minScrollSize)
			{
				this._pageHost.AutoScrollMinSize = minScrollSize;
			}

			int availW = fitsWithoutScroll ? this._pageHost.Width : this._pageHost.ClientSize.Width;
			int availH = fitsWithoutScroll ? this._pageHost.Height : this._pageHost.ClientSize.Height;
			int targetW = Math.Max(minW, availW);
			int targetH = Math.Max(minH, availH);

			Size targetSize = new Size(targetW, targetH);
			if (page.Size != targetSize)
			{
				page.Size = targetSize;
			}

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

			if (page == this.AboutTabPage)
			{
				this.UpdateAboutLayout();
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

			if (generalPanel.Controls["StartTopFlowPanel"] is FlowLayoutPanel startTop &&
				generalPanel.Controls["StartColumnsPanel"] is Control startCols)
			{
				this._updatingGeneralLayout = true;
				try
				{
					this.UpdateStartPageLayout(generalPanel, startCols);
					generalPanel.PerformLayout();

					int maxBottom = 0;
					foreach (Control c in GetAllLeafControls(generalPanel))
					{
						if (c == this.TellLoginScreensApartHintLabel && (this.KeepCharacterAfterLogOffCheckBox?.Checked ?? true))
						{
							continue;
						}
						if (c == this._advancedSettingsDiffLabel && string.IsNullOrEmpty(this._advancedSettingsDiffLabel?.Text))
						{
							continue;
						}
						Point p = generalPanel.PointToClient(c.PointToScreen(Point.Empty));
						int b = p.Y + c.Height;
						if (b > maxBottom)
						{
							maxBottom = b;
						}
					}

					int borderHeight = Math.Max(2, generalPanel.Height - generalPanel.ClientSize.Height);
					int frameAndPaddingH = this.GeneralTabPage.Padding.Vertical + borderHeight;
					int innerPad = this.LogicalToDeviceUnits(4);

					int requiredPageHeight = maxBottom + innerPad + frameAndPaddingH;

					int baseMinW = this.LogicalToDeviceUnits(495);
					int baseMinH = this.LogicalToDeviceUnits(345);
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
				return;
			}

			this._updatingGeneralLayout = true;
			try
			{
				foreach (Control c in generalPanel.Controls)
				{
					if (c.AutoSize)
					{
						Size pref = c.PreferredSize;
						if (c.Size != pref)
						{
							c.Size = pref;
						}
					}
				}

				int rowGap = this.LogicalToDeviceUnits(2);
				int comboGap = this.LogicalToDeviceUnits(4);
				int themeGap = this.LogicalToDeviceUnits(6);

				CheckBox[] topCheckBoxes = new CheckBox[]
				{
					this.MinimizeToTrayCheckBox,
					this.EnableClientLayoutTrackingCheckBox,
					this.HideActiveClientThumbnailCheckBox,
					this.MinimizeInactiveClientsCheckBox,
					this.UnminimizeNextInCycleCheckBox
				};

				int prevBottom = 0;
				for (int i = 0; i < topCheckBoxes.Length; i++)
				{
					CheckBox cb = topCheckBoxes[i];
					if (cb == null) continue;
					if (i > 0 && cb.Top < prevBottom + rowGap)
					{
						cb.Location = new Point(cb.Left, prevBottom + rowGap);
					}
					prevBottom = cb.Bottom;
				}

				Control animLabel = generalPanel.Controls["animationStyleLabel"];
				Control capLabel = generalPanel.Controls["captionBarStyleLabel"];
				Control themeLabel = generalPanel.Controls["ThemeLabel"];
				int maxLabelRight = Math.Max(
					animLabel?.Right ?? 0,
					Math.Max(capLabel?.Right ?? 0, themeLabel?.Right ?? 0));
				int minComboLeft = maxLabelRight + this.LogicalToDeviceUnits(6);

				if (this.AnimationStyleCombo != null && animLabel != null)
				{
					int animLeft = Math.Max(this.AnimationStyleCombo.Left, minComboLeft);
					int animTop = Math.Max(this.AnimationStyleCombo.Top, prevBottom + comboGap);
					Point animLoc = new Point(animLeft, animTop);
					if (this.AnimationStyleCombo.Location != animLoc)
					{
						this.AnimationStyleCombo.Location = animLoc;
					}
					int labelY = animTop + Math.Max(0, (this.AnimationStyleCombo.Height - animLabel.Height) / 2);
					Point labelLoc = new Point(animLabel.Left, labelY);
					if (animLabel.Location != labelLoc)
					{
						animLabel.Location = labelLoc;
					}
					prevBottom = Math.Max(this.AnimationStyleCombo.Bottom, animLabel.Bottom);
				}

				if (this.CaptionOnClientsStyleCombo != null && capLabel != null)
				{
					int capLeft = Math.Max(this.CaptionOnClientsStyleCombo.Left, minComboLeft);
					int capTop = Math.Max(this.CaptionOnClientsStyleCombo.Top, prevBottom + comboGap);
					Point capLoc = new Point(capLeft, capTop);
					if (this.CaptionOnClientsStyleCombo.Location != capLoc)
					{
						this.CaptionOnClientsStyleCombo.Location = capLoc;
					}
					int labelY = capTop + Math.Max(0, (this.CaptionOnClientsStyleCombo.Height - capLabel.Height) / 2);
					Point labelLoc = new Point(capLabel.Left, labelY);
					if (capLabel.Location != labelLoc)
					{
						capLabel.Location = labelLoc;
					}
					prevBottom = Math.Max(this.CaptionOnClientsStyleCombo.Bottom, capLabel.Bottom);
				}

				CheckBox[] bottomCheckBoxes = new CheckBox[]
				{
					this.ShowThumbnailsAlwaysOnTopCheckBox,
					this.HideThumbnailsOnLostFocusCheckBox,
					this.EnablePerClientThumbnailsLayoutsCheckBox,
					this.CoreAffinityCheckBox,
					this.UseLazyMinimizeCheckBox,
					this.PriorityBoostFrontGpuCheckBox
				};

				for (int i = 0; i < bottomCheckBoxes.Length; i++)
				{
					CheckBox cb = bottomCheckBoxes[i];
					if (cb == null) continue;
					int gap = (i == 0) ? comboGap : rowGap;
					if (cb.Top < prevBottom + gap)
					{
						cb.Location = new Point(cb.Left, prevBottom + gap);
					}
					prevBottom = cb.Bottom;
				}

				if (this._themeComboBox != null)
				{
					int themeLeft = Math.Max(this._themeComboBox.Left, minComboLeft);
					int themeTop = Math.Max(this._themeComboBox.Top, prevBottom + themeGap);
					Point themeLoc = new Point(themeLeft, themeTop);
					if (this._themeComboBox.Location != themeLoc)
					{
						this._themeComboBox.Location = themeLoc;
					}
					if (themeLabel != null)
					{
						int labelY = themeTop + Math.Max(0, (this._themeComboBox.Height - themeLabel.Height) / 2);
						Point labelLoc = new Point(themeLabel.Left, labelY);
						if (themeLabel.Location != labelLoc)
						{
							themeLabel.Location = labelLoc;
						}
					}
				}

				Control[] leftControls = new Control[]
				{
					this.MinimizeToTrayCheckBox,
					this.EnableClientLayoutTrackingCheckBox,
					this.HideActiveClientThumbnailCheckBox,
					this.MinimizeInactiveClientsCheckBox,
					this.UnminimizeNextInCycleCheckBox,
					this.AnimationStyleCombo,
					this.CaptionOnClientsStyleCombo,
					this.ShowThumbnailsAlwaysOnTopCheckBox,
					this.HideThumbnailsOnLostFocusCheckBox,
					this.EnablePerClientThumbnailsLayoutsCheckBox,
					this.CoreAffinityCheckBox,
					this.UseLazyMinimizeCheckBox,
					this.PriorityBoostFrontGpuCheckBox,
					this._themeComboBox
				};

				int leftMaxRight = 0;
				foreach (Control lc in leftControls)
				{
					if (lc != null && lc.Right > leftMaxRight)
					{
						leftMaxRight = lc.Right;
					}
				}

				int minRightColX = leftMaxRight + this.LogicalToDeviceUnits(12);
				Control[] rightColControls = new Control[]
				{
					this.KeepCharacterAfterLogOffCheckBox,
					this.TellLoginScreensApartCheckBox,
					this.LoginScreensButton,
					this.LookUpCharacterNamesCheckBox
				};
				foreach (Control rc in rightColControls)
				{
					if (rc != null && rc.Left < minRightColX)
					{
						rc.Location = new Point(minRightColX, rc.Top);
					}
				}

				int minHintColX = minRightColX + this.LogicalToDeviceUnits(18);
				Control[] rightHintControls = new Control[]
				{
					this.TellLoginScreensApartHintLabel,
					this.LookUpCharacterNamesHintLabel
				};
				foreach (Control hc in rightHintControls)
				{
					if (hc != null && hc.Left < minHintColX)
					{
						hc.Location = new Point(minHintColX, hc.Top);
					}
				}

				int maxBottom = 0;
				int maxRight = 0;
				foreach (Control c in generalPanel.Controls)
				{
					if (c == this.TellLoginScreensApartHintLabel && (this.KeepCharacterAfterLogOffCheckBox?.Checked ?? true))
					{
						continue;
					}
					if (c.Bottom > maxBottom) maxBottom = c.Bottom;
					if (c.Right > maxRight) maxRight = c.Right;
				}

				int borderHeight = Math.Max(2, generalPanel.Height - generalPanel.ClientSize.Height);
				int borderWidth = Math.Max(2, generalPanel.Width - generalPanel.ClientSize.Width);
				int frameAndPaddingH = this.GeneralTabPage.Padding.Vertical + borderHeight;
				int frameAndPaddingW = this.GeneralTabPage.Padding.Horizontal + borderWidth;
				int innerPad = this.LogicalToDeviceUnits(4);

				int requiredPageHeight = maxBottom + innerPad + frameAndPaddingH;
				int requiredPageWidth = maxRight + innerPad + frameAndPaddingW;

				int baseMinW = Math.Max(this.LogicalToDeviceUnits(515), this.GeneralTabPage.MinimumSize.Width);
				int baseMinH = this.LogicalToDeviceUnits(345);
				int minW = Math.Max(baseMinW, requiredPageWidth);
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
			try
			{
				int padRight = this.LogicalToDeviceUnits(24);
				int maxRight = Math.Min(
					this.LogicalToDeviceUnits(460),
					Math.Max(this.LogicalToDeviceUnits(100), aboutPanel.ClientSize.Width - padRight));
				int gap = this.LogicalToDeviceUnits(4);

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
						int minVersionLeft = this.LogicalToDeviceUnits(155);
						Point vlLoc = new Point(Math.Max(minVersionLeft, nameLabel.Right + this.LogicalToDeviceUnits(12)), vl.Top);
						if (vl.Location != vlLoc) vl.Location = vlLoc;
					}
					if (!vl.AutoSize) vl.AutoSize = true;
					Size vlMax = new Size(Math.Max(1, maxRight - vl.Left), 0);
					if (vl.MaximumSize != vlMax) vl.MaximumSize = vlMax;
				}

				int y = this.LogicalToDeviceUnits(34);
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
					"RuntimeRequirementLabel"
				};

				foreach (string controlName in stackedNames)
				{
					if (aboutPanel.Controls[controlName] is Label label)
					{
						if (!label.AutoSize) label.AutoSize = true;
						Size maxSz = new Size(Math.Max(1, maxRight - label.Left), 0);
						if (label.MaximumSize != maxSz) label.MaximumSize = maxSz;
						Point loc = new Point(label.Left, y);
						if (label.Location != loc) label.Location = loc;
						y = label.Bottom + gap;
					}
				}
			}
			finally
			{
				this._updatingAboutLayout = false;
			}
		}

		private void RegisterAllPages()
		{
			this._pages.Clear();
			this._pageLocaleKeys.Clear();
			this._pageDefaultTitles.Clear();

			// Pages in Step 1
			this.RegisterPage(this.GeneralTabPage, "GeneralTabPage", "Start");
			if (this.GeneralTabPage != null)
			{
				this.GeneralTabPage.Resize += (s, e) => this.UpdateGeneralLayout();
				if (this.GeneralTabPage.Controls["GeneralSettingsPanel"] is Panel generalPanel)
				{
					generalPanel.Resize += (s, e) => this.UpdateGeneralLayout();
					generalPanel.Layout += (s, e) =>
					{
						this.UpdateGeneralLayout();
						if (this.CurrentPage == this.GeneralTabPage)
						{
							this.UpdatePageHostLayout();
						}
					};
				}
			}
			this.RegisterPage(this.ThumbnailTabPage, "ThumbnailTabPage", "Previews");
			if (this.ThumbnailTabPage != null)
			{
				this.ThumbnailTabPage.Resize += (s, e) => this.UpdatePreviewsLayout();
				if (this.ThumbnailTabPage.Controls["ThumbnailSettingsPanel"] is Panel thumbnailPanel)
				{
					thumbnailPanel.Resize += (s, e) => this.UpdatePreviewsLayout();
					thumbnailPanel.Layout += (s, e) =>
					{
						this.UpdatePreviewsLayout();
						if (this.CurrentPage == this.ThumbnailTabPage)
						{
							this.UpdatePageHostLayout();
						}
					};
				}
			}
			this.RegisterPage(this.OverlayTabPage, "OverlayTabPage", "Overlay");
			if (this.OverlayTabPage != null)
			{
				this.OverlayTabPage.Resize += (s, e) => this.UpdateOverlayLayout();
				if (this.OverlayTabPage.Controls["OverlaySettingsPanel"] is Panel overlayPanel)
				{
					overlayPanel.Resize += (s, e) => this.UpdateOverlayLayout();
					overlayPanel.Layout += (s, e) =>
					{
						this.UpdateOverlayLayout();
						if (this.CurrentPage == this.OverlayTabPage)
						{
							this.UpdatePageHostLayout();
						}
					};
				}
			}
			this.RegisterPage(this.ClientsTabPage, "ClientsTabPage", "Active Clients");
			this.RegisterPage(this.AboutTabPage, "AboutTabPage", "About");
			if (this.AboutTabPage?.Controls["AboutPanel"] is Panel aboutPanel)
			{
				aboutPanel.Resize += (s, e) => this.UpdateAboutLayout();
				aboutPanel.Layout += (s, e) => this.UpdateAboutLayout();
				this.UpdateAboutLayout();
			}
			if (this._hotkeysPage != null)
			{
				this.RegisterPage(this._hotkeysPage, "HotkeysTabPage", "Hotkeys");
			}
			if (this._otherProgramsPage != null)
			{
				this.RegisterPage(this._otherProgramsPage, MainForm.OtherProgramsTab, "Other Programs");
			}
			if (this._profilesPage != null)
			{
				this.RegisterPage(this._profilesPage, "ProfilesTabPage", "Profiles");
			}

			this.AttachPagesHitTest();
			this.RefreshNavListTitles();
			if (this._navList.Items.Count > 0)
			{
				this._navList.SelectedIndex = 0;
			}
			if (this._pages.Count > 0)
			{
				this.ActivatePage(0);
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
			int currentIndex = this._navList.SelectedIndex;
			this._navList.BeginUpdate();
			this._navList.Items.Clear();

			for (int i = 0; i < this._pages.Count; i++)
			{
				string key = $"MainForm.ContentTabControl.{this._pageLocaleKeys[i]}";
				string defaultTitle = (i < this._pageDefaultTitles.Count) ? this._pageDefaultTitles[i] : this._pageLocaleKeys[i];
				string title = LocalizationExtensions.GetString(key, defaultTitle);
				this._navList.Items.Add(title);
			}

			if (currentIndex >= 0 && currentIndex < this._navList.Items.Count)
			{
				this._navList.SelectedIndex = currentIndex;
			}
			else if (this._navList.Items.Count > 0)
			{
				this._navList.SelectedIndex = 0;
			}
			this._navList.EndUpdate();
			this._suppressNavEvents = false;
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
			int page = this.SelectedPageIndex;
			Point loc = this.CurrentWindowLocation;
			Size sz = this.CurrentWindowSize;
			bool minimized = this.IsCurrentlyMinimized;

			this.SuspendLayout();
			this.RecreateHandle();
			foreach (UserControl p in this._pages)
			{
				RecreateControlHandles(p);
			}
			this.RestoreWindowPlacement(loc, sz, minimized);
			this.SelectedPageIndex = page;
			if (MainForm.NeedsDarkThemeFallback())
			{
				if (this.IsEffectiveDarkTheme())
				{
					this.ApplyDarkFallbackTheme();
				}
				else
				{
					this.ApplyLightFallbackTheme();
				}
			}
			else
			{
				this.ApplyAllGridsSystemColors();
			}
			this.ResumeLayout(true);
		}

		private static readonly System.Reflection.MethodInfo RecreateHandleMethod =
			typeof(Control).GetMethod("RecreateHandle", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

		private static void RecreateControlHandles(Control control)
		{
			if (control.IsHandleCreated)
			{
				RecreateHandleMethod?.Invoke(control, null);
			}
			foreach (Control child in control.Controls)
			{
				RecreateControlHandles(child);
			}
		}

		private static IEnumerable<Control> GetAllLeafControls(Control parent)
		{
			foreach (Control child in parent.Controls)
			{
				if (child is Panel or GroupBox or TableLayoutPanel or FlowLayoutPanel)
				{
					if (child.Controls.Count == 0)
					{
						yield return child;
					}
					else
					{
						foreach (Control leaf in GetAllLeafControls(child))
						{
							yield return leaf;
						}
					}
				}
				else
				{
					yield return child;
				}
			}
		}
	}
}
