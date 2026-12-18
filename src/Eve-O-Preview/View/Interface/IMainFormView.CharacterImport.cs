using System;
using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// What is known about a character the import found (settings GUI plan 4.8 item 2): its client is open now, it is on the
	// Characters page already (a setting, the launcher's names or an earlier import), it has no name yet, or it is new
	public enum CharacterImportRowStatus
	{
		NoName,
		OpenNow,
		OnThePage,
		New
	}

	// Where the ESI name lookup stands (plan 4.8 item 3). Off: the lookup setting is off. Asking: a request is on its way, or
	// the next one is due. Done: every id ESI could be asked for has a name. NotKnown: ESI was asked and does not know some
	// ids. Failed: the last request got no usable answer (offline, a limit, a bad answer); it is tried again later
	public enum CharacterImportLookupPhase
	{
		Off,
		Asking,
		Done,
		NotKnown,
		Failed
	}

	// One row of the import panel: a character id found under a server folder, as the presenter shows it to the view
	public sealed class CharacterImportRowView
	{
		public CharacterImportRowView(long id, string tenant, string name, IReadOnlyList<string> folders, CharacterImportRowStatus status, bool ticked)
		{
			this.Id = id;
			this.Tenant = tenant ?? string.Empty;
			this.Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
			this.Folders = folders ?? Array.Empty<string>();
			this.FoundIn = string.Join(", ", this.Folders);
			this.Status = status;
			this.Ticked = ticked;
		}

		public long Id { get; }
		public string Tenant { get; }
		// The character's name, or null while it has none
		public string Name { get; }
		// The settings_* folders (the launcher's groups) the id was found in, without the prefix, sorted
		public IReadOnlyList<string> Folders { get; }
		// The folders as one text: "Default, Quality"
		public string FoundIn { get; }
		public CharacterImportRowStatus Status { get; }
		// The view changes it as the user ticks; the presenter is told of every change (CharacterImportTicksChanged)
		public bool Ticked { get; set; }

		public bool HasName => this.Name != null;
		// Open and known characters are ticked and can't be unticked: they are on the page already
		public bool IsLocked => (this.Status == CharacterImportRowStatus.OpenNow) || (this.Status == CharacterImportRowStatus.OnThePage);
		public ImportedCharacterEntry Key => new ImportedCharacterEntry(this.Id, this.Tenant);
	}

	// Everything the import panel shows, pushed whole by the presenter (plan 4.8): before the listing (Listed false), the
	// listing's counts, the rows, and where the name lookup stands
	public sealed class CharacterImportState
	{
		// Look was clicked and the folders were listed
		public bool Listed { get; set; }
		// The folder the listing starts from, for the "nothing found" text
		public string RootPath { get; set; } = string.Empty;
		// The folders are being listed (off the UI thread): the Look button waits and the status says so
		public bool Scanning { get; set; }
		// The listing stopped at its limits: not every folder was visited
		public bool ListTruncated { get; set; }
		public int FileNameCount { get; set; }
		public int FolderCount { get; set; }
		public bool LookupOn { get; set; }
		public int NamedCount { get; set; }
		public int TotalCount { get; set; }
		public CharacterImportLookupPhase Phase { get; set; }
		// How many names are being asked for (Asking), or how many ids ESI does not know (NotKnown)
		public int AskingCount { get; set; }
		public int NotKnownCount { get; set; }
		public IReadOnlyList<CharacterImportRowView> Rows { get; set; } = Array.Empty<CharacterImportRowView>();

		public int CharacterCount => this.Rows.Count;
	}

	// One character of a configuration file, as the Add character dialog's Import from config file tab lists it: its title, the per-client
	// settings the file holds for it (by their profile key names, which the tab words as the page names them), its key, and whether it is on
	// the Characters page already
	public sealed class CharacterFileEntry
	{
		public CharacterFileEntry(string title, IReadOnlyList<string> savedIn, Keys hotkey, bool onThePage)
		{
			this.Title = title ?? string.Empty;
			this.SavedIn = savedIn ?? Array.Empty<string>();
			this.Hotkey = hotkey;
			this.OnThePage = onThePage;
		}

		public string Title { get; }
		public IReadOnlyList<string> SavedIn { get; }
		public Keys Hotkey { get; }
		public bool OnThePage { get; }
	}

	public partial interface IMainFormView
	{
		// Import from config file: a file picked with Browse… or a path typed; the presenter reads its characters and
		// shows them (ShowCharacterFile), or says it can't be read (ShowCharacterFileUnreadable)
		Action<string> CharacterFileChosen { get; set; }
		// Its Bring in: the ticked titles, and whether their saved labels, hotkeys and per-character settings come with them
		Action<IReadOnlyList<string>, bool> CharacterFileBringInRequested { get; set; }
		void ShowCharacterFile(string path, IReadOnlyList<CharacterFileEntry> rows);
		// line: the line the file stopped being readable at, where known
		void ShowCharacterFileUnreadable(int? line);
		// The question before characters already on the page take a file's settings: true to overwrite them
		bool PromptOverwriteCharacters(IReadOnlyList<string> titles);

		// "Import characters…" on the Setup page or the Characters page
		Action CharacterImportRequested { get; set; }
		// The panel's Look button: nothing is listed before it (only when the user starts it)
		Action CharacterImportLookRequested { get; set; }
		// The panel's "Look up these names via CCP's ESI now", shown while the game log features are refused: their door (the lookup
		// has no switch of its own)
		Action CharacterImportLookupRequested { get; set; }
		// The rows ticked after a tick changed (a row, a folder group, Tick all named, Untick all): every ticked key
		Action<IReadOnlyList<ImportedCharacterEntry>> CharacterImportTicksChanged { get; set; }
		// (id, tenant, name): a name typed into the Name cell of a row without one
		Action<long, string, string> CharacterImportNameTyped { get; set; }
		// Bring in: the ticked, named rows go to the Characters page
		Action CharacterImportBringInRequested { get; set; }
		// Continue without the rest: the ticked rows without a name are left out, the named ones brought in, the lookup stops
		Action CharacterImportContinueRequested { get; set; }
		// The dialog closed (any way)
		Action CharacterImportClosed { get; set; }

		// Shows the import dialog until the user closes it, starting from this state (nothing listed)
		void ShowCharacterImport(CharacterImportState state);
		// The panel's state, pushed whole; does nothing while the dialog is not open
		void SetCharacterImport(CharacterImportState state);
		// Closes the open import dialog (after Bring in or Continue)
		void CloseCharacterImport();
		// The Characters page after Bring in (plan 4.8 item 6): shows the page, selects the first new row and says how many were added
		void ShowCharactersImported(int count, string firstTitle);
	}
}
