using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Layout;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The Characters item shows the drawn page 03 on a canvas of its own, as the Cycle groups item shows 04: the record draws the whole window,
	// the shell round its page. The page shows the rows as the presenter pushes them (SetCharacters) and hands each edit on through the
	// presenter's entry points: the Label and Hotkey cells, the three ticks, the gear's More settings window and the bin. Its dialogs are the
	// drawn Add character and Add application dialogs (MainForm.CharactersDialogs.cs) and its More settings window (MainForm.CharactersMoreSettings.cs)
	public partial class MainForm
	{
		private const string EvePrefix = "EVE - ";

		private Canvas _charactersCanvas;
		private SettingsShell _charactersShell;
		private CharactersPage _charactersView;
		// The rows and the cycle groups' names as the presenter last pushed them (04 shows the groups' members from them too)
		private IReadOnlyList<CharacterRow> _characterRows = Array.Empty<CharacterRow>();
		private IReadOnlyList<string> _cycleGroupNames = Array.Empty<string>();
		private IReadOnlyList<(Keys Forward, Keys Backward, bool KeepPlace)> _cycleGroupHeaders = Array.Empty<(Keys, Keys, bool)>();
		// The row to select at the next push (the row an add made)
		private string _selectCharacterOnPush;
		// The row the page had selected when it was last taken down (TakePagesDown), selected again when it is built anew, as _previewsTab
		// keeps the Previews item's tab
		private string _charactersSelectedTitle;
		// The Characters item's page holds rows older than the last push: a push while another item was shown fills it when it is shown
		// (ShowItemCanvas); and the row that push selects then
		private bool _charactersStale;
		private string _charactersStaleSelect;
		private IReadOnlyCollection<string> _clientHotkeysHeld = Array.Empty<string>();

		/// <summary>The Characters item's canvas: page 03's whole window (test seam).</summary>
		internal Canvas CharactersCanvas => this._charactersCanvas;

		/// <summary>The shell round the Characters page: its side menu and footer (test seam).</summary>
		internal SettingsShell CharactersShell => this._charactersShell;

		/// <summary>The drawn Characters page, built on the window's first show; a test of a window never shown has it built here (test seam).</summary>
		internal CharactersPage CharactersView
		{
			get
			{
				this.EnsureShell();
				this.FillStaleCharactersPage();
				return this._charactersView;
			}
		}

		/// <summary>The rows the presenter pushed last (test seam).</summary>
		internal IReadOnlyList<CharacterRow> CharacterRows => this._characterRows;

		public Action<string, bool> CharacterShowNameChanged { get; set; }
		public Action<string, string> CharacterLabelChanged { get; set; }
		public Action<string, bool> CharacterNeverAutoMinimizeChanged { get; set; }
		public Action<string> CharacterAddRequested { get; set; }
		public Action<List<string>> CycleGroupCreateRequested { get; set; }
		public Action CycleGroupsImportRequested { get; set; }
		public Action<int, int> CycleGroupMoveRequested { get; set; }
		public Action<string> CharacterForgetRequested { get; set; }
		public Action<string, bool> ThumbnailStateChanged { get; set; }
		public Action<string, bool> CharacterNoLoginSupportChanged { get; set; }

		public IReadOnlyList<(Keys Forward, Keys Backward, bool KeepPlace)> CycleGroupHeaders
		{
			get => this._cycleGroupHeaders;
			set
			{
				this._cycleGroupHeaders = value ?? Array.Empty<(Keys, Keys, bool)>();
				this.ShowCycleGroupsPage();
			}
		}

		// Builds the page with the shell round it, as BuildCycleGroupsCanvas builds 04, in the window's language
		private void BuildCharactersCanvas()
		{
			Canvas canvas = this._charactersCanvas;
			// The row selected now (a page built again in another language), else the one selected when the page was taken down
			this.KeepCharactersSelection();
			this._charactersView?.Detach();
			foreach (Element child in canvas.Root.Children.ToList())
			{
				canvas.Root.Remove(child);
			}

			canvas.Language = LocalizationExtensions.CurrentLanguage;
			ViewData view = CharactersPage.Data.View("page");
			canvas.WideForm = FormBlend.WideFormOf(CharactersPage.Data, view);
			this._charactersShell = SettingsShell.Around(canvas, view, texts =>
			{
				this._charactersView = CharactersPage.Build(canvas, view, texts);
				return this._charactersView.Built;
			});
			this._charactersShell.PageChosen = this.MenuItemChosen;
			this._charactersShell.MinimizeRequested = this.ClickMinimizeButton;
			this._charactersShell.CloseRequested = this.ClickCloseButton;
			this.BindSearch(this._charactersShell);
			if (this._shownMenuItem >= 0)
			{
				this._charactersShell.ShowItem(this._shownMenuItem);
			}

			this._charactersShell.ShowFooter(this._footer.Line, this._footer.Time, this._footer.Profile);
			this.BindCharactersPage(this._charactersView);
			bool addSelects = this._selectCharacterOnPush != null;
			this.ShowCharactersPage();
			// A page just built is filled, shown or not
			this.FillStaleCharactersPage();
			// The row selected before is selected again, unless this push selected the row an add made; a row no longer shown: the first
			if (!addSelects && (this._charactersSelectedTitle != null))
			{
				this._charactersView.SelectTitle(this._charactersSelectedTitle);
			}

			this.ShowItemCanvas();
		}

		// The page's acts as the presenter's character edits
		private void BindCharactersPage(CharactersPage page)
		{
			page.AddCharacterClicked = () => this.RunAfterClick(() => this.CharacterImportRequested?.Invoke());
			page.AddApplicationChosen = match => this.RunAfterClick(() => this.ShowAddApplication(match));
			page.LabelCommitted = (title, label) => this.CharacterLabelChanged?.Invoke(title, label);
			page.HotkeyChanged = (title, key) => this.ClientHotkeyChanged?.Invoke(title, key);
			page.NeverMinimizeChanged = (title, on) => this.CharacterNeverAutoMinimizeChanged?.Invoke(title, on);
			page.HidePreviewChanged = (title, on) => this.ThumbnailStateChanged?.Invoke(title, on);
			page.LoginScreenChanged = (title, on) => this.CharacterNoLoginSupportChanged?.Invoke(title, !on);
			page.MoreSettingsClicked = title => this.RunAfterClick(() => this.ShowCharacterMoreSettings(title));
			page.ForgetClicked = title => this.RunAfterClick(() => this.ForgetCharacterRow(title));
		}

		// The bin: the presenter decides (ForgetCharacter): an application window's entry is removed, a character is forgotten; it asks
		// first and names the cycle groups that hold the row either way
		private void ForgetCharacterRow(string title)
		{
			this.CharacterForgetRequested?.Invoke(title);
		}

		// A search hit on the page (SettingControls.Characters.cs names the places): a column focuses the selected row's cell; a setting of the
		// More settings window opens the selected row's window with its section open; Add character's tabs open its dialog, Add application its button's
		// menu; the Add character button itself is focused
		private void ShowCharactersSearchHit(string control)
		{
			this.ShowMenuItem(SettingsShell.CharactersItem);
			CharactersPage page = this._charactersView;
			if (page == null)
			{
				return;
			}

			string title = page.SelectedTitle;
			if (control.StartsWith(SettingControls.ColumnHit, StringComparison.Ordinal))
			{
				if (title != null && int.TryParse(control.Substring(SettingControls.ColumnHit.Length), out int column) && page.CellOf<Element>(title, column) is Element cell)
				{
					// the hit's mark shows, as a focus the keyboard moved
					this._charactersCanvas.KeyboardUsed();
					this._charactersCanvas.FocusElement(cell);
				}
			}
			else if (control.StartsWith(SettingControls.MoreSettingsHit, StringComparison.Ordinal))
			{
				string[] parts = control.Substring(SettingControls.MoreSettingsHit.Length).Split(new[] { ':' }, 2);
				if (title != null && int.TryParse(parts[0], out int section))
				{
					this.RunAfterClick(() => this.ShowCharacterMoreSettings(title, section, parts.Length > 1 ? parts[1] : null));
				}
			}
			else if (control.StartsWith(SettingControls.AddCharacterHit, StringComparison.Ordinal))
			{
				if (int.TryParse(control.Substring(SettingControls.AddCharacterHit.Length), out int tab))
				{
					this.RunAfterClick(() => this.ShowAddCharacterSearchHit(tab));
				}
			}
			else if (control == SettingControls.AddApplicationHit)
			{
				this.RunAfterClick(page.OpenAddApplicationMenu);
			}
			else if (page.Built.Elements.TryGetValue(control, out Element hit))
			{
				this._charactersCanvas.KeyboardUsed();
				this._charactersCanvas.FocusElement(hit);
			}
		}

		// The Characters item's page and the setup wizard's Step 2 while it shows: both show the rows as pushed
		private IEnumerable<CharactersPage> CharactersPages => new[] { this._charactersView, this._wizardCharacters }.Where(page => page != null);

		// The page the player acts on: the setup wizard's Step 2 while it shows (it is modal over the window), else the Characters item's
		private CharactersPage CharactersActing => this._wizardCharacters ?? this._charactersView;

		// The rows as the presenter last pushed them, onto the page; the row an add made selected. The setup wizard's Step 2 is on screen while
		// it is there; the item's page is filled only while its item is shown, else once when it is shown (FillStaleCharactersPage)
		private void ShowCharactersPage()
		{
			if (!this.CharactersPages.Any())
			{
				return;
			}

			string select = this._selectCharacterOnPush;
			this._selectCharacterOnPush = null;
			if (this._wizardCharacters != null)
			{
				this.FillCharactersPage(this._wizardCharacters, select);
			}

			if (this._charactersView == null)
			{
				return;
			}

			this._charactersStale = true;
			this._charactersStaleSelect = select ?? this._charactersStaleSelect;
			if (!this.AnotherItemShown(SettingsShell.CharactersItem))
			{
				this.FillStaleCharactersPage();
			}
		}

		// The item's page filled with the rows pushed while another item was shown, if any were
		private void FillStaleCharactersPage()
		{
			if (!this._charactersStale || this._charactersView == null)
			{
				return;
			}

			string select = this._charactersStaleSelect;
			(this._charactersStale, this._charactersStaleSelect) = (false, null);
			this.FillCharactersPage(this._charactersView, select);
		}

		private void FillCharactersPage(CharactersPage page, string select)
		{
			page.SetEntries(this._characterRows.Where(r => r.Kind != KnownCharacterKind.LoginScreens).Select(MainForm.EntryOf).ToList(), select);
			page.SetHeld(this._clientHotkeysHeld);
		}

		// The row selected on the item's page, or the one a push it hasn't taken yet selects, kept for the page built anew
		private void KeepCharactersSelection()
		{
			this._charactersSelectedTitle = this._charactersStaleSelect ?? this._charactersView?.SelectedTitle ?? this._charactersSelectedTitle;
			(this._charactersStale, this._charactersStaleSelect) = (false, null);
		}

		// A pushed row as the page shows it
		internal static CharacterEntry EntryOf(CharacterRow row)
		{
			bool application = row.Kind == KnownCharacterKind.OtherProgram;
			string name = application ? row.Label : MainForm.NameOf(row.Title);
			return new CharacterEntry(row.Title, name, application, row.IsOpen)
			{
				Label = row.ClientLabel ?? string.Empty,
				Hotkey = row.Hotkey,
				NeverMinimize = row.NeverAutoMinimize,
				HidePreview = row.HidePreview,
				LoginScreen = !row.Details.NoLoginSupport,
				Custom = MainForm.HasMoreSettings(row),
				CanForget = row.Details.CanForget,
			};
		}

		// A title's name as the page shows it: a character's without "EVE - "
		internal static string NameOf(string title)
		{
			return title != null && title.StartsWith(MainForm.EvePrefix, StringComparison.Ordinal) ? title.Substring(MainForm.EvePrefix.Length) : title;
		}

		// The row holds a value of the More settings window (the gear's mark): its Preview Mode, an override, a core mask, a saved place, a
		// hidden marker
		private static bool HasMoreSettings(CharacterRow row)
		{
			CharacterDetails d = row.Details;
			return d.PreviewMode != CharacterPreviewMode.Global || d.PreviewSize.HasValue || d.Opacity.HasValue || d.ZoomFactor.HasValue || d.ZoomAnchor.HasValue
				|| d.HighlightColor.HasValue || d.CoreMask != null || d.HasSavedPreviewPosition || !row.ShowName || d.HideSystemName || d.HideLabel
				|| d.HideHighlight || d.HideDamageMeter || d.HideWormholeClass || d.HideStatusMarkers || d.RefusedMarkers.Count > 0 || d.RefusedBleeds.Any(f => f != CharacterMoreSettings.NoBleedStatus);
		}

		public void SetCharacters(IReadOnlyList<CharacterRow> rows, IReadOnlyList<string> cycleGroupNames)
		{
			this._characterRows = rows ?? Array.Empty<CharacterRow>();
			this._cycleGroupNames = cycleGroupNames ?? Array.Empty<string>();
			this.ShowCycleGroupsPage();
			this.ShowCharactersPage();
			this.ShowRowsInMoreSettings();
		}

		public void SelectCharacterOnNextPush(string title)
		{
			this._selectCharacterOnPush = title;
		}

		// A Label cell being typed in keeps its text until it is committed; another profile's rows replace it. The typed text is dropped
		// first, so the cell's losing the focus (its blur commits) saves nothing into either profile
		public void CancelCharactersEdit()
		{
			foreach (CharactersPage page in this.CharactersPages)
			{
				page.DropTypedLabels();
			}

			// a cell that kept the focus would keep the old profile's text (CharactersPage.FillRow leaves the focused one alone)
			foreach (Canvas canvas in this.CharactersPages.Select(page => page.Canvas))
			{
				if (canvas.FocusedElement is TextFieldElement)
				{
					canvas.FocusElement(null);
				}
			}
		}

		// C9: a Hotkey cell refused a key (the cell keeps its old key, which the presenter pushes back): the line under the table, in the words
		// 04's boxes use; null takes it away
		public void ShowClientHotkeyRefusal(HotkeyRefusal refusal)
		{
			if (refusal == null)
			{
				this.CharactersActing?.ClearRefusal();
			}
			else
			{
				this.CharactersActing?.ShowRefusal(this.CycleGroupRefusalText(refusal, LocalizationExtensions.CurrentLanguage));
			}
		}

		// The rows whose key another program holds: their cells' refused look and the line under the table, kept for a page built again
		public void SetClientHotkeysHeld(IReadOnlyCollection<string> titles)
		{
			this._clientHotkeysHeld = titles ?? Array.Empty<string>();
			foreach (CharactersPage page in this.CharactersPages)
			{
				page.SetHeld(this._clientHotkeysHeld);
			}
		}

		// A key the presenter set on a row (a refused key put back, a key taken from another row): the row as pushed shows it at the next push
		public void SetClientHotkey(string title, Keys hotkey)
		{
			CharacterRow row = this._characterRows.FirstOrDefault(r => r.Title == title);
			if (row != null)
			{
				row.Hotkey = hotkey;
				this.ShowCharactersPage();
			}
		}
	}
}
