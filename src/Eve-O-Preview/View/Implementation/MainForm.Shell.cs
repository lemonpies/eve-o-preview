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
		public UserControl GetPage(int index) => (index >= 0 && index < this._pages.Count) ? this._pages[index] : null;
		public Panel PageHost => this._pageHost;
		public ListBox NavList => this._navList;
		public ComboBox ActiveProfileComboBox => this._activeProfileComboBox;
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

		private void InitShell()
		{
			this.FormBorderStyle = FormBorderStyle.Sizable;
			this.MaximizeBox = true;
			this.MinimumSize = new Size(Ui.MinimumWindowWidth, Ui.MinimumWindowHeight);
			this.AutoScaleMode = AutoScaleMode.Dpi;
			this.ClientSize = new Size(Ui.DefaultWindowWidth, Ui.DefaultWindowHeight);

			// Top bar: Room for search box on left, Active profile on right
			this._topBarPanel = new Panel
			{
				Name = "TopBarPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(Ui.TopBarHeight),
				Padding = new Padding(Ui.Gap, 4, Ui.Gap, 4)
			};

			this._activeProfileTopLabel = new Label
			{
				Name = "ActiveProfileTopLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ActiveProfileLabel", "Active profile:"),
				AutoSize = true,
				Anchor = AnchorStyles.Top | AnchorStyles.Right
			};

			this._activeProfileComboBox = new ComboBox
			{
				Name = "ActiveProfileComboBox",
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = this.LogicalToDeviceUnits(160),
				Anchor = AnchorStyles.Top | AnchorStyles.Right
			};

			int comboRight = this.ClientSize.Width - this.LogicalToDeviceUnits(Ui.Gap);
			this._activeProfileComboBox.Location = new Point(comboRight - this._activeProfileComboBox.Width, this.LogicalToDeviceUnits(6));
			this._activeProfileTopLabel.Location = new Point(this._activeProfileComboBox.Left - this._activeProfileTopLabel.PreferredWidth - this.LogicalToDeviceUnits(4), this.LogicalToDeviceUnits(9));

			this._activeProfileComboBox.SelectedIndexChanged += (s, e) =>
			{
				if (!this._suppressProfileComboEvents && this._activeProfileComboBox.SelectedItem != null)
				{
					this.ProfileActivateRequested?.Invoke(this._activeProfileComboBox.SelectedItem.ToString());
				}
			};

			this._topBarPanel.Controls.Add(this._activeProfileTopLabel);
			this._topBarPanel.Controls.Add(this._activeProfileComboBox);

			// Footer: "Saved hh:mm:ss" / "Saving paused"
			this._footerPanel = new Panel
			{
				Name = "FooterPanel",
				Dock = DockStyle.Bottom,
				Height = this.LogicalToDeviceUnits(Ui.FooterHeight),
				Padding = new Padding(this.LogicalToDeviceUnits(Ui.Gap), 2, this.LogicalToDeviceUnits(Ui.Gap), 2)
			};

			this._saveStatusLabel = new Label
			{
				Name = "SaveStatusLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.SavedAt", "Saved"),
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

			// Add controls in reverse dock order so Fill claims remaining client area
			this.Controls.Add(this._pageHost);
			this.Controls.Add(this._navList);
			this.Controls.Add(this._footerPanel);
			this.Controls.Add(this._topBarPanel);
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
			page.Dock = DockStyle.Fill;
			this._pageHost.Controls.Add(page);
			this._pageHost.ResumeLayout(true);

			if (page.Name == "HotkeysTabPage" && this._hotkeyRowsPanel != null)
			{
				this.PushSelectedCycleGroupDetailRequested?.Invoke();
			}
		}

		private void RegisterAllPages()
		{
			this._pages.Clear();
			this._pageLocaleKeys.Clear();

			// 10 pages in Step 1a
			this.RegisterPage(this.GeneralTabPage, "GeneralTabPage", "General");
			this.RegisterPage(this.ThumbnailTabPage, "ThumbnailTabPage", "Thumbnails");
			this.RegisterPage(this.ZoomTabPage, "ZoomTabPage", "Zoom");
			this.RegisterPage(this.OverlayTabPage, "OverlayTabPage", "Overlay");
			this.RegisterPage(this.ClientsTabPage, "ClientsTabPage", "Active Clients");
			this.RegisterPage(this.LanguageTabPage, "LanguageTabPage", "Language");
			this.RegisterPage(this.AboutTabPage, "AboutTabPage", "About");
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
		}

		private void RefreshNavListTitles()
		{
			this._suppressNavEvents = true;
			int currentIndex = this._navList.SelectedIndex;
			this._navList.BeginUpdate();
			this._navList.Items.Clear();

			for (int i = 0; i < this._pages.Count; i++)
			{
				string key = $"MainForm.ContentTabControl.{this._pageLocaleKeys[i]}";
				string title = LocalizationExtensions.GetString(key, this._pageLocaleKeys[i]);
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

		// Keyboard navigation: Ctrl+Tab and Ctrl+Shift+Tab move between pages (SHOULD-10)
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

			this.SuspendLayout();
			this.RecreateHandle();
			this.RestoreWindowPlacement(loc, sz, false);
			this.SelectedPageIndex = page;
			if (MainForm.NeedsDarkThemeFallback() && this.IsEffectiveDarkTheme())
			{
				this.ApplyDarkFallbackTheme();
			}
			this.ResumeLayout(true);
		}
	}
}
