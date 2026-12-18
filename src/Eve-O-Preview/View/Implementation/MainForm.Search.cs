using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// Settings search (settings GUI plan 3.9 and 10.11 P5, step 13a part 2: the top bar's drawn search, shell-top-bar-search.html). The magnifier puts the
	// box in its place with the caret in it (SearchBoxElement, SettingsShell). Each keystroke ranks the SettingControls registry with SettingsSearch and
	// lists the results ("page › setting", the page named as its side-menu item) in the drawn popup under the box, "No settings found" when the word finds
	// none. Enter or a click opens the page, scrolls to the control and focuses it (for a setting inside the CPU cores… or Login screens… window of the
	// General page, opens that window on top of the page and focuses the control in it); an Advanced result turns the Advanced switch on. Esc closes the
	// box; the window hidden to the tray closes it. No keyboard shortcut: wants Ctrl+F left for other uses.
	public partial class MainForm
	{
		private const int SearchPageOrderUnknown = 999;

		private List<SettingsSearchEntry> _searchEntries;
		private Dictionary<SettingsSearchEntry, SettingControlEntry> _searchControls;
		private readonly List<SettingsSearchEntry> _searchHits = new List<SettingsSearchEntry>();
		// The entry of each result the box showed last for a word, in its order: kept while the box closes, which it does before it says which
		// result was chosen (SearchBoxElement.Choose)
		private List<SettingsSearchEntry> _shownSearchEntries = new List<SettingsSearchEntry>();
		private Control _searchFocusRequest;

		/// <summary>The top bar's search box (shown in the magnifier's place while the search is open).</summary>
		public SearchBoxElement SearchField => this.ShownShell?.SearchBox;

		public bool SearchOpen => this.SearchField?.Visible == true;
		public IReadOnlyList<SettingsSearchEntry> SearchHits => this._searchHits;

		// The results of the word typed last, as the box lists them ("page › setting"), one per hit
		public IReadOnlyList<SearchResult> SearchResults { get; private set; } = Array.Empty<SearchResult>();

		// The control the search last asked to take the focus. An unshown form cannot give a control the focus, so the
		// tests read this request instead.
		public Control SearchFocusRequest => this._searchFocusRequest;

		// The window hidden to the tray closes the box with its results, or they would still be open when it comes back
		private void CloseSearchWhenHidden()
		{
			this.VisibleChanged += (s, e) =>
			{
				if (!this.Visible && this.SearchOpen)
				{
					this.CloseSearch();
				}
			};
		}

		internal void OpenSearch()
		{
			this.SearchField?.Open();
		}

		internal void CloseSearch()
		{
			if (this.SearchOpen)
			{
				this.SearchField.Close();
			}
		}

		// The shell's search tells the window what was typed, opened or closed (a language change builds the shell again: bound again)
		private void BindSearch(SettingsShell shell)
		{
			shell.SearchQueryChanged = query => this.UpdateSearchResults();
			shell.SearchResultChosen = this.SearchResultChosen;
			shell.SearchClosed = this.SearchClosed;
		}

		// The box closed (Esc, a result opened, or the window hidden): no hit is kept
		private void SearchClosed()
		{
			this._searchHits.Clear();
		}

		// A result of the box was opened (Enter or a click): its place among the results the box listed
		private void SearchResultChosen(int index)
		{
			if (index >= 0 && index < this._shownSearchEntries.Count)
			{
				this.ChooseSearchEntry(this._shownSearchEntries[index]);
			}
		}

		// Opens the page of a result, scrolls to its control and focuses it. An Advanced result turns the Advanced switch on
		// first, through the checkbox, so that its handler saves the switch as a click does.
		internal void ChooseSearchResult(int index)
		{
			if ((index >= 0) && (index < this._searchHits.Count))
			{
				this.ChooseSearchEntry(this._searchHits[index]);
			}
		}

		private void ChooseSearchEntry(SettingsSearchEntry entry)
		{
			if (this._searchControls == null || !this._searchControls.TryGetValue(entry, out SettingControlEntry setting))
			{
				return;
			}

			this.CloseSearch();
			if (setting.WindowName == SettingControlEntry.LoginScreensWindow)
			{
				// A setting of the Login screens window (L13): the General item is in front behind it, the window opens with the control focused
				this.ShowMenuItem(SettingsShell.GeneralItem, null);
				this.ShowLoginScreensWindow(setting.ControlName);
				return;
			}

			if (MainForm.SearchItemOf(entry.PageName) == SettingsShell.GeneralItem)
			{
				this.ShowGeneralSearchHit(setting.ControlName);
				return;
			}

			if (MainForm.SearchItemOf(entry.PageName) == SettingsShell.ProfilesItem)
			{
				this.ShowProfilesSearchHit(setting.ControlName);
				return;
			}

			if (MainForm.SearchItemOf(entry.PageName) == SettingsShell.IntelItem)
			{
				this.ShowIntelSearchHit(setting.ControlName);
				return;
			}

			if (MainForm.SearchItemOf(entry.PageName) == SettingsShell.PreviewsItem)
			{
				this.ShowPreviewsSearchHit(setting.ControlName);
				return;
			}

			if (MainForm.SearchItemOf(entry.PageName) == SettingsShell.CycleGroupsItem)
			{
				// A setting of the selected cycle group: the Cycle groups item comes to the front with its control focused
				this.ShowCycleGroupsWindow(-1, setting.ControlName);
				return;
			}

			int pageIndex = this.SearchPageIndex(entry.PageName);
			if (pageIndex < 0)
			{
				return;
			}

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
				// A setting inside the Setup page's Preferences and look or EVE-O files and logs window: the page is open behind, the window
				// opens on top of it with the control focused
				this.ShowSearchWindow(setting);
				return;
			}

			if (setting.IsOtherWindow)
			{
				this.ShowOtherWindow(setting.ControlName);
				return;
			}

			if ((setting.PageName == "CharactersTabPage") && this.FocusCharacterPanelControl(setting.ControlName))
			{
				// One character's setting in the Settings column: the column shows a character, and the control is focused there
				return;
			}

			if ((setting.PageName == "CharactersTabPage") && (setting.ControlName == "AvailableCharactersTabPage") && (this._charactersTabs != null))
			{
				// The character order is the order of the Available characters tab: the tab comes to the front (its choice leaves the Other
				// programs tab and picks it), and its rows are focused
				this.BringCharactersTabToFront(this._availableCharactersTabPage);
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
				// The Place column is the Cycle groups tab's: the tab comes to the front (its choice leaves the Other programs tab)
				this.BringCharactersTabToFront(this._cycleGroupsTabPage);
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
			if (setting.WindowName == SettingControlEntry.LoginScreensWindow)
			{
				this.ShowLoginScreensWindow(setting.ControlName);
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
		}

		// The word typed changed: its results, ranked, in the box's popup
		private void UpdateSearchResults()
		{
			if (!this.SearchOpen)
			{
				return;
			}

			SearchBoxElement field = this.SearchField;
			this._searchHits.Clear();
			this.SearchResults = Array.Empty<SearchResult>();
			if (field.Value.Length == 0)
			{
				// The word cleared (the box closing clears it too): no results, and the last word's stay known until the box says which was chosen
				field.Results = Array.Empty<SearchResult>();
				return;
			}

			this.EnsureSearchEntries();
			foreach (SettingsSearchResult hit in SettingsSearch.SearchWithScores(this._searchEntries, field.Value))
			{
				this._searchHits.Add(hit.Entry);
			}

			List<SearchResult> shown = this._searchHits.Select(this.SearchResultOf).ToList();
			this._shownSearchEntries = this._searchHits.ToList();
			this.SearchResults = shown;
			// The box opens its results' popup over a window on screen only (SearchResultsPopup.ShowBelow): a window never shown shows none
			field.Results = shown;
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
			// The settings and the controls that explain something (the Previews page's "All mouse actions…"), the drawn Profiles page's
			// two settings included (06 B46)
			foreach (SettingControlEntry setting in SettingControls.SearchEntries.Where(entry => MainForm.SearchItemOf(entry.PageName) >= 0))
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

		// A result as the box lists it: the page as its side-menu item names it, the setting's label ("(advanced)" after an Advanced one)
		private SearchResult SearchResultOf(SettingsSearchEntry entry)
		{
			string text = entry.Label;
			if (entry.IsAdvanced)
			{
				text += " " + LocalizationExtensions.GetString("MainForm.SearchAdvancedSuffix", "(advanced)");
			}

			return new SearchResult(this.SearchPageTitle(entry.PageName), text);
		}

		// A page's name in the results: the text of the side-menu item that hosts it (the Overlay page's is Previews)
		private string SearchPageTitle(string pageName)
		{
			int item = MainForm.SearchItemOf(pageName);
			IReadOnlyList<MenuItemElement> items = this._shell.Menu.Items;
			return (item >= 0 && item < items.Count) ? items[item].Text : pageName;
		}

		// The side-menu item a setting's page stands under: the Profiles card's two settings keep the page name they were registered on
		// (ProfilesTabPage, which the drawn page 06 replaced) and stand under the Profiles item (06 B46); the Intel page's settings keep
		// theirs (IntelTabPage, which the drawn page 05 replaced) and stand under the Intel item (05 D48); the Previews page's theirs
		// (ThumbnailTabPage, which the drawn Previews page replaced) and stand under the Previews item; the drawn Cycle groups page's stand
		// under the Cycle groups item
		private static int SearchItemOf(string pageName)
		{
			return string.Equals(pageName, MainForm.ProfileGeneralTab, StringComparison.Ordinal) ? SettingsShell.GeneralItem
				: string.Equals(pageName, MainForm.ProfilesSearchPageName, StringComparison.Ordinal) ? SettingsShell.ProfilesItem
				: string.Equals(pageName, MainForm.IntelPage, StringComparison.Ordinal) ? SettingsShell.IntelItem
				: string.Equals(pageName, SettingControls.PreviewsPageName, StringComparison.Ordinal) ? SettingsShell.PreviewsItem
				: string.Equals(pageName, SettingControls.CycleGroupsPageName, StringComparison.Ordinal) ? SettingsShell.CycleGroupsItem
				: SettingsShell.ItemOf(pageName);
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

		// The results of equal rank in the side menu's order of the pages
		private int SearchPageOrder(string pageName)
		{
			int item = MainForm.SearchItemOf(pageName);
			return (item >= 0) ? item + 1 : SearchPageOrderUnknown;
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
	}
}
