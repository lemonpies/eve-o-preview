using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// Settings search (settings GUI plan 3.9 and 10.11 P5, step 13a part 2). A magnifier button in the top bar, left of the Active profile
	// picker, opens a text box beside it with the cursor in it. Each keystroke ranks the SettingControls registry with SettingsSearch and lists
	// the best results (page › label) under the box. Enter or a click opens the page, scrolls to the control and focuses it (for a setting inside
	// the CPU cores… or Login screens… window of the General page, opens that window on top of the page and focuses the control in it); an
	// Advanced result turns the Advanced switch on. No keyboard shortcut: wants Ctrl+F left for other uses.
	public partial class MainForm
	{
		private const string SearchPageSeparator = " › ";
		private const int SearchBoxLogicalWidth = 200;
		private const int SearchResultsLogicalMinWidth = 320;
		private const int SearchPageOrderUnknown = 999;

		private Control _searchButton;
		private TextBox _searchBox;
		private ListBox _searchResultList;
		private List<SettingsSearchEntry> _searchEntries;
		private Dictionary<SettingsSearchEntry, SettingControlEntry> _searchControls;
		private readonly List<SettingsSearchEntry> _searchHits = new List<SettingsSearchEntry>();
		private Control _searchFocusRequest;
		private bool _searchOpen;
		private SearchOutsideClickFilter _searchOutsideClickFilter;

		public Control SearchButton => this._searchButton;
		public TextBox SearchBox => this._searchBox;
		public ListBox SearchResultList => this._searchResultList;
		public bool SearchOpen => this._searchOpen;
		public IReadOnlyList<SettingsSearchEntry> SearchHits => this._searchHits;

		// The control the search last asked to take the focus. An unshown form cannot give a control the focus, so the
		// tests read this request instead.
		public Control SearchFocusRequest => this._searchFocusRequest;

		internal void InitSearch()
		{
			this._searchButton = new SearchIconButton
			{
				Name = "SearchSettingsButton",
				Size = new Size(this.ScaleLogical(28), this.ScaleLogical(24))
			};
			this._searchButton.Click += (s, e) => this.OpenSearch();

			this._searchBox = new TextBox
			{
				Name = "SearchSettingsBox",
				Visible = false,
				TabStop = true
			};
			this._searchBox.TextChanged += (s, e) => this.UpdateSearchResults();
			this._searchBox.KeyDown += (s, e) => this.OnSearchBoxKeyDown(e);

			// The window hidden to the tray closes the box with its list, or they would still be open when it comes back
			this.VisibleChanged += (s, e) =>
			{
				if (!this.Visible && this._searchOpen)
				{
					this.CloseSearch();
				}
			};

			if (this._topBarPanel != null)
			{
				this._topBarPanel.Controls.Add(this._searchButton);
				this._topBarPanel.Controls.Add(this._searchBox);
			}
		}

		internal void RefreshSearchLocalization()
		{
			if (this._searchButton == null)
			{
				return;
			}

			string text = LocalizationExtensions.GetString("MainForm.SearchSettings", "Search settings");
			this._searchButton.AccessibleName = text;
			this._searchBox.AccessibleName = text;
			this._searchBox.PlaceholderText = text;
			if (this._chromeToolTip != null)
			{
				this._chromeToolTip.SetToolTip(this._searchButton, text);
			}
		}

		// Places the search button, and the box while it is open, left of the profile label. Returns the left edge that the
		// window title must stay left of. Called from UpdateChromeTopBarLayout.
		internal int LayoutSearchControls(int profileLabelX, int topBarHeight, int edge)
		{
			if ((this._searchButton == null) || (this._searchBox == null))
			{
				return profileLabelX;
			}

			int gap = this.ScaleLogical(Ui.Gap);
			int buttonWidth = this.ScaleLogical(28);
			int buttonHeight = this.ScaleLogical(24);
			int buttonX = Math.Max(0, profileLabelX - gap - buttonWidth);
			int buttonY = Math.Max(edge, (topBarHeight - buttonHeight) / 2);
			this._searchButton.Bounds = new Rectangle(buttonX, buttonY, buttonWidth, buttonHeight);
			int leftEdge = buttonX;

			if (this._searchOpen)
			{
				int boxWidth = Math.Min(this.ScaleLogical(SearchBoxLogicalWidth), Math.Max(0, buttonX - gap));
				int boxX = Math.Max(0, buttonX - gap - boxWidth);
				int boxHeight = this._searchBox.Height;
				int boxY = Math.Max(edge, (topBarHeight - boxHeight) / 2);
				this._searchBox.Bounds = new Rectangle(boxX, boxY, boxWidth, boxHeight);
				leftEdge = boxX;
			}

			this.LayoutSearchResults();
			return leftEdge;
		}

		internal void OpenSearch()
		{
			if ((this._searchButton == null) || (this._searchBox == null))
			{
				return;
			}

			this._searchOpen = true;
			this._searchBox.Visible = true;
			this._searchBox.Clear();
			this.UpdateTopBarLayout();
			this.InstallSearchOutsideClickFilter();
			this.RequestSearchFocus(this._searchBox);
		}

		internal void CloseSearch()
		{
			if (this._searchBox == null)
			{
				return;
			}

			this._searchOpen = false;
			this.RemoveSearchOutsideClickFilter();
			this._searchHits.Clear();
			if (this._searchResultList != null)
			{
				this._searchResultList.Items.Clear();
				this._searchResultList.Visible = false;
			}

			this._searchBox.Clear();
			this._searchBox.Visible = false;
			this.UpdateTopBarLayout();
		}

		// Opens the page of a result, scrolls to its control and focuses it. An Advanced result turns the Advanced switch on
		// first, through the checkbox, so that its handler saves the switch as a click does.
		internal void ChooseSearchResult(int index)
		{
			if ((index < 0) || (index >= this._searchHits.Count) || (this._searchControls == null))
			{
				return;
			}

			SettingsSearchEntry entry = this._searchHits[index];
			if (!this._searchControls.TryGetValue(entry, out SettingControlEntry setting))
			{
				return;
			}

			int pageIndex = this.SearchPageIndex(entry.PageName);
			if (pageIndex < 0)
			{
				return;
			}

			this.CloseSearch();
			// Navigating to an advanced setting unchecks "Hide advanced options" (Checked = false) so advanced options are shown
			if (entry.IsAdvanced && !this.ShowAdvancedOptions && (this.ShowAdvancedCheckBox != null))
			{
				this.ShowAdvancedCheckBox.Checked = false;
			}

			this.SelectedPageIndex = pageIndex;
			if (SettingControls.ShowsOtherPrograms(setting))
			{
				// The programs and their entries had a page of their own until GUI G7 step 3: the Characters page's Other programs tab now
				this.ShowOtherProgramsTab();
			}

			if (setting.WindowName != null)
			{
				// A setting inside one of the small windows of the Characters page, or the Setup page's Preferences and look or EVE-O files
				// and logs window: the page is open behind, the window opens on top of it with the control focused
				this.ShowSearchWindow(setting);
				return;
			}

			if (setting.IsOtherWindow)
			{
				this.ShowOtherWindow(setting.ControlName);
				return;
			}

			if (setting.ControlName == "NavKeepOpenToggle")
			{
				// The toggle at the bottom of the page list: focused as by the keyboard, so the list opens to show it
				this.RunKeyboardNavigation(() =>
				{
					this.RequestSearchFocus(this._navPinToggle);
					return true;
				});
				return;
			}

			if ((setting.PageName == "CharactersTabPage") && this.FocusCharacterPanelControl(setting.ControlName))
			{
				// One character's setting in the Settings column: the column shows a character, and the control is focused there
				return;
			}

			if ((setting.PageName == "CharactersTabPage") && (setting.ControlName == "AvailableCharactersTabPage") && (this._charactersTabs != null))
			{
				// The character order is the order of the Available characters tab: the tab comes to the front (the strip's change leaves the
				// Other programs tab and picks it), and its rows are focused
				if (this._charactersTabs.SelectedTab != this._availableCharactersTabPage)
				{
					this._charactersTabs.SelectedTab = this._availableCharactersTabPage;
				}
				else
				{
					this.ChooseCharactersView(false);
				}

				this.FocusCharactersColumn(MainForm.CharacterNameColumn);
				return;
			}

			UserControl page = this._pages[pageIndex];
			Control[] found = page.Controls.Find(setting.ControlName, true);
			if (found.Length > 0)
			{
				page.ScrollControlIntoView(found[0]);
				this.RequestSearchFocus(MainForm.SearchFocusTarget(found[0]));
			}
			else if (this.FocusCharactersColumn(setting.ControlName))
			{
				return;
			}
		}

		// The settings the grid still shows in columns: the hotkey and a member's place in its cycle group (the row's tick boxes and its
		// label are edited in the Settings column by design: FocusCharacterPanelControl)
		private bool FocusCharactersColumn(string controlName)
		{
			if (this._charactersGrid == null)
			{
				return false;
			}

			if ((controlName == MainForm.CharacterPlaceColumn) && !this.GroupsLayout && (this._cycleGroupNames.Count > 0))
			{
				// The Place column is the Cycle groups tab's: the tab comes to the front (the strip's change leaves the Other programs tab)
				if (this._charactersTabs.SelectedTab != this._cycleGroupsTabPage)
				{
					this._charactersTabs.SelectedTab = this._cycleGroupsTabPage;
				}
				else
				{
					this.ChooseCharactersView(true);
				}
			}

			if (!this._charactersGrid.Columns.Contains(controlName))
			{
				return false;
			}

			DataGridViewColumn column = this._charactersGrid.Columns[controlName];
			if (!column.Visible)
			{
				// No cycle group yet: the Place column is not shown, and the grid takes the focus
				this.RequestSearchFocus(this._charactersGrid);
				return true;
			}

			int rowIndex = Math.Max(0, this._charactersGrid.CurrentCell?.RowIndex ?? 0);
			if (this.GridItemAt(rowIndex)?.IsHeader ?? false)
			{
				// A section header of the Groups view holds no setting: the first character's row does
				rowIndex = this.FirstCharacterRowIndex();
			}

			if ((rowIndex >= 0) && (rowIndex < this._charactersGrid.RowCount))
			{
				this._charactersGrid.CurrentCell = this._charactersGrid[column.Index, rowIndex];
			}

			this.RequestSearchFocus(this._charactersGrid);
			return true;
		}

		private void ShowSearchWindow(SettingControlEntry setting)
		{
			if (setting.WindowName == SettingControlEntry.CoresWindow)
			{
				this.ShowCoresWindow(setting.ControlName);
			}
			else if (setting.WindowName == SettingControlEntry.LoginScreensWindow)
			{
				this.ShowLoginScreensWindow(setting.ControlName);
			}
			else if (setting.WindowName == SettingControlEntry.CycleGroupsWindow)
			{
				this.ShowCycleGroupsWindow(-1, setting.ControlName);
			}
			else if (setting.WindowName == SettingControlEntry.PreferencesWindow)
			{
				this.ShowPreferencesWindow(setting.ControlName);
			}
			else if (setting.WindowName == SettingControlEntry.FilesAndLogsWindow)
			{
				// Debug mode, in the Setup page's "EVE-O files and logs" window
				this.ShowFilesAndLogsWindow(setting.ControlName);
			}
			else if (setting.WindowName == SettingControlEntry.PreviewLayoutWindow)
			{
				this.ShowPreviewLayoutWindow(setting.ControlName);
			}
		}

		private void UpdateSearchResults()
		{
			if (!this._searchOpen || (this._searchBox == null))
			{
				return;
			}

			this.EnsureSearchEntries();
			this._searchHits.Clear();
			IReadOnlyList<SettingsSearchResult> ranked = SettingsSearch.SearchWithScores(this._searchEntries, this._searchBox.Text);
			ListBox list = this.EnsureSearchResultList();
			list.BeginUpdate();
			list.Items.Clear();
			foreach (SettingsSearchResult hit in ranked)
			{
				this._searchHits.Add(hit.Entry);
				list.Items.Add(this.SearchResultText(hit.Entry));
			}
			list.EndUpdate();

			if (this._searchHits.Count > 0)
			{
				list.SelectedIndex = 0;
			}
			this.LayoutSearchResults();
		}

		// The registry is read once, on the first search. Labels are read from the locale on each query, so a language
		// change is seen at once.
		private void EnsureSearchEntries()
		{
			if (this._searchEntries != null)
			{
				return;
			}

			this._searchEntries = new List<SettingsSearchEntry>();
			this._searchControls = new Dictionary<SettingsSearchEntry, SettingControlEntry>(ReferenceEqualityComparer.Instance);
			// The settings and the controls that explain something (the Previews page's "All mouse actions…")
			foreach (SettingControlEntry setting in SettingControls.SearchEntries)
			{
				SettingControlEntry source = setting;
				SettingsSearchEntry entry = new SettingsSearchEntry(
					jsonKey: source.PropertyName,
					pageName: source.PageName,
					isAdvanced: source.Level == SettingLevel.Advanced,
					getLabel: () => source.GetSearchLabel(LocalizationExtensions.GetString),
					getEnglishLabel: () => source.GetSearchLabel(LocalizationExtensions.GetEnglishString),
					getTooltip: () => source.GetSearchTooltip(LocalizationExtensions.GetString),
					getEnglishTooltip: () => source.GetSearchTooltip(LocalizationExtensions.GetEnglishString),
					getSynonyms: () =>
					{
						IReadOnlyList<string> synonyms = source.GetSearchSynonyms(LocalizationExtensions.GetString);
						return (synonyms.Count > 0) ? synonyms : source.GetSearchSynonyms(LocalizationExtensions.GetEnglishString);
					},
					pageOrder: this.SearchPageOrder(source.PageName));
				this._searchEntries.Add(entry);
				this._searchControls[entry] = source;
			}
		}

		private ListBox EnsureSearchResultList()
		{
			if (this._searchResultList == null)
			{
				this._searchResultList = new ListBox
				{
					Name = "SearchSettingsResults",
					BorderStyle = BorderStyle.FixedSingle,
					IntegralHeight = false,
					TabStop = false,
					Visible = false
				};
				this._searchResultList.MouseUp += (s, e) => this.OnSearchResultMouseUp(e);
				this.Controls.Add(this._searchResultList);
			}

			return this._searchResultList;
		}

		private void OnSearchResultMouseUp(MouseEventArgs e)
		{
			if (e.Button != MouseButtons.Left)
			{
				return;
			}

			this.ChooseSearchResult(this._searchResultList.IndexFromPoint(e.Location));
		}

		private void OnSearchBoxKeyDown(KeyEventArgs e)
		{
			switch (e.KeyCode)
			{
				case Keys.Escape:
					this.CloseSearch();
					this.RequestSearchFocus(this._searchButton);
					break;

				case Keys.Enter:
					this.ChooseSearchResult(this._searchResultList == null ? -1 : Math.Max(0, this._searchResultList.SelectedIndex));
					break;

				case Keys.Down:
					this.MoveSearchSelection(1);
					break;

				case Keys.Up:
					this.MoveSearchSelection(-1);
					break;

				default:
					return;
			}

			e.Handled = true;
			e.SuppressKeyPress = true;
		}

		private void MoveSearchSelection(int step)
		{
			if ((this._searchResultList == null) || (this._searchHits.Count == 0))
			{
				return;
			}

			int next = Math.Max(0, Math.Min(this._searchHits.Count - 1, this._searchResultList.SelectedIndex + step));
			this._searchResultList.SelectedIndex = next;
		}

		private string SearchResultText(SettingsSearchEntry entry)
		{
			string text = this.SearchPageTitle(entry.PageName) + SearchPageSeparator + entry.Label;
			if (entry.IsAdvanced)
			{
				text += " " + LocalizationExtensions.GetString("MainForm.SearchAdvancedSuffix", "(advanced)");
			}

			return text;
		}

		private string SearchPageTitle(string pageName)
		{
			int index = this.SearchPageIndex(pageName);
			if ((index >= 0) && (this._navList != null) && (index < this._navList.Items.Count))
			{
				return this._navList.Items[index].ToString();
			}

			return pageName;
		}

		private int SearchPageIndex(string pageName)
		{
			for (int i = 0; i < this._pages.Count; i++)
			{
				if (this._pages[i].Name == pageName)
				{
					return i;
				}
			}

			return -1;
		}

		private int SearchPageOrder(string pageName)
		{
			int index = this.SearchPageIndex(pageName);
			return (index >= 0) ? index + 1 : SearchPageOrderUnknown;
		}

		// Places the result list under the box, right-aligned to the search button and as wide as the box, on top of the page.
		private void LayoutSearchResults()
		{
			ListBox list = this._searchResultList;
			if ((list == null) || (this._searchButton == null) || (this._topBarPanel == null))
			{
				return;
			}

			if (!this._searchOpen || (this._searchHits.Count == 0))
			{
				list.Visible = false;
				return;
			}

			Point origin = this._topBarPanel.Location;
			int right = origin.X + this._searchButton.Right;
			int left = origin.X + this._searchBox.Left;
			int width = Math.Max(this.ScaleLogical(SearchResultsLogicalMinWidth), right - left);
			int height = (list.ItemHeight * this._searchHits.Count) + this.ScaleLogical(4);
			list.Bounds = new Rectangle(Math.Max(0, right - width), origin.Y + this._topBarPanel.Height, width, height);
			list.Visible = true;
			list.BringToFront();
		}

		// A container (the option-button panels, the anchor and colour panels, the core mask picker) takes no focus itself, so the
		// focus goes to what it holds: the checked option button, or else the first control in it that the user can act on
		internal static Control SearchFocusTarget(Control control)
		{
			if (!((control is Panel) || (control is ContainerControl) || (control is GroupBox)))
			{
				return control;
			}

			Control first = null;
			for (Control inner = control.GetNextControl(control, true); inner != null; inner = control.GetNextControl(inner, true))
			{
				if ((inner is RadioButton radio) && radio.Checked && radio.Enabled)
				{
					return radio;
				}

				bool actedOn = (inner.TabStop || (inner is ButtonBase) || (inner is ListControl) || (inner is UpDownBase) || (inner is TextBoxBase)) && !(inner is Label);
				if ((first == null) && actedOn && inner.Enabled)
				{
					first = inner;
				}
			}

			return first ?? control;
		}

		private void RequestSearchFocus(Control control)
		{
			this._searchFocusRequest = control;
			MainForm.FocusForSearch(control);
		}

		// The search puts the focus on the control. A hotkey box it puts the focus on waits for its key with the time limit, as after a
		// click: Focus gives the box nothing to tell the search from EVE-O's other focusing, so the search tells it
		private static void FocusForSearch(Control control)
		{
			control.Focus();
			(control as HotkeyInputControl)?.StartCaptureTimeLimit();
		}

		private void InstallSearchOutsideClickFilter()
		{
			if (this._searchOutsideClickFilter != null)
			{
				return;
			}

			this._searchOutsideClickFilter = new SearchOutsideClickFilter(this);
			Application.AddMessageFilter(this._searchOutsideClickFilter);
		}

		private void RemoveSearchOutsideClickFilter()
		{
			if (this._searchOutsideClickFilter == null)
			{
				return;
			}

			Application.RemoveMessageFilter(this._searchOutsideClickFilter);
			this._searchOutsideClickFilter = null;
		}

		// A click elsewhere in the window closes the box while it is empty; a box with text stays open (plan 3.9).
		// The close runs after the click is handled, so the click itself is not swallowed.
		internal void OnSearchOutsideClick(IntPtr handle)
		{
			if (!this._searchOpen || (this._searchBox == null) || (this._searchBox.TextLength > 0))
			{
				return;
			}

			Control target = Control.FromHandle(handle);
			if ((target == null) || (target.FindForm() != this))
			{
				return;
			}

			if ((target == this._searchButton) || (target == this._searchBox) || (target == this._searchResultList))
			{
				return;
			}

			this.BeginInvoke(new MethodInvoker(this.CloseSearch));
		}

		// The magnifier: drawn, so that no image asset is needed (plan 10.11 P5). A Control that acts as a button (Tab,
		// Space and Enter, a click), not a Button: the top bar's only Buttons are the window's own minimize and close.
		private sealed class SearchIconButton : Control
		{
			public SearchIconButton()
			{
				this.SetStyle(ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
				this.TabStop = true;
				this.BackColor = Color.Transparent;
				this.AccessibleRole = AccessibleRole.PushButton;
			}

			protected override void OnKeyDown(KeyEventArgs e)
			{
				base.OnKeyDown(e);
				if ((e.KeyCode == Keys.Enter) || (e.KeyCode == Keys.Space))
				{
					e.Handled = true;
					e.SuppressKeyPress = true;
					this.OnClick(EventArgs.Empty);
				}
			}

			protected override void OnGotFocus(EventArgs e)
			{
				base.OnGotFocus(e);
				this.Invalidate();
			}

			protected override void OnLostFocus(EventArgs e)
			{
				base.OnLostFocus(e);
				this.Invalidate();
			}

			protected override void OnPaint(PaintEventArgs pevent)
			{
				base.OnPaint(pevent);

				Graphics g = pevent.Graphics;
				SmoothingMode previous = g.SmoothingMode;
				g.SmoothingMode = SmoothingMode.AntiAlias;

				float width = this.ClientSize.Width;
				float height = this.ClientSize.Height;
				float side = Math.Min(width, height);
				float radius = side * 0.22f;
				float centerX = width * 0.44f;
				float centerY = height * 0.42f;
				float offset = radius * 0.71f;

				using (Pen pen = new Pen(this.ForeColor, Math.Max(1.5f, side / 12f)))
				{
					g.DrawEllipse(pen, centerX - radius, centerY - radius, radius * 2f, radius * 2f);
					g.DrawLine(pen, centerX + offset, centerY + offset, centerX + (side * 0.32f), centerY + (side * 0.32f));
				}

				g.SmoothingMode = previous;
				if (this.Focused)
				{
					ControlPaint.DrawFocusRectangle(g, new Rectangle(0, 0, this.ClientSize.Width - 1, this.ClientSize.Height - 1));
				}
			}
		}

		// Receives the window's mouse-button messages while the box is open (Application.AddMessageFilter). It reads them
		// only; it never handles or sends them.
		private sealed class SearchOutsideClickFilter : IMessageFilter
		{
			private const int WM_LBUTTONDOWN = 0x0201;
			private const int WM_RBUTTONDOWN = 0x0204;
			private const int WM_MBUTTONDOWN = 0x0207;
			private const int WM_NCLBUTTONDOWN = 0x00A1;
			private const int WM_NCRBUTTONDOWN = 0x00A4;

			private readonly MainForm _form;

			public SearchOutsideClickFilter(MainForm form)
			{
				this._form = form;
			}

			public bool PreFilterMessage(ref Message m)
			{
				if ((m.Msg == WM_LBUTTONDOWN) || (m.Msg == WM_RBUTTONDOWN) || (m.Msg == WM_MBUTTONDOWN) ||
					(m.Msg == WM_NCLBUTTONDOWN) || (m.Msg == WM_NCRBUTTONDOWN))
				{
					this._form.OnSearchOutsideClick(m.HWnd);
				}

				return false;
			}
		}
	}
}
