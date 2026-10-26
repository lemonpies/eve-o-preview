using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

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

		double ThumbnailOpacity { get; set; }

		bool EnableClientLayoutTracking { get; set; }
		bool HideActiveClientThumbnail { get; set; }
		bool MinimizeInactiveClients { get; set; }
		bool UnminimizeNextInCycle { get; set; }
		bool PriorityBoostFrontGpu { get; set; }
		ViewCaptionBarStyle CaptionOnClientsStyle { get; set; }
		ViewAnimationStyle WindowsAnimationStyle { get; set; }
		bool AnimationStyleAutoSwitchHintVisible { get; set; }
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
		ViewZoomAnchor OverlayLabelAnchor { get; set; }
		ViewZoomAnchor CycleGroupIndicatorAnchor { get; set; }
		bool ExcludeLoginScreensTogether { get; set; }
		bool KeepCharacterAfterLogOff { get; set; }
		// App-wide (the app settings file, not the profile); needs KeepCharacterAfterLogOff
		bool TellLoginScreensApart { get; set; }
		// The "Login screens…" button under it (enabled while TellLoginScreensApart is on)
		Action LoginScreensRequested { get; set; }
		// App-wide, off by default, usable on its own (not part of the keep-character chain): look up the names of character ids at CCP's public ESI (ids only)
		bool LookUpCharacterNames { get; set; }
		// The Login screens dialog: one answer for each account listed, or null if cancelled
		IReadOnlyList<LoginScreenChoice> PromptLoginScreens(string profileName, IReadOnlyList<LoginScreenAccount> accounts);

		bool ShowThumbnailOverlays { get; set; }
		bool ShowThumbnailFrames { get; set; }

		bool LockThumbnailLocation { get; set; }
		bool ThumbnailSnapToGrid { get; set; }
		bool CoreAffinity { get; set; }
		int ThumbnailSnapToGridSizeX { get; set; }
		int ThumbnailSnapToGridSizeY { get; set; }

		bool EnableActiveClientHighlight { get; set; }
		Color ActiveClientHighlightColor { get; set; }
		Color PreventPreviewColor { get; set; }
		Color OverlayLabelColor { get; set; }
		Font OverlayLabelFont { get; set; }
		Color OverlayLabelOutlineColor { get; set; }
		int OverlayLabelOutlineSize { get; set; }

		string IconName { get; set; }

		void SetDocumentationUrl(string url);
		void SetVersionInfo(string version);
		void SetThumbnailSizeLimitations(Size minimumSize, Size maximumSize);

		void Minimize();

		void RefreshZoomSettings();

		void InitializeLanguageControls();

		void CommitActiveNumericUpDown();

		Action ApplicationExitRequested { get; set; }
		Action FormActivated { get; set; }
		Action FormMinimized { get; set; }
		Action<ViewCloseRequest> FormCloseRequested { get; set; }
		Action ApplicationSettingsChanged { get; set; }
		Action ApplicationSettingsCoalescedChanged { get; set; }
		Action ThumbnailsSizeChanged { get; set; }
		// (title, hidden): the Characters page's Hide preview column (the Active Clients tab's tick before it)
		Action<string, bool> ThumbnailStateChanged { get; set; }
		Action DocumentationLinkActivated { get; set; }

		// Raised when the user assigns/clears a per-client hotkey in the Characters page's Hotkey column (issue #13; the
		// Hotkeys tab's per-client rows before it)
		Action<string, Keys> ClientHotkeyChanged { get; set; }
		void SetClientHotkey(string title, Keys hotkey);

		// Cycle-group master/detail (issue: unlimited named cycle groups).
		// Master list:
		void SetCycleGroups(IReadOnlyList<string> groupNames, int selectedIndex);
		// Detail for the selected group: its forward/back hotkeys, the titles of its member clients in their cycle order, and its KeepPlace.
		void SetCycleGroupDetail(Keys forward, Keys backward, IReadOnlyList<string> memberClients, bool keepPlace);
		void SetMinimizeAllHotkey(Keys hotkey);
		void SetRefreshAllHotkey(Keys hotkey);
		void SetToggleHideAllPreviewsHotkey(Keys hotkey);
		void SetToggleHotkeysHotkey(Keys hotkey);
		void SetHotkeysOffSettings(bool caretDisable, bool contextualDisable);

		Action<int> CycleGroupSelected { get; set; }
		Action<string> CycleGroupAddRequested { get; set; }
		Action<int> CycleGroupRemoveRequested { get; set; }
		Action<int, string> CycleGroupRenameRequested { get; set; }
		Action<int, bool, Keys> CycleGroupHotkeyChanged { get; set; }      // (groupIndex, isForward, hotkey)
		Action<int, string, bool> CycleGroupMembershipChanged { get; set; } // (groupIndex, clientTitle, isMember)
		Action<int, List<string>> CycleGroupMembershipRenumberRequested { get; set; } // (groupIndex)
		Action<int, bool> CycleGroupKeepPlaceChanged { get; set; } // (groupIndex, keepPlace)
		Action<Keys> MinimizeAllHotkeyChanged { get; set; }
		Action<Keys> RefreshAllHotkeyChanged { get; set; }
		Action<Keys> HideAllPreviewsHotkeyChanged { get; set; }
		Action<Keys> ToggleHotkeysHotkeyChanged { get; set; }
		Action<bool, bool> HotkeysOffSettingsChanged { get; set; } // (caretDisable, contextualDisable)
		Action PushSelectedCycleGroupDetailRequested { get; set; }

		// --- Profiles ---
		Action<string> ProfileActivateRequested { get; set; }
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
		string PromptImportFolder();
		ProfileImportChoice PromptProfileImportPreview(Configuration.Import.ProfileImportReport report, string defaultName, Func<string, bool> isNameTaken);
		Action<AppTheme> ThemeChanged { get; set; }
		AppTheme Theme { get; set; }
		void RecreateWindow();
		void SetSaveStatus(string status);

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
		string PromptForProfileName();
		string PromptForProfileDuplicate(string activeName);
		string PromptForProfileRename(string currentName);
		bool PromptResetToDefaults();
		void ShowMessage(string message);
		void ShowNotice(string message);

		// --- Other programs tab ---
		// The programs of ExecutablesToPreview; eveProgram (EVE's) is listed but can't be removed
		void SetOtherPrograms(IReadOnlyList<string> programs, string eveProgram, string selected);
		// The selected program's Preview setting and entries (copies: the view edits them and hands them back)
		void SetOtherProgramDetail(string program, bool isEve, OtherProgramPreview preview, IReadOnlyList<OtherProgramEntry> entries);
		// How the settings window shows a client's name: "Wanderer (chrome)" for an entry, "chrome (other windows)"; names
		// not in it show as they are
		void SetClientLabels(IReadOnlyDictionary<string, string> labels);
		// A program to add: one of these running programs, or a name typed in; null if cancelled
		string PromptAddProgram(IReadOnlyList<string> runningPrograms);
		// A program's first entry: show only its windows that have an entry? (Yes/No)
		bool PromptOnlyWindowsWithEntry(string program);
		// Remove a program and all its entries? (Yes/No)
		bool PromptRemoveOtherProgram(string program, int entryCount);
		// "New entry from window…": the window, the entry's name and match, and whether to move its settings; null if cancelled
		// suggestName: a free entry name for a window title; nameProblem: why a name can't be used, or null
		NewEntryChoice PromptNewEntryFromWindow(string program, IReadOnlyList<OtherProgramWindow> windows, Func<string, string> suggestName, Func<string, string> nameProblem);
		Action<string> OtherProgramSelected { get; set; }
		Action OtherProgramAddRequested { get; set; }
		Action<string> OtherProgramRemoveRequested { get; set; }
		Action<string, OtherProgramPreview> OtherProgramPreviewChanged { get; set; }
		Action<string> OtherProgramEntryAddRequested { get; set; }
		Action<string, int> OtherProgramEntryRemoveRequested { get; set; }
		Action<string, int, OtherProgramEntry> OtherProgramEntryChanged { get; set; }
		Action<string> OtherProgramNewEntryFromWindowRequested { get; set; }

		bool IsPageBuilt(string pageName);
		Action<string> PageShown { get; set; }
	}
}