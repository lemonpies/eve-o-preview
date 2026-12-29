using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Import;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Layout;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// Page 03's dialogs: Add character (its three tabs, A1-A8) and Add application (D1), modal over the settings window, the presenter's
	// state pushed into them while they are open; the overwrite question (O1); and the questions the presenter asks before a character is
	// forgotten (G1) or an application's entry goes (G2), in the drawn critical dialog's shape with its red button
	public partial class MainForm
	{
		private const string CancelRow = "77dfd2135f";
		private const string ForgetRow = "03d5d80199";
		private const string RemoveRow = "e963907dac";
		private const string ForgetTitleRow = "c589077de7";
		private const string ForgetTextRow = "ec278dccd4";
		private const string ForgetGoesRow = "a3c2ceedac";
		private const string ForgetGroupsRow = "9827f4ff7f";
		private const string ForgetImportedRow = "f863163ffd";
		private const string ForgetOtherProfilesRow = "0d4023ffcb";
		private const string RemoveTitleRow = "6715c7c97f";
		private const string RemoveInGroupsRow = "544dd52a75";
		private const string RemovePlainRow = "c9318bc7a3";
		private const string RemoveLastRow = "0e51cb8a5a";
		private const string CycleGroupNameRow = "d8da6cb829";
		private const string SharedHotkeyRow = "f0c40ff41c";
		private const string SameAccountRow = "2c30ad5273";
		private const string StealHotkeyRow = "ad78802546";

		private CharactersAddCharacterDialog _addCharacter;
		private CharactersAddApplicationDialog _addApplication;
		private IReadOnlyList<OpenWindowRow> _openWindows = Array.Empty<OpenWindowRow>();
		private int _addCharacterTab;

		/// <summary>The Add character dialog open now, or null (test seam: a test reads it from inside the modal run).</summary>
		internal CharactersAddCharacterDialog OpenAddCharacter => this._addCharacter;

		/// <summary>The Add application dialog open now, or null (test seam).</summary>
		internal CharactersAddApplicationDialog OpenAddApplication => this._addApplication;

		public Action CharacterImportRequested { get; set; }
		public Action CharacterImportLookRequested { get; set; }
		public Action<IReadOnlyList<ImportedCharacterEntry>> CharacterImportTicksChanged { get; set; }
		public Action<long, string, string> CharacterImportNameTyped { get; set; }
		public Action CharacterImportBringInRequested { get; set; }
		public Action CharacterImportClosed { get; set; }
		public Action<string> CharacterFileChosen { get; set; }
		public Action<IReadOnlyList<string>, bool> CharacterFileBringInRequested { get; set; }
		public Action<EntryMatch> OpenWindowsRefreshRequested { get; set; }
		public Action OpenWindowsClosed { get; set; }
		public Action<string, string, bool> OpenWindowTicked { get; set; }

		public IReadOnlyList<OpenWindowRow> OpenWindows
		{
			get => this._openWindows;
			set
			{
				this._openWindows = value ?? Array.Empty<OpenWindowRow>();
				this._addApplication?.SetWindows(this._openWindows);
			}
		}

		// ------------------------------------------------------------------ Add character (A1-A8)

		public void ShowCharacterImport(CharacterImportState state)
		{
			int tab = this._addCharacterTab;
			this._addCharacterTab = 0;
			this.ShowAddCharacter(tab, state);
		}

		// A search hit inside Add character: the dialog opens on the hit's tab (the presenter opens it, as for the page's button)
		private void ShowAddCharacterSearchHit(int tab)
		{
			this._addCharacterTab = tab;
			this.CharacterImportRequested?.Invoke();
			this._addCharacterTab = 0;
		}

		/// <summary>
		/// The Add character dialog on a tab (Setup's Import characters and the page's Add character… open it on 4a). From the setup wizard, the
		/// file tab's "Also import the rest of my profile besides my characters" starts ticked, whatever the player chose for the game log features
		/// </summary>
		internal void ShowAddCharacter(int tab, CharacterImportState state)
		{
			if (this._addCharacter != null)
			{
				return;
			}

			string language = LocalizationExtensions.CurrentLanguage;
			using (CharactersAddCharacterDialog dialog = new CharactersAddCharacterDialog(language, null, tab, wholeProfile: this._wizard != null))
			{
				this._addCharacter = dialog;
				try
				{
					dialog.ShowAutomatic(state);
					dialog.ScanClicked = () => this.CharacterImportLookRequested?.Invoke();
					dialog.AutomaticTicksChanged = keys => this.CharacterImportTicksChanged?.Invoke(keys);
					dialog.NameTyped = (id, tenant, name) => this.CharacterImportNameTyped?.Invoke(id, tenant, name);
					dialog.AutomaticBringInClicked = () => this.CharacterImportBringInRequested?.Invoke();
					// Browse… (no path) opens Windows' open dialog over the dialog; a path typed goes as it is
					dialog.FileChosen = path =>
					{
						string chosen = path ?? this.PromptImportPathOver(dialog.Dialog);
						if (!string.IsNullOrWhiteSpace(chosen))
						{
							this.CharacterFileChosen?.Invoke(chosen);
						}
					};
					dialog.FileBringInClicked = (titles, wholeProfile) =>
					{
						this.CharacterFileBringInRequested?.Invoke(titles, wholeProfile);
						this.FollowProfileLanguage(dialog);
					};
					dialog.NameAdded = name => this.CharacterAddRequested?.Invoke(name);
					// Over the modal window up, never over itself (ModalWindowToOpenOver knows it as open now)
					dialog.Dialog.ShowOver(this.ModalWindowToOpenOver(dialog.Dialog) ?? this);
				}
				finally
				{
					this._addCharacter = null;
					this.CharacterImportClosed?.Invoke();
				}
			}
		}

		// A whole file brought in may set another language: the window is in it already, the open dialog and the wizard under it follow
		private void FollowProfileLanguage(CharactersAddCharacterDialog dialog)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			if (string.Equals(dialog.Canvas.Language, language, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			this._wizard?.SetLanguage(language);
			dialog.SetLanguage(language);
		}

		public void SetCharacterImport(CharacterImportState state)
		{
			this._addCharacter?.ShowAutomatic(state);
		}

		// Import keeps the dialog open (A6): its brought-in rows show "on the page" at the next push
		public void CloseCharacterImport()
		{
		}

		public void ShowCharactersImported(int count, string firstTitle)
		{
			if (firstTitle != null)
			{
				this.SelectCharacterOnNextPush(firstTitle);
				this.CharactersActing?.SelectTitle(firstTitle);
			}
		}

		/// <summary>4b's file read: its path, its characters, each ticked, on the page or not, and what a whole import of it brings.</summary>
		public void ShowCharacterFile(string path, IReadOnlyList<CharacterFileEntry> rows, ProfileImportReport report)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			this._addCharacter?.ShowFile(path, (rows ?? Array.Empty<CharacterFileEntry>())
				.Select(r => new CharacterFileRow(r.Title, MainForm.NameOf(r.Title), MainForm.SavedInWords(r, language), r.OnThePage, ticked: true)).ToList(), report);
		}

		// The rows 4b's "Saved in file" names a file's settings by: the table's columns, Hotkey with its key, and the More settings window's sections
		// ("Custom Preview" for the Custom Preview Settings section, as the drawing names it there), each once, in the page's order
		private static readonly (string Row, string[] Settings)[] SavedInRows =
		{
			("74341e3c27", new[] { "PerClientLabels" }),
			(HotkeyInFileRow, new[] { "ClientHotkey" }),
			("93af88053d", new[] { "PriorityClients" }),
			("1ab3bb000f", new[] { "DisableThumbnail" }),
			("48f88e92e0", new[] { "PerClientNoLoginSupport" }),
			("48c482a6b1", new[] { "PerClientPreventPreviews", "PerClientPreventPreviewColor", "PerClientPreventPreviewImage" }),
			("2b163f478b", new[] { "PerClientThumbnailSize", "PerClientOpacity", "PerClientZoomFactor", "PerClientZoomAnchor", "PerClientActiveClientHighlightColor" }),
			("47bfa5db6f", new[] { "PerClientCoreAffinity" }),
			("f2d420ca02", new[] { "FlatLayout", "PerClientLayout" }),
			("0bbf100b02", new[] { "PerClientHideName", "PerClientHideSystemName", "PerClientHideLabel", "PerClientHideHighlight", "PerClientHideDamageMeter", "PerClientHideWormholeClass",
				"PerClientHideStatusMarkers", "PerClientRefusedMarkers", "PerClientRefusedBleeds" }),
		};

		private const string HotkeyInFileRow = "cc50aff9b5";
		private const string HotkeyColumnRow = "22f6b6c33d";

		// The settings a forgotten character takes with it (their profile key names) in the page's own words, each once, in the page's order:
		// the rows 4b names a file's settings by, Hotkey as its column is called
		private static IEnumerable<string> SettingsWords(IEnumerable<string> settings, string language)
		{
			HashSet<string> held = new HashSet<string>(settings, StringComparer.Ordinal);
			return MainForm.SavedInRows.Where(row => row.Settings.Any(held.Contains))
				.Select(row => ProfilesPage.Row(row.Row == HotkeyInFileRow ? HotkeyColumnRow : row.Row, language));
		}

		private static IReadOnlyList<string> SavedInWords(CharacterFileEntry entry, string language)
		{
			HashSet<string> held = new HashSet<string>(entry.SavedIn, StringComparer.Ordinal);
			return MainForm.SavedInRows.Where(row => row.Settings.Any(held.Contains))
				.Select(row => row.Row == HotkeyInFileRow ? ProfilesPage.Row(row.Row, language, HotkeyDisplay.Format(entry.Hotkey)) : ProfilesPage.Row(row.Row, language))
				.ToList();
		}

		/// <summary>The overwrite question (O1) before characters already on the page are brought in again from a file: true to overwrite.</summary>
		public bool PromptOverwriteCharacters(IReadOnlyList<string> titles)
		{
			if (titles == null || titles.Count == 0)
			{
				return true;
			}

			using (DialogWindow dialog = new DialogWindow(string.Empty, DialogKind.Critical, Windowless.IconName.Warn))
			{
				dialog.DialogCanvas.Language = LocalizationExtensions.CurrentLanguage;
				CharactersImportOverwriteConfirmationWindow question = CharactersImportOverwriteConfirmationWindow.Host(dialog);
				question.ShowCharacters(titles.Select(MainForm.NameOf).ToList());
				bool overwrite = false;
				question.OverwriteClicked = () =>
				{
					overwrite = true;
					dialog.Close();
				};
				question.CancelClicked = () => dialog.Close();
				question.CloseXClicked = () => dialog.Close();
				dialog.ShowOver((IWin32Window)this._addCharacter?.Dialog ?? this.ModalWindowToOpenOver(null) ?? this);
				return overwrite;
			}
		}

		/// <summary>4b's file can't be read as a configuration file (G4): the drawn message, OK only.</summary>
		public void ShowCharacterFileUnreadable(int? line)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			string text = line.HasValue ? ProfilesPage.Row("b953793a6f", language, line.Value.ToString(System.Globalization.CultureInfo.CurrentCulture)) : ProfilesPage.Row("dab95d005a", language);
			EngineMessages.Show(EngineMessages.BuildMessage(ProfilesPage.Row("8aa76d4606", language), text, ProfilesPage.Row("9ce3bd4224", language), Windowless.IconName.Warn),
				(IWin32Window)this._addCharacter?.Dialog ?? this.ModalWindowToOpenOver(null) ?? this);
		}

		// ------------------------------------------------------------------ Add application (D1)

		// The page's Add application…, by the row of its menu: match says what the dialog lists and what a tick makes (the programs, or their
		// windows). The open windows read at once and every 3 s while the dialog is open, Refresh reads them at once; the presenter is told
		// when it closes, so it reads the windows' icons only while it is open (OpenWindowsClosed)
		private void ShowAddApplication(EntryMatch match)
		{
			if (this._addApplication != null)
			{
				return;
			}

			using (CharactersAddApplicationDialog dialog = new CharactersAddApplicationDialog(LocalizationExtensions.CurrentLanguage, null))
			using (Timer timer = new Timer { Interval = 3000 })
			{
				this._addApplication = dialog;
				try
				{
					dialog.RefreshClicked = () => this.OpenWindowsRefreshRequested?.Invoke(match);
					dialog.WindowTicked = (program, title, ticked) => this.RunAfterClick(() => this.OpenWindowTicked?.Invoke(program, title, ticked));
					timer.Tick += (sender, e) => this.OpenWindowsRefreshRequested?.Invoke(match);
					this.OpenWindowsRefreshRequested?.Invoke(match);
					dialog.SetWindows(this._openWindows);
					timer.Start();
					// over the window it opens over, never over itself: it counts as one of those windows from here on (ModalWindowToOpenOver)
					dialog.Dialog.ShowOver(this.ModalWindowToOpenOver(dialog.Dialog) ?? this);
				}
				finally
				{
					timer.Stop();
					this._addApplication = null;
					this.OpenWindowsClosed?.Invoke();
				}
			}
		}

		// ------------------------------------------------------------------ the questions (G1, G2)

		public bool PromptForgetCharacter(string label, IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows, IReadOnlyList<string> cycleGroups = null)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			List<string> lines = new List<string> { ProfilesPage.Row(ForgetTextRow, language, MainForm.NameOf(label)) };
			string goes = string.Join(", ", MainForm.SettingsWords((removed ?? Array.Empty<KeyValuePair<string, int>>()).Select(r => r.Key), language));
			if (goes.Length > 0)
			{
				lines.Add(ProfilesPage.Row(ForgetGoesRow, language, goes));
			}

			if (cycleGroups != null && cycleGroups.Count > 0)
			{
				lines.Add(ProfilesPage.Row(ForgetGroupsRow, language, string.Join(", ", cycleGroups.Select(g => ProfilesPage.Row(CycleGroupNameRow, language, g)))));
			}

			if (importedRows > 0)
			{
				lines.Add(ProfilesPage.Row(ForgetImportedRow, language));
			}

			lines.Add(ProfilesPage.Row(ForgetOtherProfilesRow, language));
			return this.AskQuestion(ProfilesPage.ResetToDefaultsDialog(language, ProfilesPage.Row(ForgetTitleRow, language), string.Join(" ", lines),
				ProfilesPage.Row(ForgetRow, language), ProfilesPage.Row(CancelRow, language)));
		}

		/// <summary>The question about a key other characters have, over the Characters page or the setup wizard's Step 2, titled as the Hotkey column.</summary>
		public SharedHotkeyAnswer PromptSharedHotkey(IReadOnlyList<string> characters)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			DialogWindow question = EngineMessages.BuildChoice(ProfilesPage.Row(HotkeyColumnRow, language),
				ProfilesPage.Row(SharedHotkeyRow, language, ListText.JoinIn(characters, language)),
				ProfilesPage.Row(SameAccountRow, language), ProfilesPage.Row(StealHotkeyRow, language), ProfilesPage.Row(CancelRow, language),
				Windowless.IconName.MenuCharacters);
			DialogResult answer = EngineMessages.Show(question, this.ModalWindowToOpenOver(null) ?? this);
			// The question closing gave the focus back to the cell's hidden box, which started a capture again (HotkeyInputControl.OnGotFocus), or
			// does so yet. The cell's key was taken, so its capture is over: the cell shows the answer's key
			this.CharactersActing?.EndHotkeyCapture();
			switch (answer)
			{
				case DialogResult.Yes:
					return SharedHotkeyAnswer.SameAccount;
				case DialogResult.No:
					return SharedHotkeyAnswer.Steal;
				default:
					return SharedHotkeyAnswer.Cancel;
			}
		}

		public bool PromptUntickOpenWindow(string entryName, IReadOnlyList<string> groupNames, string lastOfProgram)
		{
			return this.AskRemoveApplication(entryName, groupNames, lastOfProgram);
		}

		public bool PromptRemoveOtherProgramEntry(string entryName)
		{
			return this.AskRemoveApplication(entryName, null, null);
		}

		public bool PromptRemoveLastOtherProgramEntry(string entryName, string program)
		{
			return this.AskRemoveApplication(entryName, null, program);
		}

		// "Remove application?" (G2): the cycle groups that hold it, else "Remove {0}" with its name, and its program's last application said
		// where it applies
		private bool AskRemoveApplication(string entryName, IReadOnlyList<string> groupNames, string lastOfProgram)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			List<string> lines = new List<string>();
			if (groupNames != null && groupNames.Count > 0)
			{
				lines.Add(ProfilesPage.Row(RemoveInGroupsRow, language, entryName ?? string.Empty, string.Join(", ", groupNames.Select(g => ProfilesPage.Row(CycleGroupNameRow, language, g)))));
			}
			else
			{
				lines.Add(ProfilesPage.Row(RemovePlainRow, language, entryName ?? string.Empty));
			}

			if (!string.IsNullOrEmpty(lastOfProgram))
			{
				lines.Add(ProfilesPage.Row(RemoveLastRow, language, lastOfProgram));
			}

			string title = ProfilesPage.Row(RemoveTitleRow, language);
			return this.AskQuestion(ProfilesPage.ResetToDefaultsDialog(language, title, string.Join(" ", lines),
				ProfilesPage.Row(RemoveRow, language), ProfilesPage.Row(CancelRow, language)));
		}

		// ------------------------------------------------------------------ a new cycle group

		// Page 04's New asks the drawn dialog (B5-B10), on the Cycle groups item and on the setup wizard's Step 3: the only way a new group
		// is asked for (NewCycleGroupFromPage), so the old keys window with a name box went
		public NewCycleGroupChoice PromptNewCycleGroup(string genericName, int memberCount, Func<bool, Keys, Keys, bool> refuse, Func<string, string> nameProblem,
			Func<bool, Keys, Keys, HotkeyRefusal> drawnRefusal = null)
		{
			return this.PromptDrawnNewCycleGroup(genericName, nameProblem, drawnRefusal);
		}
	}
}
