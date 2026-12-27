using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	/// <summary>
	/// Main view interface
	/// Presenter uses it to access GUI properties
	/// </summary>
	public partial interface IMainFormView : IView
	{
		string Language { get; set; }
		bool MinimizeToTray { get; set; }
		bool StartMinimized { get; set; }
		bool MinimizeInsteadOfClosing { get; set; }
		// The Setup page's Caption bar and Animation (the profile's; the animation style the one in effect), read at a save
		ViewCaptionBarStyle CaptionOnClientsStyle { get; set; }
		ViewAnimationStyle WindowsAnimationStyle { get; set; }

		double ThumbnailOpacity { get; set; }

		bool EnableClientLayoutTracking { get; set; }
		bool HideActiveClientThumbnail { get; set; }
		bool MinimizeInactiveClients { get; set; }
		bool UnminimizeNextInCycle { get; set; }
		ViewOutlineStyle ActiveClientOutlineStyle { get; set; }
		bool ShowThumbnailsAlwaysOnTop { get; set; }
		bool UseLazyMinimize { get; set; }
		bool PreventPreviews { get; set; }
		bool HideThumbnailsOnLostFocus { get; set; }
		bool EnablePerClientThumbnailLayouts { get; set; }

		Size ThumbnailSize { get; set; }
		bool LockThumbnailSizeRatio { get; set; }

		bool EnableThumbnailZoom { get; set; }
		int ThumbnailZoomFactor { get; set; }
		ViewZoomAnchor ThumbnailZoomAnchor { get; set; }
		PartPlace OverlayLabelPlace { get; set; }
		bool ExcludeLoginScreensTogether { get; set; }
		bool KeepCharacterAfterLogOff { get; set; }
		// App-wide (the app settings file, not the profile); needs KeepCharacterAfterLogOff
		bool TellLoginScreensApart { get; set; }
		// The "Login screens…" button under it (enabled while TellLoginScreensApart is on)
		Action LoginScreensRequested { get; set; }
		// The Login screens dialog: one answer for each account listed, or null if cancelled
		IReadOnlyList<LoginScreenChoice> PromptLoginScreens(string profileName, IReadOnlyList<LoginScreenAccount> accounts);

		bool ShowThumbnailOverlays { get; set; }

		bool LockThumbnailLocation { get; set; }
		bool ThumbnailSnapToGrid { get; set; }

		bool EnableActiveClientHighlight { get; set; }
		Color ActiveClientHighlightColor { get; set; }
		Color PreventPreviewColor { get; set; }
		Color OverlayLabelColor { get; set; }
		Font OverlayLabelFont { get; set; }
		Color OverlayLabelOutlineColor { get; set; }
		int OverlayLabelOutlineSize { get; set; }

		string IconName { get; set; }

		void SetThumbnailSizeLimitations(Size minimumSize, Size maximumSize);

		void Minimize();
		// The start with Start minimized and Minimize to system tray on: the window's first show is left out, its handle made all the same
		void StartInTray();

		void RefreshZoomSettings();

		void InitializeLanguageControls();

		void CommitActiveNumericUpDown();

		Action ApplicationExitRequested { get; set; }

		// The tray menu's Hide all previews and Hotkeys on rows: their ticks, read when the menu opens, and their toggles
		Func<(IReadOnlyList<string> Names, string Active)> TrayProfilesRequested { get => null; set { } }
		Func<bool> TrayPreviewsHiddenRequested { get; set; }
		Func<bool> TrayHotkeysOnRequested { get; set; }
		Action TrayHideAllPreviewsToggled { get; set; }
		Action TrayHotkeysToggled { get; set; }
		Action FormActivated { get; set; }
		Action FormMinimized { get; set; }
		Action<ViewCloseRequest> FormCloseRequested { get; set; }
		Action ApplicationSettingsChanged { get; set; }
		Action ApplicationSettingsCoalescedChanged { get; set; }
		Action ThumbnailsSizeChanged { get; set; }
		// (title, hidden): the Characters page's Hide preview column (the Active Clients tab's tick before it)
		Action<string, bool> ThumbnailStateChanged { get; set; }
		// The About page's link (08 D9): the address it opens, which the presenter hands to OpenLink
		Action<string> AboutLinkActivated { get; set; }

		// Raised when the user assigns/clears a per-client hotkey in the Characters page's Hotkey column (issue #13; the
		// Hotkeys tab's per-client rows before it)
		Action<string, Keys> ClientHotkeyChanged { get; set; }
		void SetClientHotkey(string title, Keys hotkey);
		// A Hotkey cell's key refused (the cell keeps its old key): the reason line under the Characters page's table; null takes it away
		void ShowClientHotkeyRefusal(HotkeyRefusal refusal);
		// A key other characters have (their names), given to a character not known to be on their account: whether they share it
		SharedHotkeyAnswer PromptSharedHotkey(IReadOnlyList<string> characters);
		// The titles whose key another program holds: their Hotkey cells' refused look and the line under the table
		void SetClientHotkeysHeld(IReadOnlyCollection<string> titles);

		// Cycle-group master/detail (issue: unlimited named cycle groups).
		// Master list:
		void SetCycleGroups(IReadOnlyList<string> groupNames, int selectedIndex);
		// A group or members moved to another place, or clients dropped into a group: the rows with their places, the groups' names and headers
		// (as SetCharacters and CycleGroupHeaders give them) and the selected group, all at once, so the page is laid out once.
		void SetCycleGroupOrder(IReadOnlyList<CharacterRow> rows, IReadOnlyList<string> groupNames, IReadOnlyList<(Keys Forward, Keys Backward, bool KeepPlace)> headers, int selectedIndex);
		// Detail for the selected group: its forward/back hotkeys, the titles of its member clients in their cycle order, and its KeepPlace.
		void SetCycleGroupDetail(Keys forward, Keys backward, IReadOnlyList<string> memberClients, bool keepPlace);
		void SetMinimizeAllHotkey(Keys hotkey);
		void SetRefreshAllHotkey(Keys hotkey);
		void SetToggleHideAllPreviewsHotkey(Keys hotkey);
		void SetToggleHotkeysHotkey(Keys hotkey);
		void SetHotkeysOffSettings(bool caretDisable, bool contextualDisable);
		void SetSwitchKeysWithHeldModifiers(bool on);

		Action<int> CycleGroupSelected { get; set; }
		Action<int> CycleGroupRemoveRequested { get; set; }
		Action<int, string> CycleGroupRenameRequested { get; set; }
		Action<int, bool, Keys> CycleGroupHotkeyChanged { get; set; }      // (groupIndex, isForward, hotkey)
		Action<int, string, bool> CycleGroupMembershipChanged { get; set; } // (groupIndex, clientTitle, isMember)
		Action<int, List<string>> CycleGroupMembersAddRequested { get; set; } // (groupIndex, clientTitles): dropped together, each joins last in their order
		Action<int, List<string>> CycleGroupMembershipRenumberRequested { get; set; } // (groupIndex)
		Action<int, bool> CycleGroupKeepPlaceChanged { get; set; } // (groupIndex, keepPlace)
		Action<Keys> MinimizeAllHotkeyChanged { get; set; }
		Action<Keys> RefreshAllHotkeyChanged { get; set; }
		Action<Keys> HideAllPreviewsHotkeyChanged { get; set; }
		Action<Keys> ToggleHotkeysHotkeyChanged { get; set; }
		Action<bool, bool> HotkeysOffSettingsChanged { get; set; } // (caretDisable, contextualDisable)
		Action<bool> SwitchKeysWithHeldModifiersChanged { get; set; }

		// --- Profiles ---
		Action<string> ProfileActivateRequested { get; set; }
		bool ModalWindowOpen { get; } // a window is modal over the settings window: the tray menu and profile hotkeys switch no profile
		Action ProfileNewRequested { get; set; }
		Action ProfileDuplicateRequested { get; set; }
		Action<string> ProfileRenameRequested { get; set; }
		Action<string> ProfileDeleteRequested { get; set; }
		Action ProfileResetRequested { get; set; }
		Action ProfileExportRequested { get; set; }
		Action<string> ProfileImportRequested { get; set; }
		Func<IReadOnlyList<Configuration.Import.DiscoveredConfigFile>> DiscoveredImportFilesRequested { get; set; }
		Action<string> ProfileSelected { get; set; }
		Action<string, Keys> ProfileHotkeyChanged { get; set; }
		Action OpenProfilesFolderRequested { get; set; }
		Action OpenLogFolderRequested { get; set; }
		void OpenFolder(string path);
		void SetStorageDetails(string profilesDirectory, string appSettingsDirectory, StorageLocationSource storageSource);
		string PromptExportPath();
		string PromptImportPath();
		ProfileImportChoice PromptProfileImportPreview(Configuration.Import.ProfileImportReport report, string defaultName, Func<string, bool> isNameTaken);
		Action<AppTheme> ThemeChanged { get; set; }
		AppTheme Theme { get; set; }
		// The app-wide "Always on top" (the Setup page): the settings window over other windows, its dialogs and the start's notices with
		// it. Setting it changes the window at once; an edit of the box is reported by the action
		bool SettingsWindowAlwaysOnTop { get; set; }
		Action<bool> SettingsWindowAlwaysOnTopChanged { get; set; }
		void RecreateWindow();
		// The footer's line: the save or reload time, the switch to a new profile, or what the saving says instead
		void ShowFooter(FooterLine line, DateTime time = default, string profile = null);

		// Window placement persistence (remember position/size/minimized across restarts).
		Point CurrentWindowLocation { get; }
		Size CurrentWindowSize { get; }
		bool IsCurrentlyMinimized { get; }
		bool Visible { get; }
		Action ViewShown { get; set; }
		void RestoreWindowPlacement(Point location, Size size, bool minimized);
		void SetProfiles(IReadOnlyList<string> names, string activeName);
		void SetProfileHotkey(string profileName, Keys hotkey);
		void SelectProfileInList(string name);
		// the Profiles page's list shows every profile's icon and hotkey, and its settings card edits the selected profile, its icon included;
		// Duplicate copies the selected profile. Default members, so a view without that page ignores them: the icon and hotkey of every profile
		// (icon ids by profile name), the icon picked for a profile that is not the active one (the active one's is IconName), and the profile
		// the list has selected (null for none)
		void SetProfileDetails(IReadOnlyDictionary<string, string> icons, IReadOnlyDictionary<string, Keys> hotkeys)
		{
		}

		// The profiles whose hotkey failed to register at the last sync of the profile hotkeys (06 BM5)
		void SetProfileHotkeysRefused(IReadOnlyCollection<string> profileNames)
		{
		}

		Action<string, string> ProfileIconChanged { get => null; set { } }
		string SelectedProfileName => null;
		string PromptForProfileName();
		string PromptForProfileDuplicate(string sourceName);
		string PromptForProfileRename(string currentName);
		bool PromptResetToDefaults();
		// One profile was imported on the Profiles page: use it now, as the Activate button would? (Yes/No)
		bool PromptUseImportedProfile(string profileName);
		// the player refused the game log features on the setup wizard's first page, and what they are doing would use them: go on, which
		// allows them again? (the drawn dialog, "Opt in and proceed" or "Don't proceed")
		bool PromptGameLogFeaturesBack();
		void ShowMessage(string message);
		// A message of the Profiles page after an action, in its approved texts (06 B54)
		void ShowProfilesMessage(ProfilesMessage message, params string[] args);
		void ShowNotice(string message);

		// --- Other programs (rows of the Characters page and their "Other…" window since GUI G7; IMainFormView.Characters.cs) ---
		// A program's first entry: show only its windows that have an entry? (Yes/No)
		bool PromptOnlyWindowsWithEntry(string program);
		// Remove this entry of a program? Its settings stay in the profile (Yes/No)
		bool PromptRemoveOtherProgramEntry(string entryName);
		// Remove the last entry of a program on "only windows with an entry", and with it the program? Their settings stay in the
		// profile (Yes/No, No by default)
		bool PromptRemoveLastOtherProgramEntry(string entryName, string program);
	}
}