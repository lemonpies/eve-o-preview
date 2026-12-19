using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// One row of the Characters page (settings GUI plan 4): a title EVE-O knows, how the window labels it, what is known
	// about it, and its daily per-client settings. The presenter builds the rows from the configuration and pushes them
	// whole (SetCharacters); the view shows them in a grid in virtual mode and hands every edit back one at a time
	public sealed class CharacterRow
	{
		public CharacterRow(string title, string label, KnownCharacterKind kind, bool isOpen, bool hasSettings,
			string clientLabel, Keys hotkey, bool hidePreview, bool neverAutoMinimize, IReadOnlyList<int> cycleGroupPositions,
			CharacterDetails details = null, bool showName = true)
		{
			this.Title = title;
			this.Label = string.IsNullOrEmpty(label) ? title : label;
			this.Kind = kind;
			this.IsOpen = isOpen;
			this.HasSettings = hasSettings;
			this.ClientLabel = clientLabel ?? string.Empty;
			this.ShowName = showName;
			this.Hotkey = hotkey;
			this.HidePreview = hidePreview;
			this.NeverAutoMinimize = neverAutoMinimize;
			this.CycleGroupPositions = cycleGroupPositions ?? Array.Empty<int>();
			this.Details = details ?? new CharacterDetails();
		}

		// The key of every per-client setting: the window's title as EVE-O names it
		public string Title { get; }
		// How the window shows it: the title, or "Wanderer [chrome]" for another program's entry
		public string Label { get; }
		public KnownCharacterKind Kind { get; }
		public bool IsOpen { get; }
		public bool HasSettings { get; }
		// The character is an account's login-screen character (LoginScreenCharacters): a read-only mark in the Settings column. It is set
		// on the Login screens… window
		public bool IsLoginScreenCharacter { get; set; }

		// The daily settings; the view sets them as the user ticks a box of the Settings column or edits the hotkey cell, until the
		// presenter pushes the rows again
		// Show name: the preview shows the character's name (on unless the profile hides it)
		public bool ShowName { get; set; }
		// The character's own label (the row's Label column, edited in the Settings column; empty = none). Not Label, which is how the
		// window labels the title
		public string ClientLabel { get; set; }
		public Keys Hotkey { get; set; }
		public bool HidePreview { get; set; }
		public bool NeverAutoMinimize { get; set; }
		// One per cycle group, in the groups' order: 0 when not a member, else the place (from 1) in the group's cycle order
		public IReadOnlyList<int> CycleGroupPositions { get; }

		// The settings of the "Other…" window; never null. The view sets them as the user edits a control, until the
		// presenter pushes the rows again
		public CharacterDetails Details { get; }
	}

	// How a character's preview looks (PerClientPreventPreviews): no entry follows the global setting; an entry of true is a
	// plain colour in place of the picture, an entry of false is the live picture whatever the global setting says
	public enum CharacterPreviewMode
	{
		Global,
		PlainColor,
		Live
	}

	// The overrides of the "Other…" window that follow a global value while they are off (the preview mode has none).
	// Switching one on starts from the global value that applies at that moment, which the presenter reads from
	// the profile
	public enum CharacterOverride
	{
		PlainColor,
		HighlightColor,
		PreviewSize,
		ZoomAnchor,
		CoreMask,
		PreventPreviewImage
	}

	// What a reset of the More settings window takes out of a character's entries
	public enum CharacterResetScope
	{
		// Preview Mode, Custom Preview Settings, CPU Affinity and Custom Marker Settings
		All,
		CustomPreview,
		Markers
	}

	// The saved places the "Other…" window can reset
	public enum CharacterLayoutKind
	{
		// The preview's position (FlatLayout, PerClientLayout)
		PreviewPosition,
		// The client window's position and size (ClientLayout)
		WindowLayout
	}

	// The per-character settings of the "Other…" window (settings GUI plan 4.2, rows 7 to 13; 10.11 P16). Each override is "no entry" (null:
	// the global value applies) or an entry, which may equal the global value and is then still an entry. The Global...
	// members are the values that apply without an entry; they fill the control of an override that is off and the one just
	// switched on
	public sealed class CharacterDetails
	{
		public CharacterPreviewMode PreviewMode { get; set; }
		public Color? PlainColor { get; set; }
		public Color GlobalPlainColor { get; set; } = Color.Purple;
		// The overwrite's image file (PerClientPreventPreviewImage): the empty text is an entry of "the colour, no image"; null is no entry
		public string PreventPreviewImage { get; set; }
		public string GlobalPreventPreviewImage { get; set; } = string.Empty;
		public Color? HighlightColor { get; set; }
		public Color GlobalHighlightColor { get; set; } = Color.GreenYellow;
		public Size? PreviewSize { get; set; }
		public Size GlobalPreviewSize { get; set; } = new Size(384, 216);
		public ViewZoomAnchor? ZoomAnchor { get; set; }
		public ViewZoomAnchor GlobalZoomAnchor { get; set; } = ViewZoomAnchor.NW;
		// "0"/"1" per core as CoreAffinityMask reads it; the empty text is "All cores"; null is no entry
		public string CoreMask { get; set; }
		public string GlobalCoreMask { get; set; } = string.Empty;
		// A preview position is saved for the title (FlatLayout, PerClientLayout), and a client window layout (ClientLayout): each
		// can be reset in the window, which removes only this title's entry
		public bool HasSavedPreviewPosition { get; set; }
		public bool HasSavedWindowLayout { get; set; }
		// The saved places as the Characters page's settings column shows them. PreviewPosition is where the character's preview goes while
		// the character itself is in front (with EnablePerClientThumbnailLayouts off, the one place it has), or null when none is saved for
		// that; PreviewPositionCount is how many entries its Reset takes out, every client in front's own included, as PerClientLayouts says
		// whether there is one per client in front. WindowLayout is the saved client window (ClientLayout), or null
		public Point? PreviewPosition { get; set; }
		public int PreviewPositionCount { get; set; }
		public bool PerClientLayouts { get; set; }
		public Rectangle? WindowLayout { get; set; }
		public bool WindowLayoutMaximized { get; set; }
		// What the character's preview leaves out on top of the profile's game log boxes: the markers (names of GameLogFeature members),
		// the system name, and whether it is left out of login screen support. Never null; empty follows the profile
		public IReadOnlyList<string> RefusedMarkers { get; set; } = Array.Empty<string>();
		// The markers whose bleed the character's preview leaves out (names of GameLogFeature members); never null
		public IReadOnlyList<string> RefusedBleeds { get; set; } = Array.Empty<string>();
		public bool HideSystemName { get; set; }
		// The preview leaves the character's own label out, and the active client's highlight
		public bool HideLabel { get; set; }
		public bool HideHighlight { get; set; }
		// The character's own opacity in percent and zoom factor; null is no entry
		public int? Opacity { get; set; }
		public int GlobalOpacity { get; set; } = 100;
		public int? ZoomFactor { get; set; }
		public int GlobalZoomFactor { get; set; } = 2;
		// The preview's saved places, each with the client in front while it is used (null: the default layout's); never null
		public IReadOnlyList<KeyValuePair<string, Point>> SavedPlaces { get; set; } = Array.Empty<KeyValuePair<string, Point>>();
		public bool NoLoginSupport { get; set; }
		// Forget is offered: the client is not open and something of the title is saved (listed) to forget; or the row is an entry of
		// another program's window, open or not, which Forget takes away
		public bool CanForget { get; set; }
		// The character's game log is not read (the app-wide opt out, game-log design 4.1)
		public bool GameLogOptedOut { get; set; }
		// What another program's row is (GUI G7 step 2): its entry, or its windows without one; null for an EVE client's row
		public ApplicationDetails Application { get; set; }
	}

	// An application row of the Characters page (another program's window, GUI G7 step 2), for its "Other…" window: an entry of a
	// program of ExecutablesToPreview (the row's title is the entry's name), or a program's windows without an entry (the program's
	// name, on "every window"), or a window by its title, whose program the title doesn't tell
	public sealed class ApplicationDetails
	{
		// The program as the profile lists it (its process name), or null when the row is a window title (the program is found from
		// the open window when an entry is made for it)
		public string Program { get; set; }
		// A copy of the entry the row is, or null for windows without an entry. The window edits a copy of it and reports it whole
		public OtherProgramEntry Entry { get; set; }
		// The row is the program's name, which its windows without an entry share ("every window")
		public bool IsProgramWindows { get; set; }
		// The program's Preview setting (which of its windows get a preview), when Program is known; it applies to every window of the
		// program, not only to this row
		public OtherProgramPreview Preview { get; set; }
	}

	// The answer of the New group question (IMainFormView.PromptNewCycleGroup): the name typed (trimmed; empty: the generic name the
	// question offered), the keys as the keys window answers them (CycleGroupKeysChoice: two empty boxes give no keys) and whether the
	// group resumes where it left off
	public sealed class NewCycleGroupChoice
	{
		public NewCycleGroupChoice(string name, CycleGroupKeysChoice keys, bool keepPlace)
		{
			this.Name = (name ?? string.Empty).Trim();
			this.Keys = keys ?? CycleGroupKeysChoice.Skip;
			this.KeepPlace = keepPlace;
		}

		public string Name { get; }
		public CycleGroupKeysChoice Keys { get; }
		public bool KeepPlace { get; }
	}

	// One window of another program that is open now, as the Characters page's Other programs tab lists it: the program (its
	// process name), the window's title, and the name of the entry that takes the window (the tick), or null while none does. The
	// tab is a picker of what is open: the list is read afresh, not kept
	public sealed class OpenWindowRow
	{
		// What a drag from the tab carries for a window with no entry yet: the title behind this mark, which the presenter turns into
		// an entry before it adds it to the group dropped on. A window with an entry carries the entry's name, a row of the page
		public const string DragKeyOfUntickedPrefix = "\u0001window\u0001";

		public OpenWindowRow(string program, string title, string entryName)
		{
			this.Program = program ?? string.Empty;
			this.Title = title ?? string.Empty;
			this.EntryName = entryName;
		}

		public string Program { get; }
		public string Title { get; }
		public string EntryName { get; }
		public bool Ticked => this.EntryName != null;
		public string DragKey => this.Ticked ? this.EntryName : (OpenWindowRow.DragKeyOfUntickedPrefix + this.Title);
	}

	public partial interface IMainFormView
	{
		// The Other programs tab: the windows open now, pushed after each read. The view lists them by title, each with a tick. A property,
		// as the view's other pushes of plain data are: a method here would be classed as a dialog by the test view
		IReadOnlyList<OpenWindowRow> OpenWindows { get; set; }
		// The tab is in front (it was picked, the page was shown again, or its timer ticked): the presenter reads the open windows and
		// pushes them
		Action OpenWindowsRefreshRequested { get; set; }
		// (program, window title, ticked): the player ticked a window, which makes it an entry, or unticked it, which takes its entry away
		Action<string, string, bool> OpenWindowTicked { get; set; }
		// The question before an unticked window's entry is removed while cycle groups hold it: says what the groups keep. lastOfProgram
		// is the program that leaves the list with its last entry, else null. true: remove it
		bool PromptUntickOpenWindow(string entryName, IReadOnlyList<string> groupNames, string lastOfProgram);

		// The overwrite's image file of the Previews page (PreventPreviewImage; empty: none), beside its colour (PreventPreviewColor in
		// IMainFormView.cs). Here with the per-character overrides of the overwrite, which the "Other…" window below edits
		string PreventPreviewImage { get; set; }

		// The rows of the Characters page and the names of the cycle groups (the first column's rows). The hotkey column reports through
		// ClientHotkeyChanged, the Settings column's Hide preview box through ThumbnailStateChanged, the Place column through
		// CharacterCycleGroupPositionChanged
		void SetCharacters(IReadOnlyList<CharacterRow> rows, IReadOnlyList<string> cycleGroupNames);

		// Ends an edit that is open in the grid, and the settings panel's label box, without reporting its text: called before
		// the rows of another profile are pushed
		void CancelCharactersEdit();

		// The Characters page is on screen again (shown, or the window was activated while it is shown): the rows are those of
		// the last push, and the profile's global values or a preview's own size may have changed since
		Action CharactersRefreshRequested { get; set; }

		// (title, on): the Settings column's Show name box
		Action<string, bool> CharacterShowNameChanged { get; set; }
		// (title, label): the Settings column's label box; an empty label clears it
		Action<string, string> CharacterLabelChanged { get; set; }
		// (title, on): the Settings column's Never minimize box (PriorityClients)
		Action<string, bool> CharacterNeverAutoMinimizeChanged { get; set; }
		// The first column's Add character…: a character name typed in; its row is the title "EVE - <name>"
		Action<string> CharacterAddRequested { get; set; }
		// The row of this title is selected at the next push of the rows (the row an add made)
		void SelectCharacterOnNextPush(string title);
		// An entry for a program with no window open (an application row's Other… window): the new entry's name and what its window's
		// title contains (WindowTitle and AppWindow null, MoveSettings false); null if cancelled. nameProblem: why a name can't be an
		// entry's, or null
		NewEntryChoice PromptApplicationEntry(string program, string suggestedName, Func<string, string> nameProblem);
		// The group editor's "Add member…", and a drop of characters from the Available characters tab on a group of the first column:
		// (groupIndex, the titles picked or dropped, in the order they go to the end of the group)
		Action<int, List<string>> CycleGroupMembersAddRequested { get; set; }
		// New group: the first column's button, or a drop of characters on it (the header menus' "Add new group…"; previously took the menus
		// away), and page 04's + New. The titles the group starts with, in the order they go in (none for the button): the presenter asks
		// the one question (PromptNewCycleGroup) and makes the group
		Action<List<string>> CycleGroupCreateRequested { get; set; }
		// Import cycle groups: the first column's button. the presenter opens the Import cycle groups window on its config file tab
		// (ShowCycleGroupsImport); the first column's Import launch groups opens it on its launcher tab
		Action CycleGroupsImportRequested { get; set; }
		// the drawn Import cycle groups window, modal, on a tab, asking the presenter what source answers while it is open; it returns
		// when the player closes it
		void ShowCycleGroupsImport(CycleGroupsImportTab tab, CycleGroupsImportSource source);
		// A drag of a member's row and the bin: (title, the indexes of the groups the client is to be in); every group changed goes in one
		// request
		Action<string, List<int>> CharacterCycleGroupsSet { get; set; }
		// The Place column of the grid: (groupIndex, title, targetPosition). 0 removes; > 0 moves/inserts at that 1-based place, and a character that held it leaves the group
		Action<int, string, int> CharacterCycleGroupPositionChanged { get; set; }
		// (title, offset): move the character that many places earlier (< 0) or later (> 0) in the character order (CharacterOrder), the
		// order of the Available characters tab: a row dragged there, or Alt+Up and Alt+Down
		Action<string, int> CharacterOrderMoveRequested { get; set; }
		// The tab the player chose last (true: Cycle groups; false: Available characters), or null when they chose none. The presenter pushes the
		// saved choice (the app settings' CharactersGroupsView) before the rows; the page opens on Cycle groups while the profile has a cycle
		// group and on Available characters while it has none, until a choice is made
		bool? CharactersGroupsView { get; set; }
		// The player picked a tab (true: Cycle groups): the presenter saves it with the app settings
		Action<bool> CharactersGroupsViewChanged { get; set; }
		// (groupIndex, offset): move a cycle group earlier (-1) or later (+1) in the list of groups: the Settings column's Move group up and
		// Move group down
		Action<int, int> CycleGroupMoveRequested { get; set; }
		// What each cycle group's section header, its row of the first column and the Settings column show, in the order of the names given to SetCharacters: its first forward and
		// backward key (Keys.None: none) and whether it resumes where it left off. Pushed with the rows and again when a key or the choice
		// changes; the choice is made with CycleGroupKeepPlaceChanged
		IReadOnlyList<(Keys Forward, Keys Backward, bool KeepPlace)> CycleGroupHeaders { get; set; }

		// The "Other…" window, one edit at a time. An override reports its value when its control changes while it is
		// on, and null when it is switched off (the entry is removed); the core mask's "All cores" is the empty text. Switching
		// one on is reported by CharacterOverrideSwitchedOn, not as a value: the control shows the global value as the rows
		// last carried it, and the entry is to be the one that applies now
		Action<string, CharacterOverride> CharacterOverrideSwitchedOn { get; set; }
		Action<string, CharacterPreviewMode> CharacterPreviewModeChanged { get; set; }
		Action<string, Color?> CharacterPlainColorChanged { get; set; }
		// (title, file): the overwrite's image of the character; the empty text is the colour with no image, null removes the entry
		Action<string, string> CharacterPreventPreviewImageChanged { get; set; }
		Action<string, Color?> CharacterHighlightColorChanged { get; set; }
		Action<string, Size?> CharacterPreviewSizeChanged { get; set; }
		Action<string, ViewZoomAnchor?> CharacterZoomAnchorChanged { get; set; }
		Action<string, string> CharacterCoreMaskChanged { get; set; }
		// (title, which): the window's reset of a saved place; only this title's entry goes
		Action<string, CharacterLayoutKind> CharacterLayoutResetRequested { get; set; }
		// The settings column's refusals of a character (the settings), one way each: (title, marker, refused) for a marker, the name of a
		// GameLogFeature member; (title, hidden) for the system name; (title, left out) for login screen support
		Action<string, string, bool> CharacterMarkerRefusedChanged { get; set; }
		Action<string, bool> CharacterHideSystemNameChanged { get; set; }
		Action<string, bool> CharacterNoLoginSupportChanged { get; set; }
		// The More settings window's own values: (title, value) for the opacity in percent and the zoom factor (null removes the entry), the
		// hidden label and highlight; (title, marker, refused) for a marker's bleed
		Action<string, int?> CharacterOpacityChanged { get; set; }
		Action<string, int?> CharacterZoomFactorChanged { get; set; }
		Action<string, bool> CharacterHideLabelChanged { get; set; }
		Action<string, bool> CharacterHideHighlightChanged { get; set; }
		Action<string, string, bool> CharacterBleedRefusedChanged { get; set; }
		// (title, which): a section's reset (its values go, the global ones apply again): Reset all to defaults (the four resettable sections),
		// Reset section (Custom Preview Settings), Reset to Previews defaults (Custom Marker Settings)
		Action<string, CharacterResetScope> CharacterResetRequested { get; set; }
		// (title): CPU Affinity's Apply to all characters: the row's cores go to every character
		Action<string> CharacterCoresAppliedToAll { get; set; }
		// The "Other…" window of an application row (GUI G7 step 2). (title, the entry as edited): an entry's name, title contains,
		// app window, keep until closed, background and restore position, saved as the former Other programs page saved an entry's row
		Action<string, OtherProgramEntry> ApplicationEntryChanged { get; set; }
		// (title): "Create a permanent entry for this window" of a row of a program's windows without an entry
		Action<string> ApplicationEntryCreateRequested { get; set; }
		// The program's own settings in an application row's window (GUI G7 step 3, the Other programs page's last controls). (title,
		// preview): the row's program's Preview setting, which applies to every window of the program
		Action<string, OtherProgramPreview> ApplicationPreviewChanged { get; set; }
		// (title): "Remove this entry…" of an entry's row; the presenter asks first (PromptRemoveOtherProgramEntry)
		Action<string> ApplicationEntryRemoveRequested { get; set; }
		// (title): "Remove the program…" of a row whose program is known; the presenter asks first (PromptRemoveOtherProgram)
		Action<string> ApplicationProgramRemoveRequested { get; set; }
		// (title): the window of an open row that goes by its window title was made; the presenter finds the window's program from the
		// open window (the title doesn't tell it) and pushes the rows, so the window shows the program's settings
		Action<string> ApplicationProgramRequested { get; set; }
		// The open "Other…" window of this title closes (its row's entry or program was removed, or its windows go by another name now)
		void CloseCharacterOther(string title);
		// The row of oldTitle goes by newTitle now (its entry renamed, or an entry made for its window): the open "Other…" window of
		// oldTitle shows newTitle's row from the next push of the rows on
		void RetitleCharacterOther(string oldTitle, string newTitle);

		// Forget (plan 4.1): the selected row. The presenter asks the view to confirm before it takes
		// anything out
		Action<string> CharacterForgetRequested { get; set; }

		// The confirmation of Forget: names the character and counts what goes (the settings of the profile, by the name of the
		// per-client setting and the places it holds; importedRows is the app-wide imported rows, which leave every profile). cycleGroups
		// names the cycle groups that still hold the character, which the question names; none or null leaves the question as it was
		bool PromptForgetCharacter(string label, IReadOnlyList<KeyValuePair<string, int>> removed, int importedRows, IReadOnlyList<string> cycleGroups = null);

		void ShowCycleGroupsWindow(int selectedIndex = -1);
		// the keys of a new cycle group, asked right after its name (a forward and a back box, OK and Skip; Skip gives no keys). refuse
		// is called for every key pressed into a box with (isForward, the key, the other box's key): true when the key is refused (the
		// presenter has said why) and the box keeps the key it had
		CycleGroupKeysChoice PromptCycleGroupKeys(string groupName, Func<bool, Keys, Keys, bool> refuse);
		// The generic name of a new group, with {0} for its number, as the question asking for it says it: page 04's + New, the drawn row
		// b9ffcda579 (review F1); the Characters page's New group, its own locale key until page 03. Null: the Characters page's
		string GenericCycleGroupNameFormat { get; }

		// the one question of a new cycle group, from New group or a drop of characters on it: its name (empty gives genericName, the next
		// free "Cycle group N"), its keys (the boxes and the refuse check of PromptCycleGroupKeys, no second way to read a key) and whether
		// it resumes where it left off. memberCount is how many dropped characters it starts with (0 for the button). nameProblem says why a
		// typed name can't be the group's (null: it can), and the window keeps asking until the name passes. Null: cancelled, and no group is
		// made drawnRefusal is the same check as the drawn dialog of page 04 says it (B9): why a key can't be in a box, in the approved rows,
		// or null; the old question's refuse has said why in a message
		NewCycleGroupChoice PromptNewCycleGroup(string genericName, int memberCount, Func<bool, Keys, Keys, bool> refuse, Func<string, string> nameProblem,
			Func<bool, Keys, Keys, HotkeyRefusal> drawnRefusal = null);
		// page 04's Duplicate (B29): the source group's index and the copy's name
		Action<int, string> CycleGroupDuplicateRequested { get; set; }
		// (B39): a key a box of page 04 refused, in the approved rows: the line under the box
		void ShowCycleGroupHotkeyRefusal(bool isForward, HotkeyRefusal refusal);
		// the window shows page 04 (its Cycle groups item) now
		bool CycleGroupsPageShown { get; }
		// whether another program holds the selected group's first forward and backward keys
		void SetCycleGroupHotkeysHeld(bool forward, bool backward);
	}
}
